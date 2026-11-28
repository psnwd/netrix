using Microsoft.VisualStudio.TestTools.UnitTesting;
using Netrix.Models;

namespace Tests
{
    [TestClass]
    public class ArgumentsTests
    {
        [TestMethod]
        public void Format_QuotesValueThatCouldBecomeAnotherToken()
        {
            var formatted = Arguments.Format(new object?[]
            {
                "--username", "x --destination 10.0.0.9:1080",
                "--password", "plain",
                "--udp", SpecialArgument.Flag
            });

            Assert.AreEqual("--username \"x --destination 10.0.0.9:1080\" --password plain --udp", formatted);
        }

        [TestMethod]
        public void Format_LeavesOrdinaryValuesUnquoted()
        {
            Assert.AreEqual("--host example.com --port 1080",
                Arguments.Format(new object?[] { "--host", "example.com", "--port", 1080 }));
        }

        [TestMethod]
        public void Quote_EscapesQuotesAndTrailingBackslashes()
        {
            Assert.AreEqual("\"a\\\"b\"", Arguments.Quote("a\"b"));

            // a backslash right before the closing quote must be doubled, or the quote escapes itself
            Assert.AreEqual("\"C:\\dir with space\\\\\"", Arguments.Quote("C:\\dir with space\\"));

            // a plain token keeps its backslashes untouched
            Assert.AreEqual("C:\\dir\\", Arguments.Quote("C:\\dir\\"));
        }

        [TestMethod]
        public void Format_SkipsEmptyValues()
        {
            Assert.AreEqual("--host example.com",
                Arguments.Format(new object?[] { "--user", null, "--host", "example.com", "--pass", " " }));
        }
    }
}
