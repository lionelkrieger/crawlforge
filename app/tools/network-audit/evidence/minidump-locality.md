# Criterion #21 — minidump locality, listing, purge

- Captured artifact: minidump-20261202-062711-096-no3i2rq1.5gp.dmp (4317978 bytes)
- Locality: under the local data directory (C:\Users\lione\AppData\Local\Temp\cf-boundary-e072f22274104093a6bd0c2f02e764c4)
- REST listing: GET /api/diagnostics/artifacts?kind=minidump → present
- Non-loopback connections during capture/list/purge: **0** (required: 0 — never transmitted)
- Purge: DELETE /api/diagnostics/artifacts?kind=minidump → purgedCount ≥ 1; file removed; listing empty