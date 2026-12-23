/**
 * Renderer Content-Security-Policy (WP-12-14, G21; FS-CRAWL-002 §8.9).
 *
 * The renderer loads only the local UI bundle: `default-src 'self'` with
 * exactly the two exception classes the spec allows elsewhere in the product
 * (the sandboxed crawl preview and user-granted plugin destinations, both of
 * which live inside isolated frames with their own CSP). The loopback backend
 * origin (REST + SignalR WebSocket) is the only connect target; a non-loopback
 * origin is rejected here so a remote endpoint can never be allowlisted by
 * accident (network boundary, FS-CRAWL-001 §2.6).
 *
 * Electron main applies the returned header through
 * `session.defaultSession.webRequest.onHeadersReceived`; this module is pure
 * so the policy is unit-provable.
 */

/** Loopback host spellings accepted for the backend origin. */
const LOOPBACK_HOSTS: ReadonlySet<string> = new Set(['127.0.0.1', 'localhost', '[::1]', '::1']);

/** Header name Electron main sets on renderer responses. */
export const RENDERER_CSP_HEADER = 'Content-Security-Policy';

/**
 * Builds the renderer CSP header value.
 *
 * @param backendOrigin Loopback backend origin (e.g. `http://127.0.0.1:51234`)
 *   or null when no backend is configured. Its HTTP and WebSocket origins are
 *   added to `connect-src`; everything else stays `'self'`.
 * @returns The policy string.
 * @throws Error when the origin is not loopback (network-boundary violation).
 */
export function buildRendererCsp(backendOrigin: string | null = null): string {
  const connectSources = ["'self'"];
  if (backendOrigin !== null && backendOrigin.length > 0) {
    const url = new URL(backendOrigin);
    if (!LOOPBACK_HOSTS.has(url.hostname)) {
      throw new Error(`Renderer CSP refuses a non-loopback backend origin (${url.hostname}).`);
    }

    connectSources.push(url.origin);
    const socketProtocol = url.protocol === 'https:' ? 'wss:' : 'ws:';
    connectSources.push(`${socketProtocol}//${url.host}`);
  }

  const directives: readonly (readonly [string, readonly string[]])[] = [
    ['default-src', ["'self'"]],
    ['script-src', ["'self'"]],
    // Mantine injects runtime style tags; styles carry no code execution.
    ['style-src', ["'self'", "'unsafe-inline'"]],
    ['img-src', ["'self'", 'data:']],
    ['font-src', ["'self'"]],
    ['connect-src', connectSources],
    ['worker-src', ["'self'"]],
    ['frame-src', ["'self'"]],
    ['object-src', ["'none'"]],
    ['media-src', ["'none'"]],
    ['base-uri', ["'none'"]],
    ['form-action', ["'none'"]],
    ['frame-ancestors', ["'none'"]]
  ];

  return directives.map(([name, values]) => `${name} ${values.join(' ')}`).join('; ');
}
