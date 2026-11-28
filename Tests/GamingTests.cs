using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Netrix.Models;
using Netrix.Services;

namespace Tests
{
    [TestClass]
    public class GamingTests
    {
        [TestMethod]
        public void Summarize_ComputesAverageJitterAndLoss()
        {
            var sample = GamingService.Summarize(new[] { 40, 50, 45, 55 }, 5);

            Assert.IsTrue(sample.Ok);
            Assert.AreEqual(40, sample.Min);
            Assert.AreEqual(48, sample.Average);
            // |50-40| + |45-50| + |55-45| = 25 over 3 differences
            Assert.AreEqual(8, sample.Jitter);
            Assert.AreEqual(20, sample.LossPercent);
            Assert.AreEqual(5, sample.Attempts);
        }

        [TestMethod]
        public void Summarize_TotalLossIsNotOk()
        {
            var sample = GamingService.Summarize(Array.Empty<int>(), 10);

            Assert.IsFalse(sample.Ok);
            Assert.AreEqual(100, sample.LossPercent);
        }

        [TestMethod]
        public void Summarize_SingleSampleHasNoJitter()
        {
            var sample = GamingService.Summarize(new[] { 33 }, 1);

            Assert.IsTrue(sample.Ok);
            Assert.AreEqual(0, sample.Jitter);
            Assert.AreEqual(0, sample.LossPercent);
        }

        [TestMethod]
        public void Sparkline_UsesOneCharacterPerSample()
        {
            Assert.AreEqual(string.Empty, GamingService.Sparkline(Array.Empty<int>()));

            var line = GamingService.Sparkline(new[] { 10, 20, 30 });
            Assert.AreEqual(3, line.Length);
            Assert.AreEqual('▁', line[0]);
            Assert.AreEqual('█', line[2]);
        }

        [TestMethod]
        public void Sparkline_FlatHistoryDoesNotDivideByZero()
        {
            var line = GamingService.Sparkline(new[] { 50, 50, 50 });
            Assert.AreEqual(3, line.Length);
        }

        [TestMethod]
        public void MatchProfile_UsesTheFirstRuleWhoseProcessRuns()
        {
            var rules = new List<GamingRule>
            {
                new() { Process = "cs2.exe", Profile = "CS2" },
                new() { Process = "r5apex.exe", Profile = "Apex" }
            };
            var profiles = new List<Profile>
            {
                new() { ProfileName = "CS2", ServerRemark = "a", ModeRemark = "m" },
                new() { ProfileName = "Apex", ServerRemark = "b", ModeRemark = "m" }
            };

            var match = GamingService.MatchProfile(rules, new[] { "explorer.exe", "r5apex.exe" }, profiles);

            Assert.IsNotNull(match);
            Assert.AreEqual("Apex", match.ProfileName);
        }

        [TestMethod]
        public void MatchProfile_IgnoresRulesWithADeletedProfile()
        {
            var rules = new List<GamingRule> { new() { Process = "cs2.exe", Profile = "gone" } };
            var profiles = new List<Profile> { new() { ProfileName = "CS2" } };

            Assert.IsNull(GamingService.MatchProfile(rules, new[] { "cs2.exe" }, profiles));
        }

        [TestMethod]
        public void PickBest_PrefersTheLowestScore()
        {
            var fast = new Netrix.Servers.Socks5Server { Remark = "fast" };
            var slow = new Netrix.Servers.Socks5Server { Remark = "slow" };

            var best = GamingService.PickBest(new Server[] { slow, fast },
                server => server.Remark == "fast" ? 40 : 220);

            Assert.AreSame(fast, best);
        }
    }
}
