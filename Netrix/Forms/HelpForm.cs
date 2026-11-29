using Netrix.Properties;

namespace Netrix.Forms;

/// <summary>
///     Built-in documentation window (Help menu): topic list on the left, formatted text on the right.
/// </summary>
/// <remarks>
///     Topic text mini-format: "# x" sub-heading, "- Lead|text" bullet with a bold lead, "- text" plain bullet,
///     anything else is a paragraph. URLs become links.
/// </remarks>
public class HelpForm : Form
{
    private static readonly (string Title, string[] Lines)[] Topics =
    {
        ("Getting started", new[]
        {
            "Netrix sends your traffic through a proxy server.",
            "# Three steps",
            "- 1. Add a server|Server menu: add one by hand, import a share link from the clipboard, or add a subscription.",
            "- 2. Pick a mode|Process, TUN, Share or Web. If unsure, use a TUN mode such as \"Bypass LAN\".",
            "- 3. Press Start|The delay column shows how fast each server answers (ms). Lower is better.",
            "Run Netrix as administrator: TUN and Process modes install drivers and change routes."
        }),
        ("Servers", new[]
        {
            "# Supported",
            "- Shadowsocks, ShadowsocksR, SOCKS5, SSH, Trojan, VMess, VLESS, WireGuard",
            "# Adding",
            "- By hand|Server menu, or the Add button.",
            "- Share link|Copy a link (ss://, vmess://, trojan://, ...) then Server > Import Servers From Clipboard.",
            "- Subscription|Subscription > Manage Subscriptions to add the link, Update Servers to refresh. They also refresh when Netrix opens.",
            "# Delay",
            "- Re-tested every few seconds while the window is open. Paused when Netrix is in the tray."
        }),
        ("Modes", new[]
        {
            "# Process",
            "Proxies chosen programs, or everything except chosen programs. Uses the NetFilter driver.",
            "- Handle|programs to proxy. Bypass: programs to skip. Entries are regular expressions, e.g. chrome.exe.",
            "- Global Bypass Apps|ready-made mode: proxy everything except a list of apps.",
            "# TUN",
            "A virtual network adapter. All traffic of the PC goes through it, including IPv6.",
            "- Skips by IP address, not by program.|Handle = IPs to proxy, Bypass = IPs to skip (1.2.3.0/24).",
            "- Settings > TUN tab > Global Bypass IPs|skips IPs in every TUN mode.",
            "- Settings > TUN tab > Share over Wi-Fi hotspot|starts the Windows hotspot from the tunnel, so phones and TVs that join it use the proxy. Off by default.",
            "# Share",
            "Shares the proxy with other devices on your network. Needs Npcap.",
            "# Web",
            "Sets the Windows system proxy (HTTP/HTTPS) and restores it when you stop."
        }),
        ("Skip an app or IP", new[]
        {
            "# Skip a program",
            "- Use a Process mode and add the exe name to its Bypass list (edit button next to the mode list, or Mode > Create Process Mode).",
            "- TUN mode cannot skip by program: Windows routes by address only.",
            "# Skip an IP or range",
            "- Use a TUN mode and add the address to its Bypass list, or to Settings > TUN tab > Global Bypass IPs.",
            "# IPv6",
            "- If the server has no IPv6, Netrix rejects IPv6 connections so apps fall back to IPv4 at once.",
            "- To keep IPv6 out of the tunnel, set ProxyIPv6 to false in the TUNTAP section of data\\settings.json."
        }),
        ("Ad blocker", new[]
        {
            "Options > Ad Blocker... blocks ad, tracker and malware domains. It is off by default.",
            "# Block lists",
            "- Built-in lists|popular public lists (StevenBlack, AdAway, hagezi, 1Hosts, ...). Tick the ones to merge.",
            "- Own list|a hosts, plain-domain or AdGuard style URL. The merged list is cached in data\\adblock\\domains.txt.",
            "# Where it applies",
            "- Traffic through this proxy (host:port)|filters apps that use Netrix's local proxy. Takes effect on the next Start.",
            "- This PC through Netrix DNS|the answer inside Netrix's DNS service is NXDOMAIN, so every app whose lookups go through the tunnel is covered. The list is a hash lookup, so 200 000 entries cost nothing. Turns on with the tunnel.",
            "- If the tunnel cannot carry traffic|the configured resolver stops answering, so the DNS service falls back to the resolvers of the physical network adapter and its gateway. Lookups keep working instead of the whole PC losing DNS; those fallback answers are not filtered.",
            "- This PC (hosts file)|writes 0.0.0.0 entries to the Windows hosts file, so even apps that skip the tunnel are covered. Windows reads that file for every lookup, so it is limited to 5000 domains; a larger list is skipped and the previous block is removed.",
            "- The hosts file has no wildcards|an entry blocks that exact name only. A list cannot be shortened to its parent domains without losing coverage, which is why a big list is not written there at all.",
            "- Never block|exceptions you type in the dialog win over every list, for a store checkout or a login that a list got wrong. Save re-merges the cached lists, so it applies at once.",
            "# Updates",
            "- Update list now|downloads and applies immediately, including the running DNS service.",
            "- Update when Netrix opens|checks the lists at every launch. An unchanged list answers 304 and is not downloaded again.",
            "- Auto update|refreshes every N hours, or daily at a time you choose.",
            "- YouTube|in-stream ads come from the same hosts as the video, so no DNS or hosts blocker removes them. Use Brave Shields or uBlock Origin for that."
        }),
        ("Gaming", new[]
        {
            "Options > Gaming... measures the path and switches the helpers on and off.",
            "# Path quality",
            "- Round trip, jitter and loss|ten to twelve probes on the route in use. Jitter is the mean difference between consecutive samples; loss is the share of probes that never answered.",
            "- History|a sparkline of the last twenty measurements. A flat high line is a busy route, a spiky line is an unstable one.",
            "- Country|looked up in the bundled GeoLite2 database, so the remark does not have to encode the region.",
            "- Use best|selects the server with the lowest known delay in the main window.",
            "# Switches",
            "- TUN MTU|1500 by default. 1400 keeps game UDP from fragmenting on mobile and CGNAT links; the gaming preset sets it.",
            "- Watchdog|every N seconds Netrix checks that the server still resolves and accepts a connection. After two failures the tunnel is stopped and started again, and the window state follows.",
            "- Kill switch|while started, the firewall blocks outbound traffic from every program except Netrix, so traffic that would leave around a dead tunnel is dropped instead of leaking the real address. It also blocks apps a mode deliberately lets bypass the tunnel, and it cannot be used together with Share over Wi-Fi hotspot: forwarded device traffic is sent by a system service, which the switch would have to allow for every service. The window says when it is engaged, unavailable or failed. The previous firewall state is restored on Stop and at the next start.",
            "- Auto profile|one rule per line, game.exe=Profile, using the quick-start profiles from the main window. When the game appears the profile starts; when it exits the profile stops, even if it was still starting."
        }),
        ("Nothing loads", new[]
        {
            "Options > Diagnostics... runs four checks and prints each one with its duration, which is faster than reading logging\\application.log.",
            "- From a shell|Netrix.exe --diagnostics runs the same checks, prints them in the console, writes logging\\diagnostics.txt and exits with 0 when everything answered.",
            "- DNS lookup|whether names resolve at all, and what the resolver of the moment answers.",
            "- Ad blocker (DNS)|whether a known ad domain still resolves, i.e. whether the block list is in effect.",
            "- Server connection|whether the server host resolves and accepts a TCP connection on its port.",
            "- HTTPS through Netrix|a real request without a proxy argument, so it uses the same route and DNS as your apps.",
            "# Reading the result",
            "- DNS fails, server OK|the tunnel is up but its resolver does not answer: check the DNS tab and whether the server blocks DNS.",
            "- Server fails|the server is down, the port is closed or the hostname is stale. Try another server.",
            "- Everything passes but one app is broken|that app bypasses the tunnel, uses its own DNS-over-HTTPS, or ignores the system proxy."
        }),
        ("Status bar", new[]
        {
            "# NAT type",
            "- 1|open, best for games and voice.",
            "- 2|restricted.",
            "- 3|symmetric, hard for peer-to-peer.",
            "- NoUDP|the server does not relay UDP, or the STUN server is blocked.",
            "- UnsupportedServer|the STUN server cannot do the test. Pick another in Settings.",
            "Click the NAT label to test again.",
            "# Speed",
            "- TUN mode shows download and upload separately.",
            "- Share mode counts what pcap2socks forwarded, so devices on a shared hotspot are included.",
            "- With Share over Wi-Fi hotspot, the traffic of the devices that joined is shown as its own Hotspot value.",
            "- Settings > WinTUN > Combine hotspot usage in the total|adds the hotspot value to Used instead of showing it separately.",
            "- Settings > Others > Show download and upload separately|also splits the used total into ↓ and ↑. The local port text is hidden while an extra value is shown; hover the status text to see the ports."
        }),
        ("Files", new[]
        {
            "Folders next to Netrix.exe:",
            "- data|settings and server list. data\\adblock holds the block list and a hosts backup.",
            "- mode|mode files, editable as text or JSON.",
            "- logging|logs, including tun2socks.log.",
            "- bin|helper programs and drivers."
        }),
        ("Troubleshooting", new[]
        {
            "# Nothing connects",
            "- Check the server delay, then read logging\\application.log.",
            "# TUN will not start",
            "- Run as administrator. Check that bin\\wintun.dll exists.",
            "# NAT shows NoUDP",
            "- Try another STUN server. If all fail, the proxy server blocks UDP.",
            "# Internet gone after a crash",
            "- Start Netrix again: it restores the system proxy. Also try Options > Remove Netrix Firewall Rules.",
            "# A site hangs, others work",
            "- It may be IPv6. Look for \"no working IPv6 path\" in the log.",
            "# Update broke it",
            "- A failed update rolls back to the old files automatically."
        }),
        ("About", new[]
        {
            "Netrix is a free Windows proxy client (GPLv3).",
            "# Links",
            "- Source and releases|https://github.com/psnwd/netrix",
            "- Report a problem|https://github.com/psnwd/netrix/issues",
            "# Credits",
            "Netrix is based on Netch by AmazingDM and contributors (https://github.com/NetchX/Netch). Third-party components are listed in NOTICE.txt."
        })
    };

    private readonly ListBox _topics = new()
    {
        Dock = DockStyle.Left,
        Width = 190,
        BorderStyle = BorderStyle.None,
        Font = new Font("Segoe UI", 10.5f),
        ItemHeight = 30,
        DrawMode = DrawMode.OwnerDrawFixed,
        IntegralHeight = false,
        BackColor = SystemColors.ControlLight
    };

    private readonly Panel _page = new() { Dock = DockStyle.Fill, Padding = new Padding(32, 24, 24, 12), BackColor = SystemColors.Window };

    private readonly RichTextBox _text = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        BorderStyle = BorderStyle.None,
        BackColor = SystemColors.Window,
        DetectUrls = true,
        Font = new Font("Segoe UI", 10.5f)
    };

    private readonly Font _h1 = new("Segoe UI Semibold", 18f);
    private readonly Font _h2 = new("Segoe UI Semibold", 12f);
    private readonly Font _body = new("Segoe UI", 10.5f);
    private readonly Font _bold = new("Segoe UI Semibold", 10.5f);
    private readonly Font _gap = new("Segoe UI", 4f); // tiny blank line = paragraph spacing

    public HelpForm()
    {
        Icon = Resources.icon;
        Text = "Netrix Help";
        Size = new Size(880, 620);
        MinimumSize = new Size(640, 420);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
                Close();
        };

        _text.LinkClicked += (_, e) =>
        {
            if (e.LinkText is { } link)
                Utils.Utils.Open(link);
        };
        _topics.DrawItem += DrawTopic;
        _topics.SelectedIndexChanged += (_, _) => Render(_topics.SelectedIndex);
        _topics.Items.AddRange(Topics.Select(t => (object)t.Title).ToArray());

        _text.BulletIndent = 14;
        _page.Controls.Add(_text);
        Controls.Add(_page);
        Controls.Add(_topics);
        _topics.SelectedIndex = 0;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _h1.Dispose();
            _h2.Dispose();
            _body.Dispose();
            _bold.Dispose();
            _gap.Dispose();
            _page.Dispose();
            _topics.Font.Dispose();
            _text.Font.Dispose();
        }

        base.Dispose(disposing);
    }

    private void DrawTopic(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0)
            return;

        var selected = (e.State & DrawItemState.Selected) != 0;
        using var back = new SolidBrush(selected ? SystemColors.Highlight : _topics.BackColor);
        e.Graphics.FillRectangle(back, e.Bounds);

        var bounds = e.Bounds;
        bounds.X += 14;
        TextRenderer.DrawText(e.Graphics,
            Topics[e.Index].Title,
            _topics.Font,
            bounds,
            selected ? SystemColors.HighlightText : SystemColors.ControlText,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
    }

    private void Render(int index)
    {
        var (title, lines) = Topics[index];

        _text.SuspendLayout();
        _text.Clear();
        _text.SelectionIndent = 0;

        Add(title + "\n", _h1, SystemColors.ControlText, 0);

        foreach (var line in lines)
        {
            if (line.StartsWith("# "))
            {
                Add(line[2..] + "\n", _h2, SystemColors.Highlight, 0, spaceBefore: true);
            }
            else if (line.StartsWith("- "))
            {
                var item = line[2..];
                var split = item.IndexOf('|');
                if (split > 0)
                {
                    Add(item[..split] + " – ", _bold, SystemColors.ControlText, 6, bullet: true, hanging: 14);
                    Add(item[(split + 1)..] + "\n", _body, SystemColors.ControlText, 6, bullet: true, hanging: 14);
                }
                else
                {
                    Add(item + "\n", _body, SystemColors.ControlText, 6, bullet: true, hanging: 14);
                }
            }
            else
            {
                Add(line + "\n", _body, SystemColors.ControlText, 0);
            }

            if (!line.StartsWith("# "))
                Add("\n", _gap, SystemColors.ControlText, 0);
        }

        _text.SelectionStart = 0;
        _text.SelectionLength = 0;
        _text.ResumeLayout();
    }

    private void Add(string s, Font font, Color color, int indent, bool bullet = false, bool spaceBefore = false, int hanging = 0)
    {
        _text.SelectionStart = _text.TextLength;
        _text.SelectionLength = 0;
        _text.SelectionIndent = indent;
        _text.SelectionHangingIndent = hanging;
        _text.SelectionBullet = bullet;
        _text.SelectionFont = font;
        _text.SelectionColor = color;
        _text.SelectedText = spaceBefore ? "\n" + s : s;
    }
}
