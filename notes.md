### Исправления
- **Высокий пинг из лаунчера** — убрал принудительные сетевые флаги (`DFIntRakNetResendRttMultiple = 1`, `DFIntConnectionMTUSize = 1400`, `DFIntMaxProcessPacketsJobScaling = 200`). Из-за них при игре через VPN/TUN возникал шторм повторных пакетов и пинг улетал до 600–700+ мс.
