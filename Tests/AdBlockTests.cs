using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Netrix.Services;
using Netrix.Utils;

namespace Tests
{
    [TestClass]
    public class AdBlockTests
    {
        [TestMethod]
        public void Parse_HostsPlainAndAdGuardLines()
        {
            const string text = """
                                 # comment
                                 ! adblock comment

                                 0.0.0.0 ads.example.com
                                 127.0.0.1 tracker.example.net
                                 ::1 ipv6.example.org
                                 plain.example.io
                                 ||adguard.example.com^
                                 ||wild.example.com^$third-party
                                 example.com##.ad-banner
                                 address=/dnsmasq.example.com/0.0.0.0
                                 *.star.example.com
                                 https://not-a-domain.example/list.txt
                                 localhost
                                 """;

            var domains = new HashSet<string>();
            var allowed = new HashSet<string>();
            using var reader = new StringReader(text);
            AdBlockService.ParseInto(reader, domains, allowed);

            Assert.IsTrue(domains.Contains("ads.example.com"));
            Assert.IsTrue(domains.Contains("tracker.example.net"));
            Assert.IsTrue(domains.Contains("ipv6.example.org"));
            Assert.IsTrue(domains.Contains("plain.example.io"));
            Assert.IsTrue(domains.Contains("adguard.example.com"));
            Assert.IsTrue(domains.Contains("wild.example.com"));
            Assert.IsTrue(domains.Contains("dnsmasq.example.com"));
            Assert.IsTrue(domains.Contains("star.example.com"));

            Assert.IsFalse(domains.Contains("localhost"));
            Assert.IsFalse(domains.Contains("not-a-domain.example"));
            Assert.IsFalse(domains.Contains("example.com"));
            Assert.AreEqual(8, domains.Count);
            Assert.AreEqual(0, allowed.Count);
        }

        [TestMethod]
        public void Parse_AllowListWinsOverBlock()
        {
            const string text = """
                                0.0.0.0 good.example.com
                                @@||good.example.com^
                                0.0.0.0 bad.example.com
                                """;

            var domains = new HashSet<string>();
            var allowed = new HashSet<string>();
            using var reader = new StringReader(text);
            AdBlockService.ParseInto(reader, domains, allowed);

            domains.ExceptWith(allowed);

            Assert.IsTrue(domains.Contains("bad.example.com"));
            Assert.IsFalse(domains.Contains("good.example.com"));
        }

        [TestMethod]
        public void NormalizeDomain_RejectsInvalidValues()
        {
            Assert.AreEqual("example.com", AdBlockService.NormalizeDomain("Example.COM."));
            Assert.AreEqual("example.com", AdBlockService.ExtractDomain("*.example.com"));

            Assert.IsNull(AdBlockService.NormalizeDomain("1.2.3.4"));
            Assert.IsNull(AdBlockService.NormalizeDomain("::1"));
            Assert.IsNull(AdBlockService.NormalizeDomain("localhost"));
            Assert.IsNull(AdBlockService.NormalizeDomain("bad name.example.com"));
            Assert.IsNull(AdBlockService.NormalizeDomain("bad..example.com"));
            Assert.IsNull(AdBlockService.NormalizeDomain("-bad.example.com"));
        }

        [TestMethod]
        public void RemoveHostsSection_KeepsUserLines()
        {
            const string text = "127.0.0.1 localhost\r\n\r\n" +
                                "# >>> Netrix Ad Blocker >>>\r\n" +
                                "# 3 domains\r\n" +
                                "0.0.0.0 ads.example.com\r\n" +
                                "# <<< Netrix Ad Blocker <<<\r\n" +
                                "\r\n" +
                                "10.0.0.2 nas.local\r\n";

            var cleaned = AdBlockService.RemoveHostsSection(text);

            StringAssert.Contains(cleaned, "127.0.0.1 localhost");
            StringAssert.Contains(cleaned, "10.0.0.2 nas.local");
            Assert.IsFalse(cleaned.Contains("Netrix Ad Blocker"));
            Assert.IsFalse(cleaned.Contains("ads.example.com"));
        }

        [TestMethod]
        public void RemoveHostsSection_WithoutMarkerReturnsSameText()
        {
            const string text = "127.0.0.1 localhost\r\n";
            Assert.AreEqual(text, AdBlockService.RemoveHostsSection(text));
        }

        [TestMethod]
        public void BuildHostsContent_IsRemovableAndStable()
        {
            var domains = new[] { "b.example.com", "a.example.com" };
            var content = AdBlockService.BuildHostsContent("127.0.0.1 localhost\r\n\r\n", domains);

            StringAssert.Contains(content, "0.0.0.0 a.example.com");
            StringAssert.Contains(content, "0.0.0.0 b.example.com");
            Assert.IsTrue(content.IndexOf("a.example.com", StringComparison.Ordinal) <
                          content.IndexOf("b.example.com", StringComparison.Ordinal));

            var cleaned = AdBlockService.RemoveHostsSection(content);
            Assert.IsFalse(cleaned.Contains("a.example.com"));
            StringAssert.Contains(cleaned, "127.0.0.1 localhost");

            // a second build with the same input produces the same block, so startup does not rewrite the file
            Assert.AreEqual(content, AdBlockService.BuildHostsContent(cleaned, domains));
        }

        [TestMethod]
        public void IsUnder_MatchesOnlyOnADirectoryBoundary()
        {
            const string root = @"C:\Apps\Netrix";

            Assert.IsTrue(Firewall.IsUnder(@"C:\Apps\Netrix\Netrix.exe", root));
            Assert.IsTrue(Firewall.IsUnder(@"C:\Apps\Netrix\bin\tun2socks.bin", root));

            Assert.IsFalse(Firewall.IsUnder(@"C:\Apps\Netrix-old\Netrix.exe", root));
            Assert.IsFalse(Firewall.IsUnder(@"C:\Apps\Netrix2\Netrix.exe", root));
            Assert.IsFalse(Firewall.IsUnder(null, root));
        }
        [TestMethod]
        public void NormalizeDomain_KeepsUnderscoreNames()
        {
            // _dmarc, _bimi, _acme-challenge: they never resolve to an address, but lists carry them and
            // dropping them silently loses rules
            Assert.AreEqual("_dmarc.example.com", AdBlockService.NormalizeDomain("_dmarc.example.com"));
            Assert.AreEqual("_bimi.example.com", AdBlockService.NormalizeDomain("_BIMI.example.com"));
            Assert.IsNull(AdBlockService.NormalizeDomain("_"));
        }

        [TestMethod]
        public void RemoveAllowed_TakesDescendantsButKeepsTheParent()
        {
            var domains = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "example.com", "ads.example.com", "deep.ads.example.com", "other.com", "notexample.com"
            };
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ads.example.com" };

            AdBlockService.RemoveAllowed(domains, allowed);

            Assert.IsFalse(domains.Contains("ads.example.com"));
            Assert.IsFalse(domains.Contains("deep.ads.example.com"));

            // an exception for a subdomain must not unblock the whole site
            Assert.IsTrue(domains.Contains("example.com"));
            Assert.IsTrue(domains.Contains("other.com"));
            Assert.IsTrue(domains.Contains("notexample.com"));
        }

        [TestMethod]
        public void IsAllowed_MatchesOnlyOnLabelBoundaries()
        {
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "example.com" };

            Assert.IsTrue(AdBlockService.IsAllowed("example.com", allowed));
            Assert.IsTrue(AdBlockService.IsAllowed("pagead2.example.com", allowed));
            Assert.IsFalse(AdBlockService.IsAllowed("notexample.com", allowed));
            Assert.IsFalse(AdBlockService.IsAllowed("example.com.evil.net", allowed));
        }

        [TestMethod]
        public void MigrateHageziUrl_PointsOldPathsAtThePlainWildcardList()
        {
            Assert.AreEqual(
                "https://raw.githubusercontent.com/hagezi/dns-blocklists/main/wildcard/pro-onlydomains.txt",
                Configuration.MigrateHageziUrl(
                    "https://raw.githubusercontent.com/hagezi/dns-blocklists/main/domains/pro.txt"));

            // any unrelated list is left alone
            Assert.AreEqual("https://example.com/list.txt",
                Configuration.MigrateHageziUrl("https://example.com/list.txt"));
        }

        [TestMethod]
        public void FallbackResolvers_AreUsableDnsAddresses()
        {
            var resolvers = new List<string>();
            foreach (var resolver in NetworkInterfaceUtils.FallbackResolvers("1.1.1.1", "223.5.5.5"))
                resolvers.Add(resolver);

            // a fallback must never point back at the local listener, and must not repeat
            CollectionAssert.DoesNotContain(resolvers, "127.0.0.1");
            CollectionAssert.AllItemsAreUnique(resolvers);

            foreach (var resolver in resolvers)
                Assert.IsTrue(System.Net.IPAddress.TryParse(resolver, out _), resolver + " is not an address");
        }
    }
}