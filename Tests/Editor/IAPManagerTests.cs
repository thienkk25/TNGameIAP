using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace TNGame.IAP.Tests
{
    public sealed class IAPManagerTests
    {
        private IAPConfig _config;
        private MemoryStorage _storage;
        private MockStoreProvider _store;
        private IAPManager _manager;
        private DateTime _now;

        [SetUp]
        public void SetUp()
        {
            IAPLog.Level = IAPLogLevel.None;
            _now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            // The ledger starts "now"; purchases happen at or after it. (Sổ giao dịch bắt đầu tại thời điểm này.)
            _config = IAPConfig.Create()
                .WithStoreMode(StoreMode.Mock)
                .WithLogLevel(IAPLogLevel.None)
                .WithMock(MockOutcome.Success, 0f)
                .AddConsumable("gems_100", new Reward("gem", 100))
                .AddNonConsumable("remove_ads", "no_ads", new Reward("no_ads", 1))
                .AddSubscription("vip_monthly", "vip");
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
            _store = new MockStoreProvider { Clock = () => _now };
            _manager = new IAPManager(_config, _store, _storage, new ImmediateScheduler(), () => _now);
            var ok = false;
            _manager.Initialize((success, _) => ok = success);
            Assert.IsTrue(ok, "manager should initialize synchronously with ImmediateScheduler");
        }

        private PurchaseResult Buy(string id)
        {
            PurchaseResult result = null;
            _manager.Purchase.Buy(id, r => result = r);
            Assert.IsNotNull(result, "callback should run synchronously");
            return result;
        }

        [Test]
        public void Consumable_GrantsRewards_EveryPurchase()
        {
            var first = Buy("gems_100");
            var second = Buy("gems_100");

            Assert.AreEqual(PurchaseStatus.Success, first.Status);
            Assert.AreEqual(PurchaseStatus.Success, second.Status);
            Assert.AreEqual(1, first.GrantedRewards.Count);
            Assert.AreNotEqual(first.TransactionId, second.TransactionId);
            Assert.AreEqual(200, _manager.Inventory.Get("gem"));
        }

        [Test]
        public void Cancelled_GrantsNothing()
        {
            _store.NextOutcome = MockOutcome.Cancelled;
            var result = Buy("gems_100");

            Assert.AreEqual(PurchaseStatus.Cancelled, result.Status);
            Assert.IsTrue(result.IsCancelled);
            Assert.AreEqual(0, _manager.Inventory.Get("gem"));
            Assert.IsFalse(_manager.Purchase.IsPurchasing);
        }

        [Test]
        public void FailedAndPending_GrantNothing()
        {
            _store.NextOutcome = MockOutcome.Failed;
            Assert.AreEqual(PurchaseStatus.Failed, Buy("gems_100").Status);
            _store.NextOutcome = MockOutcome.Pending;
            Assert.AreEqual(PurchaseStatus.Pending, Buy("gems_100").Status);
            Assert.AreEqual(0, _manager.Inventory.Get("gem"));
        }

        [Test]
        public void NonConsumable_OwnedOnce_AndUnlocksEntitlement()
        {
            var first = Buy("remove_ads");
            var second = Buy("remove_ads");

            Assert.AreEqual(PurchaseStatus.Success, first.Status);
            Assert.AreEqual(PurchaseStatus.AlreadyOwned, second.Status);
            Assert.IsTrue(_manager.Inventory.OwnsProduct("remove_ads"));
            Assert.AreEqual(1, _manager.Inventory.Get("no_ads"));
            Assert.IsTrue(_manager.Entitlements.IsActive("no_ads"));
        }

        [Test]
        public void Subscription_ActivatesVip_AndExpires()
        {
            var changes = new List<KeyValuePair<string, bool>>();
            _manager.Entitlements.EntitlementChanged += (id, active) => changes.Add(new KeyValuePair<string, bool>(id, active));

            Assert.IsFalse(_manager.Entitlements.IsActive("vip"));
            Assert.AreEqual(PurchaseStatus.Success, Buy("vip_monthly").Status);
            Assert.IsTrue(_manager.Entitlements.IsActive("vip"));
            Assert.IsNotNull(_manager.Entitlements.Get("vip").ExpirationDateUtc);

            // Offline expiry: clock moves past expiration. (Hết hạn khi offline.)
            _now = _now.AddDays(31);
            Assert.IsFalse(_manager.Entitlements.IsActive("vip"));
            _manager.Entitlements.CheckExpirations();

            CollectionAssert.Contains(changes, new KeyValuePair<string, bool>("vip", true));
            CollectionAssert.Contains(changes, new KeyValuePair<string, bool>("vip", false));
        }

        [Test]
        public void ActiveSubscription_ReportsAlreadyOwned()
        {
            Buy("vip_monthly");
            Assert.AreEqual(PurchaseStatus.AlreadyOwned, Buy("vip_monthly").Status);
        }

        [Test]
        public void UnknownProduct_ReturnsProductNotFound()
        {
            Assert.AreEqual(PurchaseStatus.ProductNotFound, Buy("does_not_exist").Status);
        }

        [Test]
        public void CustomValidator_Rejects_NothingGranted()
        {
            _manager.Validation.AddValidator(new RejectingValidator());
            var result = Buy("gems_100");

            Assert.AreEqual(PurchaseStatus.ValidationFailed, result.Status);
            Assert.AreEqual(IAPErrorCode.ValidationFailed, result.Error.Code);
            Assert.AreEqual(0, _manager.Inventory.Get("gem"));
        }

        [Test]
        public void RejectedTransaction_IsRecovered_WhenValidatorAcceptsLater()
        {
            var validator = new RejectingValidator();
            _manager.Validation.AddValidator(validator);
            Buy("gems_100");
            Assert.AreEqual(0, _manager.Inventory.Get("gem"));

            validator.Reject = false;
            _manager.RefreshCustomerInfo(null);
            Assert.AreEqual(100, _manager.Inventory.Get("gem"));

            // Never twice. (Không bao giờ trao hai lần.)
            _manager.RefreshCustomerInfo(null);
            Assert.AreEqual(100, _manager.Inventory.Get("gem"));
        }

        [Test]
        public void ExternalPurchase_IsRecoveredOnce()
        {
            var recovered = new List<PurchaseResult>();
            _manager.Purchase.PurchaseCompleted += r => recovered.Add(r);

            _now = _now.AddMinutes(1);
            _store.SimulateExternalPurchase("gems_100");
            Assert.AreEqual(100, _manager.Inventory.Get("gem"));
            Assert.AreEqual(1, recovered.Count);
            Assert.AreEqual(PurchaseSource.Recovered, recovered[0].Source);

            _manager.RefreshCustomerInfo(null);
            Assert.AreEqual(100, _manager.Inventory.Get("gem"));
        }

        [Test]
        public void Restore_RegrantsNonConsumable_AfterLocalWipe()
        {
            Buy("remove_ads");
            _manager.Inventory.ResetLocalData();
            Assert.IsFalse(_manager.Inventory.OwnsProduct("remove_ads"));

            RestoreResult result = null;
            _manager.Purchase.Restore(r => result = r);

            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual(1, result.Restored.Count);
            Assert.AreEqual(PurchaseSource.Restore, result.Restored[0].Source);
            Assert.IsTrue(_manager.Inventory.OwnsProduct("remove_ads"));
            Assert.AreEqual(1, _manager.Inventory.Get("no_ads"));
        }

        [Test]
        public void State_PersistsAcrossSessions()
        {
            Buy("gems_100");
            Buy("vip_monthly");
            _manager.Dispose();

            CreateManager();
            Assert.AreEqual(100, _manager.Inventory.Get("gem"));
            Assert.IsTrue(_manager.Entitlements.IsActive("vip"));
        }

        [Test]
        public void EntitlementCache_WorksOffline()
        {
            Buy("vip_monthly");
            _manager.Dispose();

            // New session where the store cannot be reached: cached entitlement is still used.
            var offline = new IAPManager(_config, new OfflineStore(), _storage, new ImmediateScheduler(), () => _now);
            Assert.IsTrue(offline.Entitlements.IsActive("vip"));
            Assert.IsTrue(offline.Entitlements.IsFromCache);
            offline.Dispose();
        }

        [Test]
        public void RewardHandler_ReceivesGrants_InsteadOfBuiltInBalance()
        {
            var handler = new RecordingHandler();
            _manager.Inventory.RewardHandler = handler;
            Buy("gems_100");

            Assert.AreEqual(1, handler.Grants.Count);
            Assert.AreEqual("gem", handler.Grants[0].ItemId);
            Assert.AreEqual(100, handler.Grants[0].Amount);
            Assert.AreEqual(0, _manager.Inventory.Get("gem"));
        }

        [Test]
        public void Inventory_TrySpend()
        {
            Buy("gems_100");
            Assert.IsTrue(_manager.Inventory.TrySpend("gem", 30));
            Assert.IsFalse(_manager.Inventory.TrySpend("gem", 1000));
            Assert.AreEqual(70, _manager.Inventory.Get("gem"));
        }

        [Test]
        public void Offerings_ContainConfiguredProducts()
        {
            IReadOnlyList<OfferingInfo> offerings = null;
            _manager.GetOfferings((o, e) => offerings = o);
            Assert.AreEqual(1, offerings.Count);
            Assert.AreEqual(3, offerings[0].Packages.Count);

            PurchaseResult result = null;
            _manager.Purchase.BuyPackage("default", "gems_100", r => result = r);
            Assert.AreEqual(PurchaseStatus.Success, result.Status);
            Assert.AreEqual(100, _manager.Inventory.Get("gem"));
        }

        [Test]
        public void Prices_AreLoaded()
        {
            Assert.IsNotNull(_manager.GetProductInfo("gems_100"));
            Assert.AreEqual("$0.99", _manager.GetProductInfo("gems_100").PriceString);
        }

        private sealed class RejectingValidator : IPurchaseValidator
        {
            public bool Reject = true;
            public string Name => "Rejecting";

            public void Validate(ValidationRequest request, Action<ValidationResult> done)
            {
                done(Reject ? ValidationResult.Invalid("test reject") : ValidationResult.Valid());
            }
        }

        private sealed class RecordingHandler : IRewardHandler
        {
            public readonly List<RewardGrant> Grants = new List<RewardGrant>();

            public void Grant(RewardGrant grant)
            {
                Grants.Add(grant);
            }
        }

        private sealed class OfflineStore : IStoreProvider
        {
            private static readonly IAPError Offline = new IAPError(IAPErrorCode.NetworkError, "offline");
            public string Name => "Offline";
            public string AppUserId => null;
#pragma warning disable 67
            public event Action<CustomerSnapshot> CustomerUpdated;
#pragma warning restore 67
            public void Initialize(StoreContext context, Action<IAPError> done) => done(null);
            public void FetchProducts(IReadOnlyList<ProductDefinition> products, Action<IReadOnlyList<ProductInfo>, IAPError> done) => done(null, Offline);
            public void GetCustomerInfo(Action<CustomerSnapshot, IAPError> done) => done(null, Offline);
            public void Purchase(ProductDefinition product, Action<StorePurchaseResult> done) => done(StorePurchaseResult.Failure(PurchaseStatus.Failed, product.id, Offline));
            public void PurchasePackage(string offeringId, string packageId, Action<StorePurchaseResult> done) => done(StorePurchaseResult.Failure(PurchaseStatus.Failed, packageId, Offline));
            public void Restore(Action<CustomerSnapshot, IAPError> done) => done(null, Offline);
            public void GetOfferings(Action<IReadOnlyList<OfferingInfo>, IAPError> done) => done(null, Offline);
            public void LogIn(string appUserId, Action<CustomerSnapshot, IAPError> done) => done(null, Offline);
            public void LogOut(Action<CustomerSnapshot, IAPError> done) => done(null, Offline);
        }
    }

    public sealed class IAPConfigTests
    {
        [Test]
        public void Validate_FindsDuplicatesAndBadKeys()
        {
            var config = IAPConfig.Create()
                .WithApiKeys("sk_secret", null)
                .AddConsumable("gems", new Reward("gem", 10))
                .AddConsumable("gems", new Reward("gem", 10))
                .AddSubscription("vip", null);
            var problems = config.Validate();
            UnityEngine.Object.DestroyImmediate(config);

            Assert.IsTrue(problems.Exists(p => p.Contains("Duplicate")));
            Assert.IsTrue(problems.Exists(p => p.Contains("appl_")));
            Assert.IsTrue(problems.Exists(p => p.Contains("no entitlement")));
        }

        [Test]
        public void GoogleBasePlanIds_MatchProduct()
        {
            var p = new ProductDefinition("vip_monthly", ProductType.Subscription, "vip");
            Assert.IsTrue(p.MatchesStoreId("vip_monthly"));
            Assert.IsTrue(p.MatchesStoreId("vip_monthly:monthly-base"));
            Assert.IsFalse(p.MatchesStoreId("vip_yearly"));

            p.googleProductId = "com.game.vip";
            Assert.IsTrue(p.MatchesStoreId("com.game.vip:p1m"));
        }

        [Test]
        public void FindProduct_ByGameIdOrStoreId()
        {
            var config = IAPConfig.Create().AddConsumable("gems_100", new Reward("gem", 100));
            config.products[0].appleProductId = "com.game.gems100";
            Assert.IsNotNull(config.FindProduct("gems_100"));
            Assert.IsNotNull(config.FindProduct("com.game.gems100"));
            Assert.IsNull(config.FindProduct("nope"));
            UnityEngine.Object.DestroyImmediate(config);
        }
    }
}
