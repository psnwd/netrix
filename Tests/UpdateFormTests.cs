using Microsoft.VisualStudio.TestTools.UnitTesting;
using Netrix.Forms;

namespace Tests
{
    /// <summary>
    ///     The update dialog renders the release section itself; the inline markers have to go, the words have
    ///     to stay.
    /// </summary>
    [TestClass]
    public class UpdateFormTests
    {
        [TestMethod]
        public void Inline_RemovesEmphasisAndCodeMarkers()
        {
            Assert.AreEqual("Gaming window (Options > Gaming...)",
                UpdateForm.Inline("**Gaming window** (Options > Gaming...)"));
            Assert.AreEqual("aiodns name", UpdateForm.Inline("`aiodns` name"));
            Assert.AreEqual("plain", UpdateForm.Inline("__plain__"));
        }

        [TestMethod]
        public void Inline_KeepsTheTargetOfALink()
        {
            Assert.AreEqual("see CHANGELOG.md (https://example.com/x)",
                UpdateForm.Inline("see [CHANGELOG.md](https://example.com/x)"));
        }

        [TestMethod]
        public void Inline_StripsALeadingMarker()
        {
            Assert.AreEqual("text", UpdateForm.Inline("# text"));
            Assert.AreEqual("text", UpdateForm.Inline("> text"));
        }
    }
}
