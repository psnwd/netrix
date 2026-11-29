# Changelog

All notable changes to Netrix. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

## [2.1.6] - 2026-11-29

### Security
- pcap2socks: removed the `atty` dependency (potential unaligned read on Windows; the crate is unmaintained) and updated `regex`, `thread_local`, `lru` and `tokio` to versions without known advisories.

### Changed
- tun2socks: `github.com/miekg/dns` 1.1.73, `golang.org/x/sys` 0.47.0 and `golang.org/x/net` 0.57.0.
- Dependabot covers the Cargo and tun2socks groups and labels its pull requests.
- Added a code of conduct and a pull request template.

## [2.1.5] - 2026-11-29

### Fixed
- Update prompt: the release notes lost their list layout. Every bullet was drawn on a line of its own above its text, numbered items got a second marker, wrapped lines started at the margin instead of under the text, and an empty line was left between all items. Bullets, numbers and wrapped lines are aligned again and headings get their own size.

### Changed
- NuGet: MaxMind.GeoIP2 6.2.0, Nullable.Extended.Analyzer 1.19.0, MSTest 4.5.3 and coverlet.collector 10.1.1.

## [2.1.4] - 2026-11-29

### Changed
- Dependencies: pcap2socks uses `lru` 0.16.3, and tun2socks uses `golang.org/x/sys` 0.45.0 with `golang.org/x/net` 0.55.0, so its module now requires Go 1.25 and the shipped DLL is built with Go 1.25 instead of 1.17.1.
- NuGet: TraceEvent 4.0.2, Microsoft.VisualStudio.Threading 18.12.1, CsWin32 0.3.371, System.Management 11.0.0, System.ServiceProcess.ServiceController 11.0.0, Serilog 4.4.1, Serilog.Extensions.Hosting 11.0.0, Microsoft.NET.Test.Sdk 18.12.0.
- GitHub Actions are on their current majors (checkout 7, setup-dotnet 6, cache 6, setup-go 7, setup-msbuild 3, upload-artifact 7, download-artifact 8, codeql-action 4, dependency-review-action 5, action-gh-release 3, stale 11).

## [2.1.3] - 2026-11-29

### Added
- Status bar: **Show download and upload separately** (Settings > Others) splits the used traffic into `↓` and `↑`. While it is on the local port text is hidden to make room; hover the status text to see the ports.
- **Wi-Fi hotspot usage** in the status bar: devices on *Share over Wi-Fi hotspot* are counted from the virtual access point adapter and shown as `Hotspot: <total>`, because Windows' sharing service forwards their traffic and it does not reliably cross the tunnel. *Settings > WinTUN > Combine hotspot usage in the total* adds it to **Used** instead. While the extra value is shown, the local port text is hidden.
- Share mode (shared hotspot): the status bar shows the traffic of the connected devices. pcap2socks, which forwards them, now reports its own byte counters; ETW never saw this traffic because the proxied connections are loopback.
- **DNS statistics** (Ad Blocker > Statistics...): lookups answered and refused by Netrix DNS, the names refused most often, the latest queries and a reset, read from counters the DNS service keeps in memory.
- Ad blocker: optional **hagezi DoH** list, which refuses the well-known DNS-over-HTTPS endpoints so a device cannot bypass the blocker with its own resolver.
- **Diagnostics window** (Options > Diagnostics): the four checks with their result and duration, plus copy and re-run, instead of a message box.

### Changed
- Status bar **Used** is the total of download and upload, and Process/Web modes count upload too (ETW send events), so all modes can show both speeds instead of `↑↓`.
- Gaming window: the options block is a table, so a longer label in one language cannot overlap a control in the other column.
- Redirector: its native log lines are forwarded to `application.log` instead of the debugger output, and the unused `RefreshIPTable` export was removed.
- Release notes: one markdown renderer draws headings, bullets, quotes, code and links for the update prompt.

### Fixed
- Traffic display: an amount of 1 KiB or less showed `0 B`, and an exact multiple of a unit stayed in the smaller one (`1024 KiB` for a MiB). Units are now picked from the real value.

## [2.1.2] - 2026-11-29

### Fixed
- The "update available" prompt put the whole release section into a message box, so the window grew as tall as the changelog and overflowed the screen. The notes now open in a resizable, word-wrapped, scrollable dialog sized from the working area, with the markers stripped and headings emphasised.

## [2.1.1] - 2026-11-29

### Added
- **Gaming window** (Options > Gaming...): every server with its country (bundled GeoLite2), delay and a sparkline of the last measurements, plus a path test that reports average round trip, **jitter** and **packet loss**. *Use best* selects the fastest server in the main window.
- **TUN MTU setting** (1280–1500, default 1500) and a gaming preset of 1400, for links where game UDP fragments.
- **Watchdog**: while the tunnel runs, checks that the server still resolves and accepts a connection every N seconds; after two failures the tunnel is restarted and the window follows.
- **Kill switch** (off by default): while started, the default outbound firewall action becomes Block and only Netrix's own programs are allowed, so traffic that would bypass a dead tunnel is dropped instead of leaking the real address. State is restored on stop, on exit and at the next start. It cannot be combined with the Wi-Fi hotspot (forwarded traffic is sent by a system service) and the window says when it is engaged, unavailable or failed.
- **Auto profile** (off by default): `game.exe=Profile` rules start a quick-start profile when the game runs and stop it when the game exits, even if the start was still in progress.
- **Options > Diagnostics...**: four checks — DNS lookup, ad blocker in DNS, server TCP connection, and a real HTTPS round trip — each with its own duration, so "the tunnel is up but nothing loads" can be located instead of guessed from the log.
- Ad blocker: **Never block** list; exceptions win over every source and are applied on Save.
- Ad blocker: each source in the list shows its rule count, last success and last error.
- DNS: **Strict** option on the AioDNS tab, which answers SERVFAIL instead of falling back to the ISP's resolver.

### Changed
- CI: CodeQL analyses the app on push, pull request and weekly; dependency review fails a PR that adds a package of moderate or worse severity; the release job verifies its own signature with the public key compiled into the app. Locked restore was dropped again: a single-file publish makes the SDK inject `Microsoft.NET.ILLink.Tasks`, which the lock file cannot know, so it only ever failed the release build.
- Ad blocker: sources are fetched with `If-None-Match`/`If-Modified-Since`. An unchanged list answers 304, comes from `data\adblock\cache` and costs no bandwidth, and a failed download falls back to that cached copy instead of silently shrinking the list.
- Ad blocker: *Update list now* and the automatic refresh reload the running DNS service, so a new list no longer needs a tunnel restart.
- Ad blocker: above 25 000 domains the v2ray routing rule is skipped when DNS blocking is on, because every entry is written into the proxy config and matched at start; the DNS block covers the same names.
- Hotspot: a stale `PreferredPublicInterface` that points at an adapter which no longer exists is dropped on start, the same way stale tunnel routes are cleaned up.
- `application.log` is capped at 10 MB with three parts.

### Fixed
- DNS lookups were cached with no expiry, and the cache was only cleared from a manual menu item: a dynamic DNS server name kept dialling the address it had at launch, so a Start after the provider moved the IP failed until Netrix was restarted. Answers now live 60 s.
- A new version that crashed before its window appeared could not be rolled back: the old files were deleted at the next start. A marker is written before the files are replaced; if the next start still finds it, the `*.old` files are restored.
- Block lists lost every `_` name (`_dmarc`, `_acme-challenge`); the validator now accepts an underscore.
- **Security**: `Arguments.Format` joined values with spaces, so a server username or password from a subscription became extra flags on `pcap2socks.exe`, which runs as administrator. Values are quoted with the `CommandLineToArgvW` rules; mode flags are untouched. Measured effect of the unquoted form: clap rejects a repeated `--destination`, so the failure was "Share mode does not start" (and a password containing a space always failed), not traffic redirected — see `Other/pcap2socks/VENDORED.md`.
- **Security**: firewall rules were owned by a plain string prefix, so a sibling folder such as `Netrix-old` could lose its rules, and any `.exe` dropped into a user-writable `data\` got an inbound allow rule. Ownership is a path comparison on a directory boundary and content folders are skipped.
- **Security**: `Utils.Open` passed a path as an unquoted `explorer.exe` argument; a comma or quote in a folder or mode name was parsed as explorer switches. The path now goes to ShellExecute directly.
- Ad blocker: "Never block" and `@@` exceptions were subtracted with an exact match while blocking matches suffixes, so allowing `example.com` left `pagead2.example.com` blocked.
- Ad blocker: a list read back from `data\adblock\domains.txt` was not re-validated before being written into the hosts file; invalid lines are now ignored and counted.
- Web: a user supplied list URL was read into one string with no size limit; a body over 64 MB is now refused.

## [2.1.0] - 2026-11-29

### Added
- **Built-in ad blocker** (Options > Ad Blocker..., off by default). Merges popular public lists (StevenBlack, AdAway, hagezi, 1Hosts, ...) plus any custom hosts/domain/AdGuard URL, caches the result in `data\adblock\domains.txt`, and applies it in three places: traffic through the local proxy (host:port, via a v2ray router rule and TLS/HTTP sniffing for TUN), Netrix's own DNS service (NXDOMAIN, a map lookup so the list size costs nothing), and optionally this PC through the Windows hosts file (capped at 5000 domains, which is what the file can take). Includes a manual *Update list now* button, auto update every N hours or daily at a chosen time, and an on-start refresh when the list is missing or overdue.
- **Share over Wi-Fi hotspot** (Settings > WinTUN, off by default): starts the Windows hotspot from the tunnel, so devices that join it browse through the proxy. Windows never offers a Wintun adapter in the Mobile hotspot list, so Netrix writes the tunnel as the hotspot's public interface (`PreferredPublicInterface`) and starts tethering from its own connection profile; on Stop it stops the hotspot it started and restores the previous interface.
- TUN mode now gives the tunnel adapter a DNS server (the resolver of the physical adapter it runs over), which is what Windows needs to report the tunnel as a working internet connection.

### Changed
- Target framework `net10.0-windows10.0.19041.0` for the Windows SDK projections used by the hotspot API.
- Ad blocker: blocking through the Windows hosts file is now opt-in and is skipped when the merged list is larger than 5000 domains. Merging StevenBlack and AdAway gives about 82 000 domains, and Windows resolves every name through that file: a DNS cache flush then took 32 s and each fresh lookup hundreds of ms, so the machine behaved as if it had no network at all. Such a list is removed from the hosts file automatically (proxy blocking still covers the same domains).
- Ad blocker: a new **This PC through Netrix DNS** scope blocks in `aiodns` instead of the hosts file. The merged list is loaded into a map and a query walks its own labels, so 82 000 or 200 000 entries cost the same as one; a blocked name is answered with NXDOMAIN. This covers every app whose lookups go through the tunnel, which is the whole point of TUN mode, and it is on by default.
- hagezi sources point at `wildcard/<name>-onlydomains.txt`; the old `domains/<name>.txt` paths answer 404. Saved settings are migrated on load.

### Fixed
- DNS service: a tunnel that cannot carry traffic used to take the machine's name resolution down with it, because both upstreams are routed through the tunnel. Lookups now fall back to the resolvers of the physical adapter and then its gateway (never back into the service itself), instead of every query timing out.
- Ad blocker: the refresh on start ran while the tunnel was still being built, so a source could fail with "no data" (AdAway did) and be dropped for that run. It now waits 10 s, and a source that fails at the connection level is retried once after 8 s.
- Ad blocker: a failed list download was retried every 30 s for the whole session, re-downloading and re-parsing megabytes each time. Retries now back off from 5 min to 2 h and reset on success.
- Start no longer runs `DnsFlushResolverCache`, which blocked every lookup on the machine while an oversized hosts file existed.
- Share over Wi-Fi hotspot: awaiting the WinRT tethering operation threw `NullReferenceException` from the awaiter, so the hotspot never started; the call now goes through a Task with its own error handling.

## [2.0.0] - 2026-10-11

Netrix is a fork of [Netch](https://github.com/NetchX/Netch) 1.9.7 by AmazingDM and contributors. Version 2.0.0 moves the project to .NET 10, rebuilds the bundled helper programs from source, and adds a new name, logo, documentation and tests.

### Added
- **Web mode**: sets the Windows system proxy and restores the old values when you stop, even after a crash.
- **IPv6 in TUN mode** (`ProxyIPv6`, on by default). IPv6 now goes through the tunnel instead of bypassing it. If the server has no working IPv6 path, Netrix detects it at start and rejects IPv6 connections so apps fall back to IPv4 at once.
- **Download and upload speed** shown separately in TUN mode, read from the tunnel itself.
- **Built-in Help window** (Help > Documentation) with topics for servers, modes, skipping apps and IPs, the status bar, files and troubleshooting.
- **Tooltips** on the main window, Settings, the mode editors and the Subscription window.
- **Signed updates**: releases are signed with an ECDSA P-256 key (`sign.ps1`); the app refuses an unsigned or badly signed update.
- **Global Bypass Apps** sample mode: proxy everything except a list of apps.
- **DNS response cache** in aiodns and the tun2socks DNS handler.
- **Benchmark script** `.docs/bench.ps1` and results in `.docs/PERF.md`.
- **Tests**: 41 unit tests (share links, mode and settings JSON, controllers, updater, signatures, IPv6 probe, update checker).
- Keyboard shortcuts: Enter saves Settings, Esc closes Help and About.
- `.\build.ps1 -Release` builds into `.build\release`; the default builds into `.build\dev`.
- `CHANGELOG.md`.

### Changed
- **Renamed Netch X to Netrix**: project, namespace, folders, executable (`Netrix.exe`), release archive (`Netrix.7z`), window text, new logo and icon. The original Netch is credited in the README and `NOTICE.txt`.
- **.NET 6 to .NET 10** (x64); NuGet packages refreshed (Serilog, CsWin32 stable, MaxMind, TraceEvent, Stun.Net, SingleInstance and others).
- **tun2socks** is rebuilt from recovered source (`Other/tun2socks`): larger relay buffer, larger TCP window, panics and logs written to `logging\tun2socks.log`.
- **pcap2socks** source is vendored (`Other/pcap2socks`) and built from source; the upstream project is archived.
- **aiodns**: Go 1.25 and miekg/dns 1.1.73.
- The interface metric is set with the Windows IP Helper API instead of starting `netsh.exe`.
- `WebRequest` replaced by `HttpClient`.
- Default STUN server is `stun.1und1.de`; the server list only has servers that support the NAT test (`stun.1und1.de`, `stun.miwifi.com`, `stun.fitauto.ru`).
- Font is Segoe UI.
- Start-up: the slow logging work runs after the window is shown; the delay test pauses while the window is minimized or in the tray; the `wintun.dll` check skips hashing when size and time match.
- CI: GitHub Actions updated; tests run in their own job next to the build; caches keyed with `hashFiles`; `release.yml` reuses `build.yml` and takes its release notes from this file; Dependabot is weekly and grouped.
- The update checker and links point to `github.com/psnwd/netrix`.
- All Chinese comments and developer messages translated to English. The Chinese interface translation (`zh-CN`) is unchanged.
- README rewritten.

### Fixed
- aiodns crashed Netrix when an upstream DNS lookup failed.
- TUN mode leaked IPv6 traffic outside the tunnel.
- IPv6 connections hung when the server had no IPv6 path.
- Stop could leave the window stuck in "Stopping" or throw when the helper process had already died; each part now stops on its own with a 15 s limit, and route cleanup steps no longer skip each other.
- A helper process that exits before printing a start keyword now fails at once instead of after a 50 s wait.
- Share links: SOCKS5 wrote the password as `&user=`; the SOCKS5 type name did not match; WireGuard links threw on write and parse; `ShareMode.Argument` was not saved.
- Update: a failed apply now restores every `.old` file; the asset is picked by name, not first in the list; a download with the wrong hash is deleted.
- The update check threw when the repository had no releases.
- The Help window opens in the centre of the screen.
- Unfreed memory in the port helper.

### Security
- Updates are verified with a signature, not only a hash from the same release.
- `TLS AllowInsecure` has a warning in its tooltip.

### Removed
- Telegram links and badges, and the website links (there is no site yet).
- `RedirectorTester` (unused .NET Framework test harness) and `Other/_Archive` (build scripts of removed components).
- The Chinese issue templates and the JetBrains sponsor block.

[2.0.0]: https://github.com/psnwd/netrix/releases/tag/2.0.0
[2.1.0]: https://github.com/psnwd/netrix/releases/tag/v2.1.0
[2.1.1]: https://github.com/psnwd/netrix/releases/tag/v2.1.1
[2.1.2]: https://github.com/psnwd/netrix/releases/tag/v2.1.2
[2.1.3]: https://github.com/psnwd/netrix/releases/tag/v2.1.3
[2.1.4]: https://github.com/psnwd/netrix/releases/tag/v2.1.4
[2.1.5]: https://github.com/psnwd/netrix/releases/tag/v2.1.5
[2.1.6]: https://github.com/psnwd/netrix/releases/tag/v2.1.6
