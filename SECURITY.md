# Security policy

Netrix is a proxy client that runs as administrator, loads helper drivers and rewrites proxy and route settings on the
machine. Please report security problems privately so they can be fixed before they are public.

## Supported versions

Only the latest release receives fixes. Older versions are not supported.

| Version | Supported |
| --- | --- |
| 2.1.x (latest) | yes |
| older | no |

## Reporting a vulnerability

Do **not** open a public issue, discussion or pull request for a vulnerability. Use GitHub's private reporting instead:

1. Open the [Security tab](https://github.com/psnwd/netrix/security) of the repository.
2. Choose **Advisories** → **Report a vulnerability**.

If private reporting is not available, open a short issue that asks for a private channel and contains no details, and
wait for a reply.

Please include as much as you can:

- the Netrix version (`Options` → version label, or `Netrix.exe --diagnostics`) and the Windows version;
- the mode in use (Process, TUN, Share, Web) and the server protocol;
- steps to reproduce, and the impact you expect;
- relevant lines from `logging\application.log` and the mode's own log, with server addresses, usernames and passwords
  removed.

Do not attach full settings or subscription links unless they are needed; redact tokens and addresses first.

## Scope

In scope: the Netrix application and its native helpers (Redirector, RouteHelper, the bundled update mechanism and the
configuration handling), including privilege boundaries around administrator rights, drivers and local proxy ports.

Out of scope for this repository: vulnerabilities in third-party components (v2ray/Xray, wintun, pcap2socks, aiodns,
Npcap, the .NET runtime). Report those upstream, but tell us as well when Netrix's use of them makes the issue
exploitable.

## What to expect

This is a spare-time project, so response times are best effort and there is no bug bounty. Confirmed issues are fixed
in the next release and credited in the advisory unless you ask otherwise.
