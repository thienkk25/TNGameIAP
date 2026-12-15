using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace TNGame.IAP.Tests
{
    /// <summary>VIP from products ticked "Is Vip". (VIP từ các sản phẩm được tick "Is Vip".)</summary>
    public sealed class VipProductTests
    {
        private IAPConfig _config;
        private MemoryStorage _storage;
        private IAPManager _manager;
        private DateTime _now;

        [SetUp]
        public void SetUp()
        {
            IAPLog.Level = IAPLogLevel.None;
            _now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            _config = IAPConfig.Create()
                .WithStoreMode(StoreMode.Mock)
                .WithLogLevel(IAPLogLevel.None)
                .WithMock(MockOutcome.Success, 0f)
                .AddConsumable("gems_100", new Reward("gem", 100))
                .AddNonConsumable("remove_ads", "no_ads")
                .AddVipSubscription("vip_monthly")
                .AddVipLifetime("vip_lifetime");
            _storage = new MemoryStorage();
            CreateManager();
        }

        [TearDown]
        public void TearDown()
        {
            _manager.Dispose();
            UnityEngine.Object.DestroyImmediate(_config);
        }

        private void CreateManager()
        {
            var store = new MockStoreProvider { Clock = () => _now };
            _manager = new IAPManager(_config, store, _storage, new ImmediateScheduler(), () => _now);
            var ok = false;
            _manager.Initialize((success, _) => ok = success);
            Assert.IsTrue(ok);
        }

        private PurchaseStatus Buy(string id)
        {
            PurchaseResult result = null;
            _manager.Purchase.Buy(id, r => result = r);
            return result.Status;
        }

        [Test]
        public void NotVip_UntilAVipProductIsBought()
        {
            Assert.IsFalse(_manager.Entitlements.IsVip);
            Buy("gems_100");
            Buy("remove_ads");
            Assert.IsFalse(_manager.Entitlements.IsVip, "products not ticked Is Vip do not give VIP");
            Assert.IsTrue(_manager.Entitlements.IsActive("no_ads"));
        }

        [Test]
        public void VipSubscription_TurnsVipOn_ThenExpires()
        {
            var changes = new List<bool>();
            _manager.Entitlements.EntitlementChanged += (id, active) =>
            {
                if (id == GameIAP.VipEntitlementId) changes.Add(active);
            };

            Assert.AreEqual(PurchaseStatus.Success, Buy("vip_monthly"));
            Assert.IsTrue(_manager.Entitlements.IsVip);
            Assert.IsNotNull(_manager.Entitlements.Get(GameIAP.VipEntitlementId).ExpirationDateUtc);

            _now = _now.AddDays(31);
            _manager.Entitlements.CheckExpirations();
            Assert.IsFalse(_manager.Entitlements.IsVip);
            CollectionAssert.AreEqual(new[] { true, false }, changes);
        }

        [Test]
        public void VipSubscription_SecondPurchase_IsAlreadyOwned()
        {
            Buy("vip_monthly");
            Assert.AreEqual(PurchaseStatus.AlreadyOwned, Buy("vip_monthly"));
        }

        [Test]
        public void VipLifetime_IsForever_AndWorksOffline()
        {
            Assert.AreEqual(PurchaseStatus.Success, Buy("vip_lifetime"));
            _now = _now.AddYears(10);
            Assert.IsTrue(_manager.Entitlements.IsVip);
            _manager.Dispose();

            var offline = new IAPManager(_config, new IAPManagerTests.OfflineStore(), _storage, new ImmediateScheduler(), () => _now);
            Assert.IsTrue(offline.Entitlements.IsVip, "cached VIP is used when the store cannot be reached");
            offline.Dispose();
            CreateManager();
        }

        [Test]
        public void RevenueCatEntitlementNamedVip_DoesNotMakeVip()
        {
            var customer = new CustomerSnapshot("u", new[] { new EntitlementStatus("vip", true, "other", null) }, null, null, null, false, _now);
            Assert.IsNull(VipResolver.Resolve(_config, customer, _now));
        }

        [Test]
        public void Resolver_UsesExpirations_WithGoogleBasePlanIds()
        {
            var expirations = new Dictionary<string, DateTime?> { { "vip_monthly:monthly", _now.AddDays(5) } };
            var customer = new CustomerSnapshot("u", null, new[] { "vip_monthly:monthly" }, null, null, false, _now, expirations);

            var vip = VipResolver.Resolve(_config, customer, _now);
            Assert.IsTrue(vip.IsActiveAt(_now));
            Assert.AreEqual(_now.AddDays(5), vip.ExpirationDateUtc);
            Assert.IsFalse(vip.IsActiveAt(_now.AddDays(6)));
        }

        [Test]
        public void Resolver_WithoutExpiration_TrustsActiveForOneDay()
        {
            var customer = new CustomerSnapshot("u", null, new[] { "vip_monthly" }, null, null, false, _now);
            var vip = VipResolver.Resolve(_config, customer, _now);
            Assert.IsTrue(vip.IsActiveAt(_now.AddHours(23)));
            Assert.IsFalse(vip.IsActiveAt(_now.AddHours(25)));
        }

        [Test]
        public void Validate_ConsumableCannotBeVip()
        {
            var config = IAPConfig.Create()
                .AddProduct(new ProductDefinition("gems", ProductType.Consumable, null, new Reward("gem", 1)) { isVip = true })
                .AddVipSubscription("vip_monthly");
            var problems = config.Validate();
            UnityEngine.Object.DestroyImmediate(config);

            Assert.IsTrue(problems.Exists(p => p.Contains("cannot be VIP")));
            Assert.IsFalse(problems.Exists(p => p.Contains("vip_monthly")), "a VIP subscription needs no entitlement id");
        }

        [Test]
        public void Validate_ConsumableWithEntitlement_SaysToClearIt()
        {
            var config = IAPConfig.Create().AddProduct(new ProductDefinition("Coins1", ProductType.Consumable, "coins", Reward.Item("Coins", 100)));
            var problems = config.Validate();
            UnityEngine.Object.DestroyImmediate(config);

            Assert.IsTrue(problems.Exists(p => p.Contains("\"Coins1\" does not use Entitlement Id")));
            Assert.IsFalse(problems.Exists(p => p.Contains("gives nothing")), "the reward is enough");
        }
    }
}
