# Criterion #22/#16 — non-loopback unreachability

Backend port 51530 probed via every non-loopback IPv4
interface of this machine:

- 172.31.96.1:51530 → unreachable
- 192.168.8.104:51530 → unreachable

Interfaces probed: 2 (0 means the machine has no
non-loopback IPv4 interface; the listener sweep still proves loopback-only binds).