# Criterion #22 — loopback-only listener sweep

Active surfaces: Kestrel REST + SignalR hub/SSE (port 51527),
MCP loopback server, intercepting proxy (port 51529).

| Local address | Port | Loopback |
|---|---|---|
| 127.0.0.1 | 51527 | True |
| 127.0.0.1 | 51529 | True |

- Listeners observed: 2
- Non-loopback listeners: **0** (required: 0)
- Backend port present: True
- Proxy port present: True