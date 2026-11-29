using System;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Netrix.Services;

namespace Tests
{
    /// <summary>
    ///     The snapshot is written by the DNS service and read by the window. A truncated or hand-edited file
    ///     must not throw, and a null array must not turn into a NullReferenceException when the rows are built.
    /// </summary>
    [TestClass]
    public class DnsStatsTests
    {
        [TestMethod]
        public void Parse_ReadsAValidSnapshot()
        {
            const string json = """
                                {
                                  "started": "2026-11-29T10:00:00Z",
                                  "total": 100,
                                  "blocked": 25,
                                  "domains": [{ "name": "ads.example.com", "count": 7 }],
                                  "recent": [{ "name": "ads.example.com", "blocked": true, "time": "2026-11-29T10:01:00Z" }]
                                }
                                """;

            var stats = DnsStats.Parse(json);

            Assert.IsNotNull(stats);
            Assert.AreEqual(100UL, stats.Total);
            Assert.AreEqual(25UL, stats.Blocked);
            Assert.AreEqual(25.0, stats.BlockedPercent, 0.01);
            Assert.AreEqual(1, stats.Domains.Count);
            Assert.AreEqual(7UL, stats.Domains[0].Count);
            Assert.IsTrue(stats.Recent[0].Blocked);
        }

        [TestMethod]
        public void Parse_TurnsNullArraysIntoEmptyOnes()
        {
            const string json = """{ "started": "x", "total": 0, "blocked": 0, "domains": null, "recent": null }""";

            var stats = DnsStats.Parse(json);

            Assert.IsNotNull(stats);
            Assert.IsNotNull(stats.Domains);
            Assert.IsNotNull(stats.Recent);
            Assert.AreEqual(0, stats.Domains.Count);
            Assert.AreEqual(0, stats.Recent.Count);
        }

        [TestMethod]
        public void Parse_ToleratesMissingFields()
        {
            var stats = DnsStats.Parse("{}");

            Assert.IsNotNull(stats);
            Assert.AreEqual(0UL, stats.Total);
            Assert.AreEqual(0.0, stats.BlockedPercent);
            Assert.AreEqual(0, stats.Domains.Count);
        }

        [TestMethod]
        public void Parse_ReturnsNullOnBrokenJson()
        {
            Assert.IsNull(DnsStats.Parse("not json"));
            Assert.IsNull(DnsStats.Parse("[1,2,3]"));
            Assert.IsNull(DnsStats.Parse("null"));
        }

        [TestMethod]
        public void BlockedPercent_IsZeroWithoutTrafficAndCorrectOtherwise()
        {
            var empty = new DnsStats("x", 0, 0, new(), new());
            Assert.AreEqual(0.0, empty.BlockedPercent);

            var third = new DnsStats("x", 3, 1, new(), new());
            Assert.AreEqual(100.0 / 3, third.BlockedPercent, 0.01);
        }

        [TestMethod]
        public void Parse_KeepsTheNewestLast()
        {
            // the service appends, the window reverses; the parser must not reorder anything
            const string json = """
                                {"started":"x","total":2,"blocked":0,
                                 "domains":[],
                                 "recent":[{"name":"a","blocked":false,"time":"1"},{"name":"b","blocked":false,"time":"2"}]}
                                """;

            var stats = DnsStats.Parse(json);

            Assert.IsNotNull(stats);
            Assert.AreEqual("a", stats.Recent[0].Name);
            Assert.AreEqual("b", stats.Recent[1].Name);
        }
    }
}
