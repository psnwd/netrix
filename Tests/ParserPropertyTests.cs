using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Netrix.Services;
using Netrix.Utils;

namespace Tests
{
    /// <summary>
    ///     The parsers take text from the internet: block lists, share links, subscription bodies. A crash there
    ///     is a user-visible bug (and an input an attacker can choose), so every one of them has to survive
    ///     garbage without throwing and without producing a value it would reject itself.
    /// </summary>
    [TestClass]
    public class ParserPropertyTests
    {
        private static readonly string Nasty =
            "0.0.0.0 ok.example\n" +
            "||built.example^\n" +
            "@@||allowed.example^\n" +
            "address=/dnsmasq.example/0.0.0.0\n" +
            "*.star.example\n" +
            "# comment\n! adblock\n; semi\n" +
            "\r\n\t \n" +
            "https://example.com/list.txt\n" +
            "not a domain at all\n" +
            "..\n.\n---\n_underscore.example\n" +
            "very." + new string('a', 300) + ".example\n" +
            "\u0000\u0001\u0002\n" +
            "ünïcødé.example\n" +
            "0.0.0.0\n" +
            "1.2.3.4\n" +
            ":::1\n" +
            "a/b/c\n" +
            "a^b$c|d\n";

        private static IEnumerable<string> Fuzz(int count, int seed)
        {
            var random = new Random(seed);
            const string alphabet = "abcXYZ019.-_/^$|#@!:;* \t\r\n\u0000\u00e9";

            for (var i = 0; i < count; i++)
            {
                var length = random.Next(0, 80);
                var builder = new StringBuilder(length);
                for (var c = 0; c < length; c++)
                    builder.Append(alphabet[random.Next(alphabet.Length)]);

                // occasionally a long line, the shape a hostile list uses to waste memory
                yield return i % 200 == 0 ? new string('a', 10_000) + ".example" : builder.ToString();
            }
        }

        [TestMethod]
        public void ParseInto_SurvivesGarbageAndOnlyKeepsDomains()
        {
            foreach (var input in Fuzz(2000, 1234))
            {
                var domains = new HashSet<string>();
                var allowed = new HashSet<string>();

                using var reader = new StringReader(Nasty + input);
                AdBlockService.ParseInto(reader, domains, allowed);

                foreach (var domain in domains)
                    Assert.AreEqual(domain, AdBlockService.NormalizeDomain(domain), "ParseInto kept a value it would reject: " + domain);

                foreach (var domain in allowed)
                    Assert.AreEqual(domain, AdBlockService.NormalizeDomain(domain), "ParseInto allowed an invalid value: " + domain);
            }
        }

        [TestMethod]
        public void NormalizeDomain_IsIdempotent()
        {
            foreach (var input in Fuzz(2000, 99))
            {
                var once = AdBlockService.NormalizeDomain(input);
                if (once == null)
                    continue;

                Assert.AreEqual(once, AdBlockService.NormalizeDomain(once));
                Assert.IsFalse(once.Contains(' '));
                Assert.IsFalse(once.StartsWith('.'));
                Assert.IsFalse(once.EndsWith('.'));
            }
        }

        [TestMethod]
        public void ExtractDomain_NeverThrows()
        {
            foreach (var input in Fuzz(2000, 7))
            {
                try
                {
                    var domain = AdBlockService.ExtractDomain(input);
                    if (domain != null)
                        Assert.AreEqual(domain, AdBlockService.NormalizeDomain(domain));
                }
                catch (Exception e)
                {
                    Assert.Fail($"ExtractDomain threw on {input.Length} chars: {e.GetType().Name}");
                }
            }
        }

        [TestMethod]
        public void ShareLink_SurvivesGarbage()
        {
            foreach (var input in Fuzz(1000, 42))
            {
                try
                {
                    ShareLink.ParseText(input);
                }
                catch (Exception e)
                {
                    Assert.Fail($"ParseText threw on {input.Length} chars: {e.GetType().Name}: {e.Message}");
                }
            }
        }
    }
}
