using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace TNGame.IAP.Tests
{
    /// <summary>Own-server features. (Các tính năng dành cho server riêng.)</summary>
    public sealed class ServerIntegrationTests
    {
        private IAPConfig _config;
        private IIAPStorage _storage;
        private MockStoreProvider _store;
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
                .AddNonConsumable("remove_ads", "no_ads", new Reward("no_ads", 1))
                .AddSubscription("vip_monthly", "vip");
            _storage = new MemoryStorage();
        }

        [TearDown]
        public void TearDown()
        {
            _manager?.Dispose();
            _manager = null;
            UnityEngine.Object.DestroyImmediate(_config);
        }

        private void Init(Action<IAPManager> beforeInit = null)
        {
            _store = new MockStoreProvider { Clock = () => _now };
            _manager = new IAPManager(_config, _store, _storage, new ImmediateScheduler(), () => _now);
            beforeInit?.Invoke(_manager);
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

        // ------------------------------------------------------------------ 1. server-authoritative

        [Test]
        public void ServerGrant_MirrorsServerBalances_WithoutAddingLocally()
        {
            var handler = new RecordingHandler();
            Init(m =>
            {
                m.Validation.AddValidator(new LambdaValidator((req, done) => done(ValidationResult.GrantedOnServer(
                    new[] { new Reward("gem", 100) }, new Dictionary<string, long> { { "gem", 1300 } }))));
                m.Inventory.RewardHandler = handler;
            });

            var result = Buy("gems_100");

            Assert.AreEqual(PurchaseStatus.Success, result.Status);
            Assert.IsTrue(result.GrantedByServer);
            Assert.AreEqual(100, result.GrantedRewards[0].amount);
            Assert.AreEqual(1300, _manager.Inventory.Get("gem"), "balance comes from the server, not 0 + 100");
            Assert.AreEqual(0, handler.Count, "reward handler is not called for server grants");
        }

        [Test]
        public void ServerAuthoritative_WithoutServerGrant_GrantsNothing()
        {
            _config.WithServerAuthoritative();
            Init();

            var result = Buy("gems_100");

            Assert.AreEqual(PurchaseStatus.ValidationFailed, result.Status);
            Assert.AreEqual(0, _manager.Inventory.Get("gem"));
        }

        [Test]
        public void AsyncValidator_FinishesWhenServerAnswers()
        {
            Action<ValidationResult> pending = null;
            Init(m => m.Validation.AddValidator(new LambdaValidator((req, done) => pending = done)));

            PurchaseResult result = null;
            _manager.Purchase.Buy("gems_100", r => result = r);
            Assert.IsNull(result);
            Assert.IsTrue(_manager.Purchase.IsPurchasing);

            pending(ValidationResult.Valid());
            Assert.AreEqual(PurchaseStatus.Success, result.Status);
            Assert.IsFalse(_manager.Purchase.IsPurchasing);
            Assert.AreEqual(100, _manager.Inventory.Get("gem"));
        }

        // ------------------------------------------------------------------ 2. richer validation request

        [Test]
        public void ValidationRequest_ContainsDataForServer()
        {
            ValidationRequest captured = null;
            Init(m => m.Validation.AddValidator(new LambdaValidator((req, done) =>
            {
                captured = req;
                done(ValidationResult.Valid());
            })));

            Buy("gems_100");

            Assert.IsNotNull(captured);
            Assert.IsFalse(string.IsNullOrEmpty(captured.TransactionId));
            Assert.IsFalse(string.IsNullOrEmpty(captured.AppUserId));
            Assert.AreEqual("gems_100", captured.Product.id);
            Assert.AreEqual(PurchaseSource.Purchase, captured.Source);
            Assert.AreEqual(_now, captured.PurchaseDateUtc);
            Assert.AreEqual(0.99m, captured.Price);
            Assert.AreEqual("USD", captured.CurrencyCode);
            Assert.AreEqual("$0.99", captured.PriceString);
            Assert.AreEqual("Mock", captured.StoreName);
            Assert.AreEqual("editor", captured.Platform);
        }

        // ------------------------------------------------------------------ 3. async / cloud storage

        [Test]
        public void AsyncStorage_LoadsRemoteData_AndPushesChanges()
        {
            // Device A buys, its storage is uploaded. (Máy A mua, dữ liệu được đẩy lên.)
            var remote = new FakeRemote();
            _storage = new AsyncStorageAdapter(remote, new MemoryStorage());
            Init();
            Buy("gems_100");
            Assert.That(remote.Values[StorageKeys.Inventory], Does.Contain("100"));
            _manager.Dispose();

            // Device B starts with an empty local cache and gets the cloud data. (Máy B có cache trống, nhận dữ liệu từ cloud.)
            var deviceB = new AsyncStorageAdapter(remote, new MemoryStorage());
            _storage = deviceB;
            Init();
            Assert.IsTrue(deviceB.IsRemoteLoaded);
            Assert.AreEqual(100, _manager.Inventory.Get("gem"));
        }

        [Test]
        public void AsyncStorage_RetriesFailedPush()
        {
            var remote = new FakeRemote { FailNextSaves = 1 };
            var adapter = new AsyncStorageAdapter(remote, new MemoryStorage());
            var failures = 0;
            adapter.PushFailed += _ => failures++;

            adapter.SetString(StorageKeys.Inventory, "v1");
            adapter.Save();
            Assert.AreEqual(1, failures);
            Assert.IsTrue(adapter.HasUnsyncedChanges);
            Assert.IsFalse(remote.Values.ContainsKey(StorageKeys.Inventory));

            adapter.Flush();
            Assert.IsFalse(adapter.HasUnsyncedChanges);
            Assert.AreEqual("v1", remote.Values[StorageKeys.Inventory]);
        }

        [Test]
        public void AsyncStorage_UnsyncedLocalChangeWins_LedgerIsUnion()
        {
            var local = new MemoryStorage();
            var remote = new FakeRemote { FailNextSaves = 1 };
            var adapter = new AsyncStorageAdapter(remote, local);
            adapter.SetString(StorageKeys.Inventory, "local-offline-purchase");
            adapter.Save(); // fails: change stays dirty (lỗi: thay đổi vẫn chờ đẩy)

            remote.Values[StorageKeys.Inventory] = "remote-old";
            remote.Values[StorageKeys.Ledger] = "{\"createdTicks\":5,\"keys\":[\"tx:remote\"]}";
            local.SetString(StorageKeys.Ledger, "{\"createdTicks\":9,\"keys\":[\"tx:local\"]}");

            // App restarts: new adapter on the same local cache. (Khởi động lại app.)
            var restarted = new AsyncStorageAdapter(remote, local);
            restarted.Preload(null);

            Assert.AreEqual("local-offline-purchase", restarted.GetString(StorageKeys.Inventory));
            var ledger = restarted.GetString(StorageKeys.Ledger);
            Assert.That(ledger, Does.Contain("tx:local").And.Contain("tx:remote"));
            Assert.That(ledger, Does.Contain("\"createdTicks\":5"));
            Assert.AreEqual("local-offline-purchase", remote.Values[StorageKeys.Inventory], "merged value is pushed back");
        }

        // ------------------------------------------------------------------ 4. entitlements from server

        [Test]
        public void EntitlementProvider_GrantsVip_MergedWithStore()
        {
            var provider = new FakeEntitlementProvider();
            provider.Items.Add(new EntitlementStatus("vip", true, null, _now.AddDays(1), store: "SERVER"));
            Init(m => m.AddEntitlementProvider(provider));

            Assert.IsTrue(_manager.Entitlements.IsActive("vip"));
            Assert.AreEqual("SERVER", _manager.Entitlements.Get("vip").Store);

            // The store subscription lasts longer, so it becomes the reported status. (Gói store dài hơn nên được ưu tiên.)
            Buy("vip_monthly");
            Assert.AreEqual("MOCK", _manager.Entitlements.Get("vip").Store);

            // Server removes its VIP; the store one keeps VIP active. (Server gỡ VIP, VIP từ store vẫn còn.)
            provider.Items.Clear();
            _manager.RefreshExternalEntitlements(null);
            Assert.IsTrue(_manager.Entitlements.IsActive("vip"));
        }

        [Test]
        public void EntitlementProvider_ExpiresAndKeepsCacheOnError()
        {
            var provider = new FakeEntitlementProvider();
            provider.Items.Add(new EntitlementStatus("vip", true, null, _now.AddDays(1), store: "SERVER"));
            Init(m => m.AddEntitlementProvider(provider));
            Assert.IsTrue(_manager.Entitlements.IsActive("vip"));

            provider.Fail = true;
            _manager.RefreshExternalEntitlements(null);
            Assert.IsTrue(_manager.Entitlements.IsActive("vip"), "cached server entitlement survives a network error");

            _now = _now.AddDays(2);
            Assert.IsFalse(_manager.Entitlements.IsActive("vip"), "expires offline");
        }

        [Test]
        public void SetExternal_FromLoginResponse()
        {
            Init();
            _manager.Entitlements.SetExternal("login", new[] { new EntitlementStatus("no_ads", true, null, null) });
            Assert.IsTrue(_manager.Entitlements.IsActive("no_ads"));
            _manager.Entitlements.ClearExternal("login");
            Assert.IsFalse(_manager.Entitlements.IsActive("no_ads"));
        }

        // ------------------------------------------------------------------ 5. pending deliveries / retry

        [Test]
        public void PendingDelivery_IsListed_AndRetrySucceedsWhenServerIsBack()
        {
            var serverUp = false;
            Init(m => m.Validation.AddValidator(new LambdaValidator((req, done) =>
                done(serverUp ? ValidationResult.Valid() : ValidationResult.Invalid("server down")))));

            Assert.AreEqual(PurchaseStatus.ValidationFailed, Buy("gems_100").Status);
            Assert.AreEqual(1, _manager.Purchase.GetPendingDeliveries().Count);
            Assert.AreEqual("gems_100", _manager.Purchase.GetPendingDeliveries()[0].Product.id);

            serverUp = true;
            IReadOnlyList<PurchaseResult> results = null;
            _manager.Purchase.RetryPendingDeliveries(r => results = r);

            Assert.AreEqual(1, results.Count);
            Assert.AreEqual(PurchaseSource.Recovered, results[0].Source);
            Assert.IsTrue(results[0].IsSuccess);
            Assert.AreEqual(100, _manager.Inventory.Get("gem"));
            Assert.AreEqual(0, _manager.Purchase.GetPendingDeliveries().Count);
        }

        // ------------------------------------------------------------------ pre-init registration

        [Test]
        public void GameIAP_ValidatorRegisteredBeforeInit_IsApplied()
        {
            var validator = new LambdaValidator((req, done) => done(ValidationResult.Invalid("blocked")));
            GameIAP.AddValidator(validator);
            try
            {
                _store = new MockStoreProvider { Clock = () => _now };
                _manager = new IAPManager(_config, _store, _storage, new ImmediateScheduler(), () => _now);
                GameIAP.Initialize(_manager);

                PurchaseResult result = null;
                GameIAP.Buy("gems_100", r => result = r);
                Assert.AreEqual(PurchaseStatus.ValidationFailed, result.Status);
            }
            finally
            {
                GameIAP.RemoveValidator(validator);
            }
        }

        // ------------------------------------------------------------------ fakes

        private sealed class LambdaValidator : IPurchaseValidator
        {
            private readonly Action<ValidationRequest, Action<ValidationResult>> _fn;
            public LambdaValidator(Action<ValidationRequest, Action<ValidationResult>> fn) => _fn = fn;
            public string Name => "Lambda";
            public void Validate(ValidationRequest request, Action<ValidationResult> done) => _fn(request, done);
        }

        private sealed class RecordingHandler : IRewardHandler
        {
            public int Count;
            public void Grant(RewardGrant grant) => Count++;
        }

        private sealed class FakeEntitlementProvider : IEntitlementProvider
        {
            public readonly List<EntitlementStatus> Items = new List<EntitlementStatus>();
            public bool Fail;
            public string Name => "FakeServer";

            public void Fetch(string appUserId, Action<IReadOnlyList<EntitlementStatus>, IAPError> done)
            {
                if (Fail) done(null, new IAPError(IAPErrorCode.NetworkError, "offline"));
                else done(new List<EntitlementStatus>(Items), null);
            }
        }

        private sealed class FakeRemote : IAsyncIAPStorage
        {
            public readonly Dictionary<string, string> Values = new Dictionary<string, string>();
            public int FailNextSaves;

            public void Load(IReadOnlyList<string> keys, Action<IReadOnlyDictionary<string, string>, Exception> done)
            {
                var result = new Dictionary<string, string>();
                foreach (var k in keys)
                {
                    if (Values.TryGetValue(k, out var v)) result[k] = v;
                }

                done(result, null);
            }

            public void Save(IReadOnlyDictionary<string, string> changes, Action<Exception> done)
            {
                if (FailNextSaves > 0)
                {
                    FailNextSaves--;
                    done(new Exception("network"));
                    return;
                }

                foreach (var kv in changes)
                {
                    if (kv.Value == null) Values.Remove(kv.Key);
                    else Values[kv.Key] = kv.Value;
                }

                done(null);
            }
        }
    }
}
