using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Netrix;
using Netrix.JsonConverter;
using Netrix.Models;
using Netrix.Models.Modes;
using Netrix.Models.Modes.ProcessMode;
using Netrix.Models.Modes.ShareMode;
using Netrix.Models.Modes.TunMode;
using Netrix.Models.Modes.WebMode;
using Netrix.Utils;

namespace Tests
{
    [TestClass]
    public class ModeSettingTests
    {
        static T RoundTrip<T>(T mode) where T : Mode
        {
            mode.FullName = Path.Combine(Path.GetTempPath(), $"netrix-test-{System.Guid.NewGuid()}.json");
            try
            {
                mode.WriteFile();
                return (T)ModeHelper.LoadMode(mode.FullName);
            }
            finally
            {
                File.Delete(mode.FullName);
            }
        }

        [TestMethod]
        public void ProcessMode_RoundTrip()
        {
            var m = new Redirector { FilterTCP = true, FilterLoopback = true, Bypass = { "a.exe" }, Handle = { "b.exe", "c.exe" }, Remark = { ["en"] = "p" } };
            var b = RoundTrip(m);
            Assert.AreEqual(true, b.FilterTCP);
            Assert.IsTrue(b.FilterLoopback);
            CollectionAssert.AreEqual(m.Bypass, b.Bypass);
            CollectionAssert.AreEqual(m.Handle, b.Handle);
            Assert.AreEqual("p", b.Remark["en"]);
        }

        [TestMethod]
        public void TunMode_RoundTrip()
        {
            var b = RoundTrip(new TunMode { Bypass = { "1.1.1.0/24" }, Handle = { "0.0.0.0/0" } });
            CollectionAssert.AreEqual(new[] { "1.1.1.0/24" }, b.Bypass);
            CollectionAssert.AreEqual(new[] { "0.0.0.0/0" }, b.Handle);
        }

        [TestMethod]
        public void ShareMode_RoundTrip() => Assert.AreEqual("--preset x", RoundTrip(new ShareMode { Argument = "--preset x" }).Argument);

        [TestMethod]
        public void WebMode_RoundTrip() => Assert.AreEqual("<local>;10.*", RoundTrip(new WebMode { Bypass = "<local>;10.*" }).Bypass);

        [TestMethod]
        public void SampleWebModeFile_Loads()
        {
            var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(dir.FullName, "Storage", "mode", "System Proxy.json")))
                dir = dir.Parent!;

            var m = (WebMode)ModeHelper.LoadMode(Path.Combine(dir.FullName, "Storage", "mode", "System Proxy.json"));
            Assert.AreEqual("<local>", m.Bypass);
            Assert.IsTrue(m.Remark.ContainsKey("en"));
        }

        [TestMethod]
        public void Setting_EmptyJson_UsesDefaults()
        {
            var o = Netrix.Global.NewCustomJsonSerializerOptions();
            o.Converters.Add(new ServerConverterWithTypeDiscriminator());
            o.Converters.Add(new JsonStringEnumConverter());
            var s = JsonSerializer.Deserialize<Setting>("{}", o);
            Assert.IsNotNull(s);
            Assert.IsNotNull(s.V2RayConfig);
            Assert.IsNotNull(s.Redirector);
            Assert.IsNotNull(s.TUNTAP);
        }

        [TestMethod]
        public void Setting_SeparateTrafficCounts_DefaultsOffAndRoundTrips()
        {
            var o = Netrix.Global.NewCustomJsonSerializerOptions();
            o.Converters.Add(new ServerConverterWithTypeDiscriminator());
            o.Converters.Add(new JsonStringEnumConverter());

            // an existing settings.json written before the option existed must keep the old, combined display
            var old = JsonSerializer.Deserialize<Setting>("{}", o);
            Assert.IsNotNull(old);
            Assert.IsFalse(old.SeparateTrafficCounts);
            Assert.IsFalse(old.CombineHotspotTraffic);

            var on = JsonSerializer.Deserialize<Setting>("{\"SeparateTrafficCounts\":true,\"CombineHotspotTraffic\":true}", o);
            Assert.IsNotNull(on);
            Assert.IsTrue(on.SeparateTrafficCounts);
            Assert.IsTrue(on.CombineHotspotTraffic);

            using var stream = new System.IO.MemoryStream();
            JsonSerializer.Serialize(stream, new Setting { SeparateTrafficCounts = true, CombineHotspotTraffic = true }, o);

            var roundTripped = JsonSerializer.Deserialize<Setting>(stream.ToArray(), o);
            Assert.IsNotNull(roundTripped);
            Assert.IsTrue(roundTripped.SeparateTrafficCounts);
            Assert.IsTrue(roundTripped.CombineHotspotTraffic);
        }
    }
}
