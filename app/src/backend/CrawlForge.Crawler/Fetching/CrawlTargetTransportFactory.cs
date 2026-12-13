using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;

namespace CrawlForge.Crawler.Fetching;

/// <summary>
/// Construction of the outbound HTTP transports that talk to the USER-CONFIGURED
/// CRAWL TARGET (FS-CRAWL-001 §2.6 approved boundary class "crawl target/proxy").
/// The governance network boundary (NET-02) approves outbound client construction
/// inside the crawler fetching scope; the execution engine composes these
/// transports but must not construct outbound clients itself.
/// <para>
/// Both crawl transports disable automatic redirects: the fetcher owns redirect
/// observation (durable chain recording, hop caps, loop detection — §5.3), so
/// the handler must never follow redirects silently.
/// </para>
/// </summary>
public static class CrawlTargetTransportFactory
{
    /// <summary>
    /// Creates one crawl-target HTTP client (cookie-aware crawl transport or the
    /// robots-cache transport; both are plain crawl-target traffic).
    /// </summary>
    /// <param name="timeoutSeconds">Per-request timeout in seconds.</param>
    /// <returns>A client with automatic redirects disabled.</returns>
    public static HttpClient Create(int timeoutSeconds) =>
        new(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(timeoutSeconds)
        };

    /// <summary>
    /// Creates a crawl-target HTTP client that records the TLS outcome of every
    /// new HTTPS connection (WP-12-A2/D-046, FS-CRAWL-001 §5.4). The connect
    /// callback performs the same TCP + TLS handshake the default handler does
    /// and feeds <paramref name="recorder"/>; redirect, retry and proxy
    /// behaviour are unchanged (automatic redirects stay disabled, system proxy
    /// defaults apply, and the fetcher owns retries). Certificate validation is
    /// the system default unless a test pins an explicit validation callback.
    /// </summary>
    /// <param name="timeoutSeconds">Per-request timeout in seconds.</param>
    /// <param name="recorder">Outcome store read by the fetcher / execution engine.</param>
    /// <param name="certificateValidation">
    /// Optional validation callback (test pinning only); null keeps the default
    /// system chain validation.
    /// </param>
    /// <returns>A client with automatic redirects disabled and TLS capture on.</returns>
    public static HttpClient CreateWithTlsCapture(
        int timeoutSeconds,
        TlsOutcomeRecorder recorder,
        RemoteCertificateValidationCallback? certificateValidation = null)
    {
        ArgumentNullException.ThrowIfNull(recorder);
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectCallback = (context, cancellationToken) =>
                ConnectWithTlsCaptureAsync(context, recorder, certificateValidation, cancellationToken)
        };
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
    }

    private static async ValueTask<Stream> ConnectWithTlsCaptureAsync(
        SocketsHttpConnectionContext context,
        TlsOutcomeRecorder recorder,
        RemoteCertificateValidationCallback? certificateValidation,
        CancellationToken cancellationToken)
    {
        Uri? uri = context.InitialRequestMessage.RequestUri;
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(context.DnsEndPoint, cancellationToken).ConfigureAwait(false);
            var networkStream = new NetworkStream(socket, ownsSocket: true);
            if (uri is null || !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
            {
                return networkStream;
            }

            var sslStream = new SslStream(networkStream, leaveInnerStreamOpen: false, certificateValidation);
            try
            {
                await sslStream.AuthenticateAsClientAsync(
                    new SslClientAuthenticationOptions { TargetHost = uri.Host },
                    cancellationToken).ConfigureAwait(false);
                recorder.Record(uri, TlsOutcomeRecorder.FromHandshake(sslStream, uri, failure: null));
                return sslStream;
            }
            catch (AuthenticationException ex)
            {
                // Permanent TLS failure: record the classified outcome (§5.4)
                // and rethrow so the fetcher's existing classification is intact.
                recorder.Record(uri, TlsOutcomeRecorder.FromHandshake(sslStream, uri, ex));
                await sslStream.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}