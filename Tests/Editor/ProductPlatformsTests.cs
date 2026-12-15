using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TNGame.IAP.Tests
{
    /// <summary>Products sold on one platform only. (Sản phẩm chỉ bán trên một nền tảng.)</summary>
    public sealed class ProductPlatformsTests
    {
        private IAPConfig _config;
        private IAPManager _manager;

        [SetUp]
        public void SetUp()
        {
            IAPLog.Level = IAPLogLevel.None;
            _config = IAPConfig.Create()
                .WithStoreMode(StoreMode.Mock)
                .WithLogLevel(IAPLogLevel.None)
                .WithMock(MockOutcome.Success, 0f, false)
                .AddConsumable("gems_100", new Reward("gem", 100))
                .AddConsumable("ios_pack", new Reward("gem", 500))
                .AddConsumable("android_pack", new Reward("gem", 700))
                .SetPlatforms("ios_pack", ProductPlatforms.AppleOnly)
                .SetPlatforms("android_pack", ProductPlatforms.GoogleOnly);
        }

        [TearDown]
        public void TearDown()
        {
            ProductDefinition.StoreOverride = null;
            _manager?.Dispose();
            UnityEngine.Object.DestroyImmediate(_config);
        }

        private void Start(StoreFamily store)
        {
            ProductDefinition.StoreOverride = store;
            var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            _manager = new IAPManager(_config, new MockStoreProvider { Clock = () => now }, new MemoryStorage(), new ImmediateScheduler(), () => now);
            var ok = false;
            _manager.Initialize((success, _) => ok = success);
            Assert.IsTrue(ok);
        }

        private PurchaseResult Buy(string id)
        {
            PurchaseResult result = null;
            _manager.Purchase.Buy(id, r => result = r);
            return result;
        }

        // store: 0 = Other, 1 = Apple, 2 = Google (StoreFamily is internal). (StoreFamily là internal.)
        [TestCase(ProductPlatforms.All, 1, true)]
        [TestCase(ProductPlatforms.All, 2, true)]
        [TestCase(ProductPlatforms.AppleOnly, 1, true)]
        [TestCase(ProductPlatforms.AppleOnly, 2, false)]
        [TestCase(ProductPlatforms.GoogleOnly, 1, false)]
        [TestCase(ProductPlatforms.GoogleOnly, 2, true)]
        [TestCase(ProductPlatforms.AppleOnly, 0, true)]
        public void IsAvailableOn_FollowsPlatforms(ProductPlatforms platforms, int store, bool expected)
        {
            var product = new ProductDefinition("p", ProductType.Consumable) { platforms = platforms };
            Assert.AreEqual(expected, product.IsAvailableOn((StoreFamily)store));
        }

        [Test]
        public void OnAndroid_AppleOnlyProduct_IsHiddenAndCannotBeBought()
        {
            Start(StoreFamily.Google);

            Assert.IsNull(_manager.GetProductInfo("ios_pack"), "not loaded, so the shop can hide it");
            Assert.IsNotNull(_manager.GetProductInfo("android_pack"));
            Assert.IsNotNull(_manager.GetProductInfo("gems_100"));

            var result = Buy("ios_pack");
            Assert.AreEqual(PurchaseStatus.ProductNotFound, result.Status);
            Assert.AreEqual(IAPErrorCode.ProductUnavailable, result.Error.Code);
            Assert.AreEqual(0, _manager.Inventory.Get("gem"));

            Assert.AreEqual(PurchaseStatus.Success, Buy("android_pack").Status);
            Assert.AreEqual(700, _manager.Inventory.Get("gem"));
        }

        [Test]
        public void OnIos_GoogleOnlyProduct_IsHiddenAndCannotBeBought()
        {
            Start(StoreFamily.Apple);

            Assert.IsNull(_manager.GetProductInfo("android_pack"));
            Assert.IsNotNull(_manager.GetProductInfo("ios_pack"));
            Assert.AreEqual(PurchaseStatus.ProductNotFound, Buy("android_pack").Status);
            Assert.AreEqual(PurchaseStatus.Success, Buy("ios_pack").Status);
        }

        [Test]
        public void MockOfferings_SkipProductsOfTheOtherPlatform()
        {
            Start(StoreFamily.Google);

            IReadOnlyList<OfferingInfo> offerings = null;
            _manager.GetOfferings((o, e) => offerings = o);
            CollectionAssert.AreEquivalent(new[] { "gems_100", "android_pack" }, offerings[0].Packages.Select(p => p.Id).ToArray());

            PurchaseResult result = null;
            _manager.Purchase.BuyPackage("default", "ios_pack", r => result = r);
            Assert.AreEqual(PurchaseStatus.ProductNotFound, result.Status);
        }

        [Test]
        public void StoreProductId_FollowsCurrentPlatform()
        {
            var product = new ProductDefinition("coins", ProductType.Consumable) { appleProductId = "ios.coins", googleProductId = "gp_coins" };
            ProductDefinition.StoreOverride = StoreFamily.Apple;
            Assert.AreEqual("ios.coins", product.StoreProductId);
            ProductDefinition.StoreOverride = StoreFamily.Google;
            Assert.AreEqual("gp_coins", product.StoreProductId);
            ProductDefinition.StoreOverride = StoreFamily.Other;
            Assert.AreEqual("coins", product.StoreProductId);
        }

        [Test]
        public void SetPlatforms_UnknownProduct_Throws()
        {
            Assert.Throws<ArgumentException>(() => _config.SetPlatforms("missing", ProductPlatforms.AppleOnly));
        }
    }
}
