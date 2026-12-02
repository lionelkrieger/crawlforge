# Criterion #14 / §2.6 — destination transfer classification

- User endpoint (loopback stand-in): http://127.0.0.1:60360/ingest
- Deliveries received: 1
- Authorization carried: Bearer USER-WEBHOOK-TOKEN-boundary (user's bearer token)
- Transfer-phase connections: 6; addressed to user endpoint or backend: 6
- Connections to any other destination during transfer: **0** (required: 0)
- Non-loopback across the whole run (crawl + export + transfer): **0** (required: 0)

Raw observations: destination-transfer-connections.csv