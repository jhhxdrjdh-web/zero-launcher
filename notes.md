### Исправления
- **Загрузка картинок и аватаров в Roblox** — убрал агрессивные HTTP/curl-флаги (`DFIntHttpCurlConnectionCacheSize = 64`, `DFIntHttpBatchApi_maxReqs = 50`, `DFIntHttpCacheCleanMinFilesRequired = 0`), из-за которых при работе через VPN/TUN рвались TLS-соединения к `tr.rbxcdn.com` и часть превью оставалась серой.
