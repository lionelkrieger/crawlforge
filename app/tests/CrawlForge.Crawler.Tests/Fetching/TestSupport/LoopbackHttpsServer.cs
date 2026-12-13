using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace CrawlForge.Crawler.Tests.Fetching.TestSupport;

/// <summary>
/// Real loopback HTTPS test server (127.0.0.1 TcpListener + SslStream) serving
/// a self-signed test certificate. Minimal HTTP/1.1 responses with
/// Connection: close; no external network is used. The certificate is generated
/// in-memory per instance (never installed into any store).
/// </summary>
internal sealed class LoopbackHttpsServer : IDisposable
{
    private readonly TcpListener _listener;
    private readonly X509Certificate2 _certificate;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loop;

    public LoopbackHttpsServer(X509Certificate2? certificate = null)
    {
        _certificate = MakeServerUsable(certificate ?? CreateSelfSignedCertificate());
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        Port = port;
        BaseUrl = $"https://127.0.0.1:{port}/";
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Start();
        _loop = Task.Run(ProcessLoopAsync);
    }

    public int Port { get; }

    public string BaseUrl { get; }

    public X509Certificate2 Certificate => _certificate;

    public Func<string, ServerResponse>? Handler { get; set; }

    /// <summary>A validation callback that pins exactly this server's certificate.</summary>
    public RemoteCertificateValidationCallback PinCertificateValidation =>
        (_, certificate, _, _) => certificate is X509Certificate2 presented
            && string.Equals(presented.Thumbprint, _certificate.Thumbprint, StringComparison.OrdinalIgnoreCase);

    public void Dispose()
    {
        _cts.Cancel();
        _listener.Stop();
        try
        {
            _loop.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // Listener teardown races are expected on disposal.
        }

        _cts.Dispose();
        _certificate.Dispose();
    }

    public static X509Certificate2 CreateSelfSignedCertificate(
        DateTimeOffset? notBefore = null,
        DateTimeOffset? notAfter = null)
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
        return request.CreateSelfSigned(
            notBefore ?? DateTimeOffset.UtcNow.AddHours(-1),
            notAfter ?? DateTimeOffset.UtcNow.AddDays(1));
    }

    // Schannel cannot use an ephemeral CreateSelfSigned key directly; a PFX
    // round-trip materializes the key in a form SslStream accepts on Windows.
    private static X509Certificate2 MakeServerUsable(X509Certificate2 certificate) =>
        X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), password: null);

    private async Task ProcessLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_cts.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException or OperationCanceledException)
            {
                return;
            }

            _ = Task.Run(() => HandleAsync(client));
        }
    }

    private async Task HandleAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                using var ssl = new SslStream(client.GetStream(), leaveInnerStreamOpen: false);
                await ssl.AuthenticateAsServerAsync(_certificate, clientCertificateRequired: false,
                    enabledSslProtocols: System.Security.Authentication.SslProtocols.None,
                    checkCertificateRevocation: false).ConfigureAwait(false);

                string request = await ReadHeadersAsync(ssl).ConfigureAwait(false);
                string path = ParsePath(request);
                ServerResponse response = Handler?.Invoke(path) ?? ServerResponse.Text("ok");

                byte[] body = Encoding.UTF8.GetBytes(response.Body);
                string headers = $"HTTP/1.1 {response.StatusCode} {(response.StatusCode == 200 ? "OK" : "Redirect")}\r\n"
                    + "Content-Type: text/plain\r\n"
                    + $"Content-Length: {body.Length}\r\n"
                    + (response.Location is null ? "" : $"Location: {response.Location}\r\n")
                    + "Connection: close\r\n\r\n";
                await ssl.WriteAsync(Encoding.ASCII.GetBytes(headers)).ConfigureAwait(false);
                await ssl.WriteAsync(body).ConfigureAwait(false);
                await ssl.FlushAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or System.Security.Authentication.AuthenticationException or SocketException or ObjectDisposedException)
            {
                // Client rejected the certificate or disconnected; keep serving.
            }
        }
    }

    private static async Task<string> ReadHeadersAsync(Stream stream)
    {
        var buffer = new byte[4096];
        var builder = new StringBuilder();
        while (!builder.ToString().Contains("\r\n\r\n", StringComparison.Ordinal))
        {
            int read = await stream.ReadAsync(buffer).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            builder.Append(Encoding.ASCII.GetString(buffer, 0, read));
        }

        return builder.ToString();
    }

    private static string ParsePath(string request)
    {
        string firstLine = request.Split('\n')[0];
        string[] parts = firstLine.Split(' ');
        return parts.Length >= 2 ? parts[1] : "/";
    }

    internal sealed record ServerResponse(int StatusCode, string Body, string? Location)
    {
        public static ServerResponse Text(string body, int statusCode = 200) => new(statusCode, body, null);

        public static ServerResponse Redirect(string location, int statusCode = 302) => new(statusCode, "", location);
    }
}