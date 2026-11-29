# Redirector

The per-process redirector used by the **Process** modes. Loaded in-process by `Netrix.exe` as
`Redirector.bin` (the extension is deliberate: a `.dll` in the application folder invites the loader to
resolve it by name). It hooks outbound connections with the NetFilter SDK 2 driver (`nfdriver.sys`, installed
by the app) and relays them through the local SOCKS5 proxy.

## Exports

| Export | Used for |
|---|---|
| `aio_set_logger(callback)` | the app receives the DLL's log lines; without it they go to the debugger output |
| `aio_register(path)` / `aio_unregister(path)` | install or remove the `nfdriver.sys` service |
| `aio_dial(name, value)` | every setting, see the list below; returns `FALSE` on a bad name or a bad regex |
| `aio_init()` / `aio_free()` | start/stop filtering, add/delete the rules, `WSAStartup`/`WSACleanup` |
| `aio_getUP()` / `aio_getDL()` | bytes sent and received, for the status bar |

`aio_dial` names (managed enum `Redirector.NameList`): `AIO_FILTERLOOPBACK`, `AIO_FILTERINTRANET`,
`AIO_FILTERPARENT`, `AIO_FILTERICMP`, `AIO_FILTERTCP`, `AIO_FILTERUDP`, `AIO_FILTERDNS`, `AIO_ICMPING`,
`AIO_DNSONLY`, `AIO_DNSPROX`, `AIO_DNSHOST`, `AIO_DNSPORT`, `AIO_TGTHOST`, `AIO_TGTPORT`, `AIO_TGTUSER`,
`AIO_TGTPASS`, `AIO_CLRNAME`, `AIO_ADDNAME`, `AIO_BYPNAME`. Booleans are sent as `true`/`false`; process
names are regular expressions and are validated here before being stored.

## Ranges never redirected

When *filter intranet* is off, `aio_init` installs allow rules for `127.0.0.0/8`, `::1`, `10.0.0.0/8`,
`100.64.0.0/10`, `169.254.0.0/16`, **`172.16.0.0/12`**, `192.0.0.0/24`, `192.168.0.0/16` and `198.18.0.0/15`.
The 172.16 rule was wrong for years (it added `100.64.0.0/12` again), so Docker, VMware host-only and
corporate ranges were sent to the proxy; fixed in 2.1.x.

## Notes and limits

- **NFAPI is a closed-source kernel driver from ~2020.** Windows 11 with Memory Integrity / HVCI can refuse
  to load old drivers; when that happens Process mode cannot start and only TUN works. Test on the newest
  Windows before shipping a release.
- Needs administrator rights; x64 only. Control Flow Guard is on, `SDLCheck` and `/W4` are on.
- SOCKS5 credentials are limited to 255 bytes per field by the protocol; longer values are rejected with a
  log line instead of being truncated.
- The UDP path copies `NF_UDP_OPTIONS` with `sizeof + optionsLength - 1` on purpose: the struct ends in a
  one-element array.
- There are no automated tests for this DLL. A loopback SOCKS5 server exercising `SocksHelper::Handshake`
  would be the first one worth writing.
