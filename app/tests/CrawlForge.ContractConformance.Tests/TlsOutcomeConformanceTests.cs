using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using CrawlForge.ContractConformance.Tests.Harness;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Crawler.Fetching;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CrawlForge.ContractConformance.Tests;

/// <summary>
/// WP-12-A2 (D-046) TLS outcome contract conformance. The producer is the REAL
/// fetch capture (HttpFetcher + CrawlTargetTransportFactory.CreateWithTlsCapture
/// over a loopback HTTPS socket); the middle is the REAL persistence path
/// (SqlRepository → url_records.tls_outcome_json, schema v8); the consumer is
/// the REAL URL-detail route (GET /api/audits/{id}/urls/{urlId} →
/// AuditWireMapper.ToTlsOutcomeWire → tlsOutcome). Baseline rows keep every
/// existing member and carry no TLS facts; the fixture database proves the
/// fresh-migration shape (nullable column, ledger version 8).
/// </summary>
[Collection(LiveBackendCollection.Name)]
public sealed class TlsOutcomeConformanceTests
{
    private readonly LiveBackendFixture _fixture;

    /// <summary>Creates the suite over the shared live backend.</summary>
    /// <param name="fixture">Shared live-backend fixture.</param>
    public TlsOutcomeConformanceTests(LiveBackendFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task RealHttpsFetch_PersistedOutcome_ReachesTheUrlDetailWire()
    {
        using var server = new LoopbackTlsServer();
        var recorder = new TlsOutcomeRecorder();
        using var client = CrawlTargetTransportFactory.CreateWithTlsCapture(
            30, recorder, server.PinCertificateValidation);
        using var fetcher = new HttpFetcher(new HttpFetcherOptions(), client, tlsOutcomeRecorder: recorder);

        HttpFetchResult fetch = await fetcher.FetchAsync(new HttpFetchRequest(server.BaseUrl));
        Assert.Equal(200, fetch.StatusCode);
        Assert.NotNull(fetch.TlsOutcomeJson);

        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var audits = new SqlRepository<AuditDto>(provider);
        var urls = new SqlRepository<UrlRecordDto>(provider);
        AuditDto audit = await CreateAuditAsync(audits);
        UrlRecordDto? row = null;
        try
        {
            row = await urls.CreateAsync(BuildUrlRow(audit.Id, server.BaseUrl) with
            {
                FinalStatusCode = fetch.StatusCode,
                StatusClass = CrawlStatusClass.Success,
                TlsOutcomeJson = fetch.TlsOutcomeJson,
            });

            JsonElement detail = await Rest.GetDataAsync(_fixture.Http, $"/api/audits/{audit.Id}/urls/{row.Id}");

            // Baseline members are untouched by the additive projection.
            Assert.Equal(server.BaseUrl, detail.GetProperty("canonicalUrl").GetString());
            Assert.Equal(200, detail.GetProperty("statusCode").GetInt32());

            JsonElement tls = detail.GetProperty("tlsOutcome");
            Assert.Equal(JsonValueKind.Object, tls.ValueKind);
            Assert.Equal("https", tls.GetProperty("scheme").GetString());
            string version = tls.GetProperty("tlsVersion").GetString()!;
            Assert.True(version is "Tls12" or "Tls13", $"Unexpected TLS version '{version}'.");
            Assert.Equal("self-signed", tls.GetProperty("certificateStatus").GetString());
            Assert.Equal("CN=localhost", tls.GetProperty("certificateSubject").GetString());
            Assert.Equal("CN=localhost", tls.GetProperty("certificateIssuer").GetString());
            Assert.True(tls.GetProperty("handshakeSucceeded").GetBoolean());
            Assert.True(DateTimeOffset.TryParse(tls.GetProperty("certificateNotAfter").GetString(), out _));
        }
        finally
        {
            if (row is not null)
            {
                await urls.DeleteAsync(row.Id);
            }

            await audits.DeleteAsync(audit.Id);
        }
    }

    [Fact]
    public async Task BaselineUrlRow_CarriesNoTlsOutcome_AndKeepsBaselineMembers()
    {
        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var audits = new SqlRepository<AuditDto>(provider);
        var urls = new SqlRepository<UrlRecordDto>(provider);
        AuditDto audit = await CreateAuditAsync(audits);
        UrlRecordDto? row = null;
        try
        {
            row = await urls.CreateAsync(BuildUrlRow(audit.Id, "http://baseline.example/page") with
            {
                FinalStatusCode = 200,
                StatusClass = CrawlStatusClass.Success,
            });

            JsonElement detail = await Rest.GetDataAsync(_fixture.Http, $"/api/audits/{audit.Id}/urls/{row.Id}");

            Assert.Equal("http://baseline.example/page", detail.GetProperty("canonicalUrl").GetString());
            Assert.Equal(200, detail.GetProperty("statusCode").GetInt32());
            Assert.True(
                !detail.TryGetProperty("tlsOutcome", out JsonElement tls) || tls.ValueKind == JsonValueKind.Null,
                "Baseline rows must not carry TLS facts.");
        }
        finally
        {
            if (row is not null)
            {
                await urls.DeleteAsync(row.Id);
            }

            await audits.DeleteAsync(audit.Id);
        }
    }

    [Fact]
    public async Task TlsFailureOutcome_PersistedForFailedFetch_ReachesTheWire()
    {
        using var server = new LoopbackTlsServer();
        var recorder = new TlsOutcomeRecorder();
        // Default validation rejects the self-signed test certificate: the
        // fetch fails permanently and the recorder holds the failure outcome.
        using var client = CrawlTargetTransportFactory.CreateWithTlsCapture(30, recorder);
        using var fetcher = new HttpFetcher(new HttpFetcherOptions(), client, tlsOutcomeRecorder: recorder);

        FetchFailedException failure = await Assert.ThrowsAsync<FetchFailedException>(
            () => fetcher.FetchAsync(new HttpFetchRequest(server.BaseUrl)));
        Assert.Equal(FetchFailureKind.Tls, failure.Kind);
        string? outcomeJson = recorder.GetOutcomeJson(server.BaseUrl);
        Assert.NotNull(outcomeJson);

        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var audits = new SqlRepository<AuditDto>(provider);
        var urls = new SqlRepository<UrlRecordDto>(provider);
        AuditDto audit = await CreateAuditAsync(audits);
        UrlRecordDto? row = null;
        try
        {
            row = await urls.CreateAsync(BuildUrlRow(audit.Id, server.BaseUrl) with
            {
                StatusClass = CrawlStatusClass.FetchError,
                TlsOutcomeJson = outcomeJson,
            });

            JsonElement detail = await Rest.GetDataAsync(_fixture.Http, $"/api/audits/{audit.Id}/urls/{row.Id}");
            JsonElement tls = detail.GetProperty("tlsOutcome");
            Assert.False(tls.GetProperty("handshakeSucceeded").GetBoolean());
            Assert.False(string.IsNullOrWhiteSpace(tls.GetProperty("failure").GetString()));
        }
        finally
        {
            if (row is not null)
            {
                await urls.DeleteAsync(row.Id);
            }

            await audits.DeleteAsync(audit.Id);
        }
    }

    [Fact]
    public async Task FixtureDatabase_FreshMigration_HasNullableTlsOutcomeColumnAtVersion8()
    {
        await using var connection = new SqliteConnection($"Data Source={_fixture.DbPath}");
        await connection.OpenAsync();

        await using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA table_info(url_records);";
            await using var reader = await pragma.ExecuteReaderAsync();
            bool found = false;
            while (await reader.ReadAsync())
            {
                if (string.Equals(reader.GetString(1), "tls_outcome_json", StringComparison.Ordinal))
                {
                    found = true;
                    Assert.Equal(0, reader.GetInt32(3)); // notnull = 0 → nullable.
                }
            }

            Assert.True(found, "url_records.tls_outcome_json must exist on the freshly migrated fixture DB.");
        }

        await using var ledger = connection.CreateCommand();
        ledger.CommandText = "SELECT MAX(version) FROM schema_migrations;";
        Assert.Equal(9L, Convert.ToInt64(await ledger.ExecuteScalarAsync()));
    }

    private async Task<AuditDto> CreateAuditAsync(SqlRepository<AuditDto> audits) =>
        await audits.CreateAsync(new AuditDto(
            Id: 0,
            ProjectId: _fixture.ProjectId,
            ConfigurationId: _fixture.ConfigurationId,
            ConfigurationSnapshotJson: "{}",
            Status: AuditStatus.Completed,
            Phase: AuditPhase.Finished,
            StartedAt: DateTimeOffset.UtcNow,
            FinishedAt: DateTimeOffset.UtcNow,
            CountersJson: "{}",
            EngineVersion: "conformance-tls-outcome",
            IsDeleted: false));

    private UrlRecordDto BuildUrlRow(long auditId, string url)
    {
        var uri = new Uri(url);
        return new UrlRecordDto(
            Id: 0,
            AuditId: auditId,
            CanonicalUrl: url,
            Host: uri.Host,
            Path: uri.AbsolutePath,
            Depth: 0,
            DiscoverySource: DiscoverySource.Seed,
            StatusClass: CrawlStatusClass.NotCrawled,
            FinalStatusCode: null,
            RedirectTargetUrl: null,
            ContentType: "text/plain",
            SizeBytes: 2,
            TimingJson: null,
            RobotsState: RobotsState.Allowed,
            IndexabilityFlags: IndexabilityFlags.None,
            IsIndexable: true);
    }

    /// <summary>
    /// Minimal loopback HTTPS endpoint (TcpListener + SslStream, in-memory
    /// self-signed certificate with a PFX round-trip so Schannel accepts the
    /// key). Serves one plain-text 200 response per connection.
    /// </summary>
    private sealed class LoopbackTlsServer : IDisposable
    {
        private readonly TcpListener _listener;
        private readonly X509Certificate2 _certificate;
        private readonly CancellationTokenSource _cts = new();

        public LoopbackTlsServer()
        {
            using RSA key = RSA.Create(2048);
            var request = new CertificateRequest(
                "CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            var san = new SubjectAlternativeNameBuilder();
            san.AddDnsName("localhost");
            san.AddIpAddress(IPAddress.Loopback);
            request.CertificateExtensions.Add(san.Build());
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
                [new Oid("1.3.6.1.5.5.7.3.1")], critical: false));
            using var selfSigned = request.CreateSelfSigned(
                DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddDays(1));
            _certificate = X509CertificateLoader.LoadPkcs12(
                selfSigned.Export(X509ContentType.Pfx), password: null);

            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            BaseUrl = $"https://127.0.0.1:{port}/";
            _listener = new TcpListener(IPAddress.Loopback, port);
            _listener.Start();
            _ = Task.Run(AcceptLoopAsync);
        }

        public string BaseUrl { get; }

        public RemoteCertificateValidationCallback PinCertificateValidation =>
            (_, certificate, _, _) => certificate is X509Certificate2 presented
                && string.Equals(presented.Thumbprint, _certificate.Thumbprint, StringComparison.OrdinalIgnoreCase);

        public void Dispose()
        {
            _cts.Cancel();
            _listener.Stop();
            _cts.Dispose();
            _certificate.Dispose();
        }

        private async Task AcceptLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync(_cts.Token);
                }
                catch (Exception ex) when (ex is SocketException or ObjectDisposedException or OperationCanceledException)
                {
                    return;
                }

                _ = Task.Run(() => ServeAsync(client));
            }
        }

        private async Task ServeAsync(TcpClient client)
        {
            using (client)
            {
                try
                {
                    using var ssl = new SslStream(client.GetStream(), leaveInnerStreamOpen: false);
                    await ssl.AuthenticateAsServerAsync(_certificate, clientCertificateRequired: false,
                        enabledSslProtocols: System.Security.Authentication.SslProtocols.None,
                        checkCertificateRevocation: false);
                    var buffer = new byte[4096];
                    var request = new StringBuilder();
                    while (!request.ToString().Contains("\r\n\r\n", StringComparison.Ordinal))
                    {
                        int read = await ssl.ReadAsync(buffer);
                        if (read == 0)
                        {
                            break;
                        }

                        request.Append(Encoding.ASCII.GetString(buffer, 0, read));
                    }

                    const string body = "ok";
                    string headers = "HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\n"
                        + $"Content-Length: {body.Length}\r\nConnection: close\r\n\r\n";
                    await ssl.WriteAsync(Encoding.ASCII.GetBytes(headers));
                    await ssl.WriteAsync(Encoding.UTF8.GetBytes(body));
                    await ssl.FlushAsync();
                }
                catch (Exception ex) when (ex is IOException or System.Security.Authentication.AuthenticationException or SocketException or ObjectDisposedException)
                {
                    // Client rejected the certificate or disconnected; keep serving.
                }
            }
        }
    }
}