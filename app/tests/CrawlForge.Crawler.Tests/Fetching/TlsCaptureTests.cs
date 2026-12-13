using System.Net.Http;
using System.Text.Json;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Crawler.Fetching;
using CrawlForge.Crawler.Tests.Fetching.TestSupport;
using Xunit;

namespace CrawlForge.Crawler.Tests.Fetching;

/// <summary>
/// WP-12-A2 (D-046): TLS outcome capture over real loopback HTTPS sockets.
/// The recorder attaches the negotiated TLS facts to HttpFetchResult without
/// changing redirect, retry, or failure-classification behaviour. All traffic
/// stays on 127.0.0.1 with in-memory self-signed test certificates.
/// </summary>
public sealed class TlsCaptureTests
{
    [Fact]
    public async Task HttpsFetch_RecordsNegotiatedTlsOutcome()
    {
        using var server = new LoopbackHttpsServer();
        var recorder = new TlsOutcomeRecorder();
        using var client = CrawlTargetTransportFactory.CreateWithTlsCapture(
            30, recorder, server.PinCertificateValidation);
        using var fetcher = new HttpFetcher(new HttpFetcherOptions(), client, tlsOutcomeRecorder: recorder);

        HttpFetchResult result = await fetcher.FetchAsync(new HttpFetchRequest(server.BaseUrl));

        Assert.Equal(200, result.StatusCode);
        Assert.NotNull(result.TlsOutcomeJson);
        using JsonDocument outcome = JsonDocument.Parse(result.TlsOutcomeJson!);
        Assert.Equal("https", outcome.RootElement.GetProperty("scheme").GetString());
        string version = outcome.RootElement.GetProperty("tlsVersion").GetString()!;
        Assert.True(version is "Tls12" or "Tls13", $"Unexpected TLS version '{version}'.");
        Assert.Equal("self-signed", outcome.RootElement.GetProperty("certificateStatus").GetString());
        Assert.Equal("CN=localhost", outcome.RootElement.GetProperty("certificateSubject").GetString());
        Assert.Equal("CN=localhost", outcome.RootElement.GetProperty("certificateIssuer").GetString());
        Assert.True(outcome.RootElement.GetProperty("handshakeSucceeded").GetBoolean());
        Assert.Equal(JsonValueKind.Null, outcome.RootElement.GetProperty("failure").ValueKind);
        Assert.True(DateTimeOffset.TryParse(
            outcome.RootElement.GetProperty("certificateNotAfter").GetString(), out DateTimeOffset notAfter));
        Assert.True(notAfter > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task HttpFetch_ProducesNoTlsOutcome()
    {
        using var server = new LoopbackHttpServer();
        var recorder = new TlsOutcomeRecorder();
        using var client = CrawlTargetTransportFactory.CreateWithTlsCapture(30, recorder);
        using var fetcher = new HttpFetcher(new HttpFetcherOptions(), client, tlsOutcomeRecorder: recorder);

        HttpFetchResult result = await fetcher.FetchAsync(new HttpFetchRequest(server.BaseUrl));

        Assert.Equal(200, result.StatusCode);
        Assert.Null(result.TlsOutcomeJson);
        Assert.Null(recorder.GetOutcomeJson(server.BaseUrl));
    }

    [Fact]
    public async Task FetcherWithoutRecorder_LeavesTlsOutcomeNull()
    {
        using var server = new LoopbackHttpsServer();
        using var client = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            ServerCertificateCustomValidationCallback = (_, certificate, _, _) =>
                certificate is not null
                && string.Equals(certificate.GetCertHashString(), server.Certificate.Thumbprint,
                    StringComparison.OrdinalIgnoreCase),
        });
        using var fetcher = new HttpFetcher(new HttpFetcherOptions(), client);

        HttpFetchResult result = await fetcher.FetchAsync(new HttpFetchRequest(server.BaseUrl));

        Assert.Equal(200, result.StatusCode);
        Assert.Null(result.TlsOutcomeJson);
    }

    [Fact]
    public async Task HandshakeFailure_ClassifiedAsTls_AndFailureOutcomeRecorded()
    {
        using var server = new LoopbackHttpsServer();
        var recorder = new TlsOutcomeRecorder();
        // No pinning callback: default validation rejects the self-signed test
        // certificate, so the handshake fails permanently (no retry).
        using var client = CrawlTargetTransportFactory.CreateWithTlsCapture(30, recorder);
        using var fetcher = new HttpFetcher(new HttpFetcherOptions(), client, tlsOutcomeRecorder: recorder);

        FetchFailedException failure = await Assert.ThrowsAsync<FetchFailedException>(
            () => fetcher.FetchAsync(new HttpFetchRequest(server.BaseUrl)));

        Assert.Equal(FetchFailureKind.Tls, failure.Kind);
        string? json = recorder.GetOutcomeJson(server.BaseUrl);
        Assert.True(json is not null, failure.ToString());
        using JsonDocument outcome = JsonDocument.Parse(json!);
        Assert.False(outcome.RootElement.GetProperty("handshakeSucceeded").GetBoolean());
        Assert.Equal(JsonValueKind.Null, outcome.RootElement.GetProperty("tlsVersion").ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(outcome.RootElement.GetProperty("failure").GetString()));
    }

    [Fact]
    public async Task HttpsRedirectChain_FinalHopCarriesTlsOutcome()
    {
        using var server = new LoopbackHttpsServer
        {
            Handler = path => path switch
            {
                "/start" => LoopbackHttpsServer.ServerResponse.Redirect("/final"),
                _ => LoopbackHttpsServer.ServerResponse.Text("arrived"),
            },
        };
        var recorder = new TlsOutcomeRecorder();
        using var client = CrawlTargetTransportFactory.CreateWithTlsCapture(
            30, recorder, server.PinCertificateValidation);
        using var fetcher = new HttpFetcher(new HttpFetcherOptions(), client, tlsOutcomeRecorder: recorder);

        HttpFetchResult result = await fetcher.FetchAsync(new HttpFetchRequest(server.BaseUrl + "start"));

        Assert.Equal(server.BaseUrl + "final", result.FinalUrl);
        Assert.Equal(200, result.StatusCode);
        Assert.NotNull(result.TlsOutcomeJson);
        using JsonDocument outcome = JsonDocument.Parse(result.TlsOutcomeJson!);
        Assert.True(outcome.RootElement.GetProperty("handshakeSucceeded").GetBoolean());
    }

    [Fact]
    public async Task SecondFetchToSameAuthority_StillCarriesTlsOutcome()
    {
        using var server = new LoopbackHttpsServer();
        var recorder = new TlsOutcomeRecorder();
        using var client = CrawlTargetTransportFactory.CreateWithTlsCapture(
            30, recorder, server.PinCertificateValidation);
        using var fetcher = new HttpFetcher(new HttpFetcherOptions(), client, tlsOutcomeRecorder: recorder);

        HttpFetchResult first = await fetcher.FetchAsync(new HttpFetchRequest(server.BaseUrl + "one"));
        HttpFetchResult second = await fetcher.FetchAsync(new HttpFetchRequest(server.BaseUrl + "two"));

        Assert.NotNull(first.TlsOutcomeJson);
        Assert.NotNull(second.TlsOutcomeJson);
        Assert.Equal(first.TlsOutcomeJson, second.TlsOutcomeJson);
    }

    [Fact]
    public async Task ExpiredCertificate_PinnedHandshake_RecordsExpiredStatus()
    {
        using var certificate = LoopbackHttpsServer.CreateSelfSignedCertificate(
            notBefore: DateTimeOffset.UtcNow.AddDays(-10),
            notAfter: DateTimeOffset.UtcNow.AddDays(-1));
        using var server = new LoopbackHttpsServer(certificate);
        var recorder = new TlsOutcomeRecorder();
        using var client = CrawlTargetTransportFactory.CreateWithTlsCapture(
            30, recorder, server.PinCertificateValidation);
        using var fetcher = new HttpFetcher(new HttpFetcherOptions(), client, tlsOutcomeRecorder: recorder);

        HttpFetchResult result = await fetcher.FetchAsync(new HttpFetchRequest(server.BaseUrl));

        Assert.Equal(200, result.StatusCode);
        Assert.NotNull(result.TlsOutcomeJson);
        using JsonDocument outcome = JsonDocument.Parse(result.TlsOutcomeJson!);
        Assert.True(outcome.RootElement.GetProperty("handshakeSucceeded").GetBoolean());
        Assert.Equal("expired", outcome.RootElement.GetProperty("certificateStatus").GetString());
    }
}