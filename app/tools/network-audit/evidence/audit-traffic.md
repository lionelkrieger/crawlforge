# Criterion #3 — audit-time traffic classification

- Crawl target: http://127.0.0.1:62210/ (loopback), requests served: 7
- Known product ports: target=62210, backend=62211, mcp=62212
- Audit 1: status=Completed, phase=Finalizing
- Observed connections during run: 37
- Non-loopback observations: **0** (required: 0)
- Connections to unknown ports: **0** (required: 0 — no tunneling of local services)

Raw observations: audit-traffic-connections.csv