using NUnit.Framework;
using TNGame.IAP.Editor;

namespace TNGame.IAP.Tests
{
    /// <summary>Store status shown in the config inspector. (Trạng thái store hiển thị trong inspector.)</summary>
    public class StoreModeStatusTests
    {
        [TestCase(StoreMode.Auto, false)]
        [TestCase(StoreMode.Auto, true)]
        [TestCase(StoreMode.Mock, true)]
        public void Editor_AutoAndMock_UseMock(StoreMode mode, bool revenueCatReady)
        {
            var line = StoreModeStatus.ForEditor(mode, revenueCatReady);
            Assert.AreEqual(StoreStatusLevel.Ok, line.Level);
            StringAssert.StartsWith("Editor: Mock", line.Text);
        }

        [Test]
        public void Editor_RevenueCat_WarnsOrFails()
        {
            Assert.AreEqual(StoreStatusLevel.Warning, StoreModeStatus.ForEditor(StoreMode.RevenueCat, true).Level);
            Assert.AreEqual(StoreStatusLevel.Error, StoreModeStatus.ForEditor(StoreMode.RevenueCat, false).Level);
        }

        [Test]
        public void Build_Auto_WithSdkAndKey_UsesRevenueCat()
        {
            var line = StoreModeStatus.ForBuild(StoreMode.Auto, true, "Android", false, "Google", true);
            Assert.AreEqual(StoreStatusLevel.Ok, line.Level);
            StringAssert.StartsWith("Android release build: RevenueCat", line.Text);
        }

        [Test]
        public void Build_RevenueCat_MissingKey_Fails()
        {
            var line = StoreModeStatus.ForBuild(StoreMode.RevenueCat, true, "iOS", true, "Apple", false);
            Assert.AreEqual(StoreStatusLevel.Error, line.Level);
            StringAssert.Contains("Apple API key", line.Text);
        }

        [Test]
        public void Build_NoKeyCheck_ForOtherTargets()
        {
            Assert.AreEqual(StoreStatusLevel.Ok, StoreModeStatus.ForBuild(StoreMode.Auto, true, "WebGL", false, null, false).Level);
        }

        [Test]
        public void Build_Mock_WarnsInDevelopment_FailsInRelease()
        {
            Assert.AreEqual(StoreStatusLevel.Warning, StoreModeStatus.ForBuild(StoreMode.Mock, true, "Android", true, "Google", true).Level);
            Assert.AreEqual(StoreStatusLevel.Error, StoreModeStatus.ForBuild(StoreMode.Mock, true, "Android", false, "Google", true).Level);
        }

        [Test]
        public void Build_Auto_WithoutSdk_FallsBackToMockOnlyInDevelopment()
        {
            var dev = StoreModeStatus.ForBuild(StoreMode.Auto, false, "Android", true, "Google", true);
            Assert.AreEqual(StoreStatusLevel.Warning, dev.Level);
            StringAssert.Contains(": Mock", dev.Text);

            Assert.AreEqual(StoreStatusLevel.Error, StoreModeStatus.ForBuild(StoreMode.Auto, false, "Android", false, "Google", true).Level);
        }

        [Test]
        public void Build_RevenueCat_WithoutSdk_Fails()
        {
            Assert.AreEqual(StoreStatusLevel.Error, StoreModeStatus.ForBuild(StoreMode.RevenueCat, false, "iOS", true, "Apple", true).Level);
        }
    }
}
