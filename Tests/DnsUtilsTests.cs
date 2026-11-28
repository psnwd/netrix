using System;
using System.Net;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Netrix.Utils;

namespace Tests
{
    [TestClass]
    public class DnsUtilsTests
    {
        [TestCleanup]
        public void Cleanup()
        {
            DnsUtils.ClearCache();
        }

        [TestMethod]
        public async Task Lookup_ReusesAnUnexpiredAnswer()
        {
            DnsUtils.SeedCache("cached.example", IPAddress.Parse("203.0.113.7"), DateTime.UtcNow.AddMinutes(5));

            var result = await DnsUtils.LookupAsync("cached.example");

            Assert.AreEqual("203.0.113.7", result?.ToString());
        }

        [TestMethod]
        public async Task Lookup_IgnoresAnExpiredAnswerAndResolvesAgain()
        {
            // the same name, seeded as if the dynamic DNS moved the server: the old address must not be used
            DnsUtils.SeedCache("localhost", IPAddress.Parse("203.0.113.9"), DateTime.UtcNow.AddMinutes(-1));

            // generous timeout: the point is the expiry, not how fast the machine resolves localhost
            var result = await DnsUtils.LookupAsync("localhost", timeout: 15_000);

            Assert.IsNotNull(result);
            Assert.AreNotEqual("203.0.113.9", result.ToString());
            Assert.IsTrue(IPAddress.IsLoopback(result));
        }
    }
}
