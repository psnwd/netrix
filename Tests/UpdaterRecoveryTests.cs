using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Netrix.Services;

namespace Tests
{
    [TestClass]
    public class UpdaterRecoveryTests
    {
        private static string NewInstallDirectory()
        {
            var dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(Path.Combine(dir, "data"));
            return dir;
        }

        [TestMethod]
        public void Recover_RestoresOldFilesWhenTheMarkerIsThere()
        {
            var dir = NewInstallDirectory();
            try
            {
                File.WriteAllText(Path.Combine(dir, "Netrix.exe"), "new and broken");
                File.WriteAllText(Path.Combine(dir, "Netrix.exe.old"), "old and working");
                File.WriteAllText(Path.Combine(dir, "data", "update-pending"), "2.1.1");

                var restored = Updater.RecoverInterruptedUpdate(dir);

                Assert.IsTrue(restored);
                Assert.AreEqual("old and working", File.ReadAllText(Path.Combine(dir, "Netrix.exe")));
                Assert.IsFalse(File.Exists(Path.Combine(dir, "Netrix.exe.old")));
                Assert.IsFalse(File.Exists(Path.Combine(dir, "data", "update-pending")));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [TestMethod]
        public void Recover_DoesNothingWithoutTheMarker()
        {
            var dir = NewInstallDirectory();
            try
            {
                File.WriteAllText(Path.Combine(dir, "Netrix.exe"), "current");
                File.WriteAllText(Path.Combine(dir, "Netrix.exe.old"), "older");

                Assert.IsFalse(Updater.RecoverInterruptedUpdate(dir));
                Assert.AreEqual("current", File.ReadAllText(Path.Combine(dir, "Netrix.exe")));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [TestMethod]
        public void ClearUpdatePending_RemovesTheMarker()
        {
            var dir = NewInstallDirectory();
            try
            {
                var marker = Path.Combine(dir, "data", "update-pending");
                File.WriteAllText(marker, "2.1.1");

                Updater.ClearUpdatePending(dir);

                Assert.IsFalse(File.Exists(marker));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
