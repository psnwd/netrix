using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Netrix.Forms;

namespace Tests
{
    /// <summary>
    ///     The update dialog renders a release section itself. The inline splitter is the only part worth
    ///     pinning without a UI thread: a marker that is not recognised must come out as written, never vanish.
    /// </summary>
    [TestClass]
    public class MarkdownRendererTests
    {
        [TestMethod]
        public void ParseInline_SeparatesBoldCodeItalicAndLinks()
        {
            var spans = MarkdownRenderer.ParseInline("a **b** `c` *d* [e](https://x) f");

            Assert.AreEqual("a ", spans[0].Text);

            Assert.AreEqual("b", spans.Single(span => span.Bold).Text);
            Assert.AreEqual("c", spans.Single(span => span.Code).Text);
            Assert.AreEqual("d", spans.Single(span => span.Italic).Text);
            Assert.AreEqual("e (https://x)", spans.Single(span => span.Link).Text);
            Assert.AreEqual(" f", spans.Last().Text);

            // the pieces add up: nothing was dropped
            Assert.AreEqual("a b c d e (https://x) f", string.Concat(spans.Select(span => span.Text)));
        }

        [TestMethod]
        public void ParseInline_LeavesAnUnclosedMarkerAlone()
        {
            var spans = MarkdownRenderer.ParseInline("**not closed");

            Assert.AreEqual(1, spans.Count);
            Assert.IsFalse(spans[0].Bold);
            Assert.AreEqual("**not closed", spans[0].Text);
        }

        [TestMethod]
        public void ParseInline_UnderscoreBoldIsSupported()
        {
            var spans = MarkdownRenderer.ParseInline("__bold__");

            Assert.IsTrue(spans[0].Bold);
            Assert.AreEqual("bold", spans[0].Text);
        }

        [TestMethod]
        public void ParseInline_PlainTextStaysOneSpan()
        {
            var spans = MarkdownRenderer.ParseInline("no markers here");

            Assert.AreEqual(1, spans.Count);
            Assert.AreEqual("no markers here", spans[0].Text);
        }

        [TestMethod]
        public void ParseInline_EmptyLineIsSafe()
        {
            Assert.AreEqual(1, MarkdownRenderer.ParseInline(string.Empty).Count);
        }
    }
}
