# RouteHelper

A small native DLL (built as `RouteHelper.bin`) that Netrix loads for the TUN mode: it sets the tunnel
adapter's address and adds or removes a route. Thin wrapper over the IP Helper API
(`CreateUnicastIpAddressEntry`, `CreateIpForwardEntry2`, `DeleteIpForwardEntry2`).

## Exports

| Export | Managed declaration | Used for |
|---|---|---|
| `ConvertLuidToIndex(ULONG64 luid)` | `RouteHelper.ConvertLuidToIndex` | Wintun gives a LUID, the IP Helper API wants an interface index |
| `CreateIPv4(address, netmask, index)` | `RouteHelper.CreateIPv4` | legacy `AddIPAddress`, kept for the old TAP path |
| `CreateUnicastIP(inet, address, cidr, index)` | `RouteHelper.CreateUnicastIP` | the tunnel adapter's address |
| `CreateRoute(inet, address, cidr, gateway, index, metric)` | `RouteHelper.CreateRoute` | one entry in the TUN route table |
| `DeleteRoute(...)` | `RouteHelper.DeleteRoute` | teardown; the same row that was created must be passed |

Arguments are plain `const char*`, so an address that `inet_pton` rejects returns `FALSE` instead of
throwing. Everything is `__cdecl`.

## Notes

- Needs administrator rights; it changes the machine's routing table.
- x64 only, built with the v143 toolset (pass `-p:PlatformToolset=v145` on a Visual Studio 2026 machine).
- Control Flow Guard is on. `SDLCheck` and `/W4` are on.
- There is no logging: a failure is only the return value, which the managed side turns into a log line.
- `WaitForUnicastIP` and its `WaitGroup` were removed: the wait group could miss its wake-up (the counter was
  decremented outside the mutex) and the only caller was gone.
