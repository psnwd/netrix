<p align="center">
  <img src=".assets/Netrix.png" width="160" alt="Netrix" />
</p>

<h1 align="center">Netrix</h1>

<p align="center">
  <b>A proxy client for Windows.</b><br />
  Send one app, the whole PC, or other devices through a proxy server.
</p>

<p align="center">
  <img alt="Version" src="https://img.shields.io/badge/version-2.1.5-2f81f7" />
  <img alt="Platform" src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20x64-0078d4" />
  <img alt=".NET" src="https://img.shields.io/badge/.NET-10-512bd4" />
  <img alt="License" src="https://img.shields.io/badge/license-GPLv3-green" />
</p>

<p align="center">
  <a href="#quick-start">Quick start</a> ·
  <a href="#modes">Modes</a> ·
  <a href="#features">Features</a> ·
  <a href="#ad-blocking">Ad blocking</a> ·
  <a href="#gaming">Gaming</a> ·
  <a href="#skip-an-app-or-an-ip">Skip an app or IP</a> ·
  <a href="#troubleshooting">Troubleshooting</a> ·
  <a href="#build">Build</a>
</p>

---

## Quick start

1. **Download** the latest `Netrix.7z` from [Releases](https://github.com/psnwd/netrix/releases) and unpack it anywhere.
2. **Run `Netrix.exe` as administrator.** TUN and Process modes install drivers and change routes.
3. **Add a server:** *Server* menu, or paste a share link and use *Import Servers From Clipboard*, or add a subscription under *Subscription*.
4. **Pick a mode.** If unsure, choose a TUN mode such as **Bypass LAN**.
5. **Press Start.** The number next to each server is its delay in ms; lower is faster.

> New to Netrix? Open **Help > Documentation** inside the app. Hover any control for a tooltip.

<p align="center">
  <img src=".assets/screenshot-modes.png" width="720" alt="Built-in help: modes" />
</p>

## Modes

| Mode | Proxies | Skips by | Needs |
|---|---|---|---|
| **Process** | Chosen programs, or everything except chosen programs | Program (regular expression on its path) | NetFilter driver |
| **TUN** | The whole PC, IPv4 and IPv6 | IP address or range (CIDR) | WinTUN adapter |
| **Share** | Other devices on your network | -- | [Npcap](https://npcap.com) |
| **Web** | Apps that honour the Windows system proxy | Bypass list | Nothing extra |

**Process**: `handle` rules pick the programs to proxy, `bypass` rules pick the ones to leave alone. Rules are regular expressions, e.g. `chrome.exe`. The *Select* button adds every program in a folder, *Scan* lists the `.exe` files in it.
**TUN**: a virtual adapter takes all traffic, so it also covers apps that ignore proxy settings. If your server has no IPv6, Netrix detects it and rejects IPv6 connections so apps fall back to IPv4 at once instead of hanging.
**Web**: sets the Windows system proxy and puts your old values back when you stop, even after a crash.

## Features

### Servers
- Shadowsocks, ShadowsocksR, SOCKS5, SSH, Trojan, VMess, VLESS, WireGuard
- Add by hand, from share links on the clipboard, or from a subscription (refreshed when Netrix opens)
- Delay test with TCP or ICMP ping, repeated while the window is open

### Everything else
- **NAT type test** in the status bar (1 open, 2 restricted, 3 symmetric) using a STUN server you choose
- **Speed and usage** in the status bar: download and upload shown separately, the used total split into ↓/↑ in Settings > Others, and the devices on a shared Wi-Fi hotspot counted as their own `Hotspot` value (or combined in Settings > WinTUN). Share mode counts the devices it forwards
- **Quick-start profiles**: save a server and a mode under a name, then start with one click. Click to use, Ctrl+Click to save, Shift+Click to delete
- **Local DNS** (AioDNS) with a response cache, DNS-over-TLS (`tls://host:853`), and a fallback to the physical adapter's resolver when the tunnel cannot carry traffic — or a *Strict* mode that refuses it
- **Built-in ad blocker** (Options > Ad Blocker): public and custom lists applied through Netrix DNS, the local proxy or the Windows hosts file, with scheduled updates and a never-block list — see [Ad blocking](#ad-blocking)
- **Diagnostics** (Options > Diagnostics): DNS, ad blocker, server connection and a real HTTPS round trip, each with its own duration
- **UDP** relayed through the proxy, with FullCone NAT when the server supports it
- **Safe updates**: the app only installs a release signed with the project key, checks the file hash, and rolls back if applying the update fails
- **Built-in help, tooltips and keyboard shortcuts** (Enter saves Settings, Esc closes small windows)

## Ad blocking

*Options > Ad Blocker...* merges public lists (StevenBlack, AdAway, hagezi, 1Hosts, ...) and any custom hosts, plain-domain or AdGuard style URL into one list, cached in `data\adblock\domains.txt`, and applies it where you choose:

| Layer | Covers | Limit |
|---|---|---|
| **This PC through Netrix DNS** (default) | every app whose lookups go through the tunnel | none: the list is a hash lookup and a query walks its own labels, so 200 000 domains cost the same as one |
| **Traffic through this proxy** | apps that use the local proxy, plus DoH/QUIC clients via TLS and HTTP sniffing | the entries are written into the v2ray config and matched at start, so it is skipped above 25 000 domains while DNS blocking is on |
| **This PC (Windows hosts file)** | even apps that skip the tunnel | Windows reads that file for every lookup, so it stops at 5000 domains. A bigger list is not written, and a block left by an earlier run is removed |

- **Never block**: a domain typed there wins over every list — useful when a list breaks a checkout or a login. Save re-merges the cached lists, so it applies at once.
- **Updates**: sources are fetched with `ETag` / `If-Modified-Since`, so an unchanged list answers `304` and is not downloaded again. A failed download falls back to the cached copy instead of quietly shrinking the list. *Update list now* also reloads the running DNS service, so no restart is needed.
- **Each source** in the dialog shows its rule count, last success and last error.
- **YouTube is out of reach**: in-stream ads are served from the same hosts as the video (`googlevideo.com`), so no DNS or hosts blocker can remove them. Use Brave Shields (Aggressive) or uBlock Origin on Firefox for that; this blocker covers everything else.

If a list cannot be applied, the dialog's status line says why.

## Gaming

*Options > Gaming...* is the window for playing through the tunnel.

- **Path quality**: a test connects a few times through the route in use and reports average round trip, **jitter** (mean difference between samples) and **loss** (probes that never answered). Games feel jitter and loss before they feel the average.
- **Servers**: country from the bundled GeoLite2 database, the delay test's number and a sparkline of recent measurements. *Use best* selects the fastest one in the main window.
- **TUN MTU**: 1500 by default; the gaming preset sets 1400, which keeps game UDP from fragmenting on mobile and CGNAT links. Applied to a running tunnel when you save.
- **Watchdog** (off by default): checks every N seconds that the server still resolves and accepts a connection; after two failures it restarts the tunnel, with a 5-minute back-off after three restarts in a row.
- **Kill switch** (off by default): while started, the firewall's outbound default becomes Block and only Netrix is allowed, so traffic that would leave around a dead tunnel is dropped instead of leaking the real address. It also blocks apps a mode deliberately lets bypass the tunnel, and it cannot be combined with the Wi-Fi hotspot (forwarded traffic comes from a system service). The window reports engaged / unavailable / failed. Restored on Stop and at the next start.
- **Auto profile** (off by default): `game.exe=Profile` rules start a quick-start profile when the game runs and stop it when the game exits.

## Skip an app or an IP

<table>
<tr>
<td width="50%" valign="top">

**Skip a program**

Use a Process mode and add the exe name to its *Bypass* list. The ready-made mode **Global Bypass Apps** proxies everything except a list of apps.

TUN mode cannot skip by program, because Windows routes by address only.

</td>
<td width="50%" valign="top">

**Skip an IP or range**

Use a TUN mode and add the address to its *Bypass* list, e.g. `192.168.0.0/16`. To skip it in every TUN mode, use *Settings > TUN tab > Global Bypass IPs*.

</td>
</tr>
</table>

## Troubleshooting

| Symptom | Try |
|---|---|
| Nothing connects | *Options > Diagnostics...* runs four checks with timings, faster than the log |
| Tunnel is up but pages do not load | Same dialog: if DNS fails but the server connects, the resolver is the problem; if HTTPS fails while resolve works, the server path is |
| TUN mode will not start | Run as administrator; check that `bin\wintun.dll` exists |
| NAT shows **NoUDP** | Pick another STUN server in Settings; if all fail, the proxy server blocks UDP |
| NAT shows **UnsupportedServer** | That STUN server cannot do the test. Use `stun.1und1.de` (the default), `stun.miwifi.com` or `stun.fitauto.ru` |
| One site hangs, others work | Probably IPv6. Look for "no working IPv6 path" in the log |
| Ads still play on YouTube | Expected — in-stream ads share the video's hosts. See [Ad blocking](#ad-blocking) |
| Internet gone after a crash | Start Netrix again; it restores the system proxy and clears stale tunnel routes. Also try *Options > Remove Netrix Firewall Rules* |
| An update broke something | A failed update rolls back to the old files automatically |

## Files

Next to `Netrix.exe`:

| Folder | Contents |
|---|---|
| `data\` | Settings and server list. Back this up. `data\adblock\` holds the merged list, a hosts backup and the per-source cache |
| `mode\` | Mode files, editable as text or JSON |
| `logging\` | Logs, including `tun2socks.log` |
| `bin\` | Helper programs and drivers |

## Build

Needs the .NET 10 SDK, MSBuild with the C++ toolchain, and Go and Rust for the bundled helper programs.

```powershell
.\build.ps1                         # dev build into .\.build\dev (keeps its data\ folder)
.\build.ps1 -Release                # release build into .\.build\release
.\build.ps1 -PlatformToolset v145   # machine with only Visual Studio 2026
dotnet test Tests\Tests.csproj -p:Platform=x64
```

The DNS service has its own tests next to its source; they need `CGO_ENABLED=1` and a MinGW `gcc` on `PATH`, the same toolchain the build uses. CI runs them in the *aiodns* job:

```powershell
cd Other\aiodns; $env:CGO_ENABLED='1'; go test ./...
```

| Path | What it is |
|---|---|
| `Netrix/` | The WinForms app |
| `Redirector/`, `RouteHelper/` | Native C++ helpers (process redirector, route table) |
| `Other/` | Helpers built from source: tun2socks, aiodns, pcap2socks, v2ray-sn, wintun |
| `Storage/` | Files shipped with a release: translations, mode files, STUN list, driver |
| `Tests/` | Unit tests |
| `.docs/` | Notes, task list, performance results |

Toolchain details are in [.docs/CLAUDE.md](.docs/CLAUDE.md). Release signing is described in [sign.ps1](sign.ps1).

## Problems and ideas

What changed in each version: [CHANGELOG.md](CHANGELOG.md).

Open an [issue](https://github.com/psnwd/netrix/issues) and attach the log from the `logging` folder.

## Star history

<a href="https://www.star-history.com/?repos=psnwd%2Fnetrix&type=date&legend=top-left">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=psnwd/netrix&type=date&theme=dark&legend=top-left" />
    <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=psnwd/netrix&type=date&legend=top-left" />
    <img alt="Star History Chart" src="https://api.star-history.com/chart?repos=psnwd/netrix&type=date&legend=top-left" />
  </picture>
</a>

## Credits

Netrix is based on [Netch](https://github.com/NetchX/Netch), Copyright (c) 2019 AmazingDM and Contributors. Third-party components are listed in [Netrix/NOTICE.txt](Netrix/NOTICE.txt).

## License

[GPLv3](LICENSE)
