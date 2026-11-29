using Microsoft.VisualStudio.TestTools.UnitTesting;
using Netrix.Utils;

namespace Tests
{
    [TestClass]
    public class BandwidthTests
    {
        [TestMethod]
        public void Compute_FormatsUnits()
        {
            Assert.AreEqual("0 B", Bandwidth.Compute(0));
            Assert.AreEqual("512 B", Bandwidth.Compute(512));
            Assert.AreEqual("1.5 KiB", Bandwidth.Compute(1536));
            Assert.AreEqual("1 MiB", Bandwidth.Compute(1024 * 1024));
            Assert.AreEqual("1 GiB", Bandwidth.Compute(1024UL * 1024 * 1024));
        }

        [TestMethod]
        public void Compute_HandlesTheLargestCounter()
        {
            // a combined download + upload total must never overflow the unit table or throw
            Assert.AreEqual("16 EiB", Bandwidth.Compute(ulong.MaxValue));
        }
    }
}
