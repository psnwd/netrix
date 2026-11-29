using System.Text;
using Microsoft.VisualStudio.Threading;
using Netrix.Forms;
using Netrix.Interfaces;
using Netrix.Models;
using Netrix.Models.Modes;
using Netrix.Models.Modes.ShareMode;
using Netrix.Servers;
using Netrix.Utils;

namespace Netrix.Controllers;

public class PcapController : Guard, IModeController
{
    /// <summary>
    ///     Prefix of the traffic lines the helper prints, see <c>Other/pcap2socks/crate/src/main.rs</c>
    /// </summary>
    private const string TrafficPrefix = "netrix-traffic ";

    private readonly LogForm _form;
    private ShareMode _mode = null!;
    private Socks5Server _server = null!;

    private readonly object _trafficLock = new();
    private (ulong Download, ulong Upload)? _traffic;

    /// <summary>
    ///     Bytes forwarded to and from the connected devices, as counted by pcap2socks itself; null until the first
    ///     report arrives. ETW cannot see this traffic: the connections to the local SOCKS5 server are loopback.
    /// </summary>
    public (ulong Download, ulong Upload)? Traffic
    {
        get
        {
            lock (_trafficLock)
                return _traffic;
        }
    }

    public PcapController() : base("pcap2socks.exe", encoding: Encoding.UTF8)
    {
        _form = new LogForm(Global.MainForm);
        _form.CreateControl();
    }

    protected override IEnumerable<string> StartedKeywords { get; } = new[] { "└" };

    public override string Name => "pcap2socks";

    public ModeFeature Features => ModeFeature.SupportSocks5Auth;

    public async Task StartAsync(Socks5Server server, Mode mode)
    {
        if (mode is not ShareMode shareMode)
            throw new InvalidOperationException();

        _server = server;
        _mode = shareMode;

        var outboundNetworkInterface = NetworkInterfaceUtils.GetBest();

        var arguments = new List<object?>
        {
            "--interface", $@"\Device\NPF_{outboundNetworkInterface.Id}",
            "--destination", $"{await _server.AutoResolveHostnameAsync()}:{_server.Port}",
            _mode.Argument, SpecialArgument.Flag
        };

        if (_server.Auth())
            arguments.AddRange(new[]
            {
                "--username", server.Username,
                "--password", server.Password
            });

        await StartGuardAsync(Arguments.Format(arguments));
    }

    public override async Task StopAsync()
    {
        Global.MainForm.Invoke(() => { _form.Close(); });
        await StopGuardAsync();
    }

    ~PcapController()
    {
        _form.Dispose();
    }

    protected override void OnReadNewLine(string line)
    {
        if (TryReadTraffic(line, out var traffic))
        {
            lock (_trafficLock)
                _traffic = traffic;

            return;
        }

        Global.MainForm.BeginInvoke(() =>
        {
            if (!_form.IsDisposed)
                _form.richTextBox1.AppendText(line + "\n");
        });
    }

    /// <summary>
    ///     Read a line like <c>netrix-traffic &lt;download&gt; &lt;upload&gt;</c>
    /// </summary>
    internal static bool TryReadTraffic(string line, out (ulong Download, ulong Upload) traffic)
    {
        traffic = default;

        if (!line.StartsWith(TrafficPrefix, StringComparison.Ordinal))
            return false;

        // ReadLine already drops the line break; trimming keeps a direct caller with one from failing the parse
        var parts = line[TrafficPrefix.Length..]
            .TrimEnd('\r', '\n')
            .Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || !ulong.TryParse(parts[0], out var download) || !ulong.TryParse(parts[1], out var upload))
            return false;

        traffic = (download, upload);
        return true;
    }

    protected override void OnStarted()
    {
        Global.MainForm.BeginInvoke(() => _form.Show());
    }

    protected override void OnStartFailed()
    {
        if (new FileInfo(LogPath).Length == 0)
        {
            Task.Run(() =>
                {
                    Thread.Sleep(1000);
                    Utils.Utils.Open("https://github.com/zhxie/pcap2socks#dependencies");
                })
                .Forget();

            throw new MessageException("Pleases install pcap2socks's dependency");
        }

        Utils.Utils.Open(LogPath);
    }
}