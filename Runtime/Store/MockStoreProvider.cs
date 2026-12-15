using System;
using System.Collections.Generic;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>
    /// Fake store used in the Editor (and development builds when RevenueCat is missing).
    /// It simulates purchases, subscriptions with expiry, restore and offerings.
    /// (Store giả lập dùng trong Editor: mô phỏng mua, đăng ký có hạn, khôi phục và offerings.)
    /// </summary>
    public sealed class MockStoreProvider : IStoreProvider
    {
        [Serializable]
        private sealed class MockTransaction
        {
            public string transactionId;
            public string storeProductId;
            public long purchaseTicks;
        }

        [Serializable]
        private sealed class MockSubscription
        {
            public string storeProductId;
            public long purchaseTicks;
            public long expirationTicks;
        }

        [Serializable]
        private sealed class MockState
        {
            public string appUserId;
            public List<MockTransaction> transactions = new List<MockTransaction>();
            public List<string> nonConsumables = new List<string>();
            public List<MockSubscription> subscriptions = new List<MockSubscription>();
        }

        private StoreContext _context;
        private MockState _state = new MockState();

        public string Name => StoreProviderRegistry.Mock;
        public string AppUserId => _state.appUserId;
        public event Action<CustomerSnapshot> CustomerUpdated;

        /// <summary>Overrides the configured outcome for the next purchase only (tests / debug menus). (Ghi đè kết quả cho lần mua kế tiếp.)</summary>
        public MockOutcome? NextOutcome { get; set; }

        /// <summary>Fixed clock for tests; null = DateTime.UtcNow. (Đồng hồ cố định cho test.)</summary>
        public Func<DateTime> Clock { get; set; }

        private DateTime Now => Clock != null ? Clock() : DateTime.UtcNow;
        private MockSettings Settings => _context.Config.mock ?? new MockSettings();

        public void Initialize(StoreContext context, Action<IAPError> done)
        {
            _context = context;
            Load();
            if (!string.IsNullOrEmpty(context.AppUserId)) _state.appUserId = context.AppUserId;
            if (string.IsNullOrEmpty(_state.appUserId)) _state.appUserId = "$RCAnonymousID:mock_" + Guid.NewGuid().ToString("N");
            Persist();
            IAPLog.Info("Mock store ready. Purchases are FAKE and free. (Mock store: giao dịch giả lập, không mất tiền.)");
            Respond(() => done(null));
        }

        public void FetchProducts(IReadOnlyList<ProductDefinition> products, Action<IReadOnlyList<ProductInfo>, IAPError> done)
        {
            var list = new List<ProductInfo>();
            foreach (var p in products)
            {
                if (p == null || !p.IsAvailable) continue;
                list.Add(ToInfo(p));
            }

            Respond(() => done(list, null));
        }

        public void GetCustomerInfo(Action<CustomerSnapshot, IAPError> done)
        {
            Respond(() => done(BuildSnapshot(), null));
        }

        public void Purchase(ProductDefinition product, Action<StorePurchaseResult> done)
        {
            var storeId = product.StoreProductId;
            var outcome = NextOutcome ?? Settings.outcome;
            NextOutcome = null;

            Respond(() =>
            {
                switch (outcome)
                {
                    case MockOutcome.Cancelled:
                        done(StorePurchaseResult.Failure(PurchaseStatus.Cancelled, storeId, new IAPError(IAPErrorCode.Cancelled, "Mock: user cancelled.")));
                        return;
                    case MockOutcome.Failed:
                        done(StorePurchaseResult.Failure(PurchaseStatus.Failed, storeId, new IAPError(IAPErrorCode.PaymentFailed, "Mock: payment failed.")));
                        return;
                    case MockOutcome.NetworkError:
                        done(StorePurchaseResult.Failure(PurchaseStatus.Failed, storeId, new IAPError(IAPErrorCode.NetworkError, "Mock: network error.")));
                        return;
                    case MockOutcome.Pending:
                        done(StorePurchaseResult.Failure(PurchaseStatus.Pending, storeId, new IAPError(IAPErrorCode.PaymentPending, "Mock: payment pending.")));
                        return;
                }

                if (product.type == ProductType.NonConsumable && _state.nonConsumables.Contains(storeId))
                {
                    done(StorePurchaseResult.Failure(PurchaseStatus.AlreadyOwned, storeId, new IAPError(IAPErrorCode.AlreadyOwned, "Mock: product already owned.")));
                    return;
                }

                var tx = RecordPurchase(product, storeId);
                done(StorePurchaseResult.Success(storeId, tx.transactionId, BuildSnapshot())
                    .WithTransactionDetails(new DateTime(tx.purchaseTicks, DateTimeKind.Utc)));
            });
        }

        public void PurchasePackage(string offeringId, string packageId, Action<StorePurchaseResult> done)
        {
            var product = _context.Config.FindProduct(packageId);
            if (product == null || !product.IsAvailable)
            {
                Respond(() => done(StorePurchaseResult.Failure(PurchaseStatus.ProductNotFound, packageId,
                    new IAPError(IAPErrorCode.ProductNotFound, "Mock: package '" + packageId + "' not found in offering '" + offeringId + "'."))));
                return;
            }

            Purchase(product, done);
        }

        public void Restore(Action<CustomerSnapshot, IAPError> done)
        {
            Respond(() => done(BuildSnapshot(), null));
        }

        public void GetOfferings(Action<IReadOnlyList<OfferingInfo>, IAPError> done)
        {
            var packages = new List<PackageInfo>();
            foreach (var p in _context.Config.products)
            {
                if (p == null || string.IsNullOrEmpty(p.id) || !p.IsAvailable) continue;
                packages.Add(new PackageInfo(p.id, "default", p.type == ProductType.Subscription ? "MONTHLY" : "CUSTOM", ToInfo(p)));
            }

            var offerings = new List<OfferingInfo> { new OfferingInfo("default", "Mock offering with every configured product", true, packages) };
            Respond(() => done(offerings, null));
        }

        public void LogIn(string appUserId, Action<CustomerSnapshot, IAPError> done)
        {
            _state.appUserId = appUserId;
            Persist();
            Respond(() => done(BuildSnapshot(), null));
        }

        public void LogOut(Action<CustomerSnapshot, IAPError> done)
        {
            _state.appUserId = "$RCAnonymousID:mock_" + Guid.NewGuid().ToString("N");
            Persist();
            Respond(() => done(BuildSnapshot(), null));
        }

        // ------------------------------------------------------------------ test / debug helpers

        /// <summary>
        /// Simulates a purchase that was paid but never reached the game (e.g. crash, approved pending payment)
        /// and pushes a customer update. (Giả lập giao dịch đã trả tiền nhưng chưa trao, rồi đẩy cập nhật.)
        /// </summary>
        public string SimulateExternalPurchase(string productId)
        {
            var product = _context.Config.FindProduct(productId);
            if (product == null) throw new ArgumentException("Unknown product " + productId);
            var tx = RecordPurchase(product, product.StoreProductId);
            CustomerUpdated?.Invoke(BuildSnapshot());
            return tx.transactionId;
        }

        /// <summary>Expires every mock subscription now. (Cho mọi gói đăng ký giả lập hết hạn.)</summary>
        public void ExpireSubscriptions()
        {
            foreach (var s in _state.subscriptions) s.expirationTicks = Now.Ticks - 1;
            Persist();
            CustomerUpdated?.Invoke(BuildSnapshot());
        }

        /// <summary>Removes every mock purchase. (Xoá mọi giao dịch giả lập.)</summary>
        public void ClearPurchases()
        {
            _state.transactions.Clear();
            _state.nonConsumables.Clear();
            _state.subscriptions.Clear();
            Persist();
            CustomerUpdated?.Invoke(BuildSnapshot());
        }

        // ------------------------------------------------------------------ internals

        private MockTransaction RecordPurchase(ProductDefinition product, string storeId)
        {
            var now = Now;
            var tx = new MockTransaction
            {
                transactionId = "mock_" + Guid.NewGuid().ToString("N"),
                storeProductId = storeId,
                purchaseTicks = now.Ticks
            };

            switch (product.type)
            {
                case ProductType.Consumable:
                    _state.transactions.Add(tx);
                    break;
                case ProductType.NonConsumable:
                    _state.transactions.Add(tx);
                    if (!_state.nonConsumables.Contains(storeId)) _state.nonConsumables.Add(storeId);
                    break;
                case ProductType.Subscription:
                    var minutes = Math.Max(1, Settings.subscriptionDurationMinutes);
                    var existing = _state.subscriptions.Find(s => s.storeProductId == storeId);
                    var start = existing != null && existing.expirationTicks > now.Ticks ? new DateTime(existing.expirationTicks, DateTimeKind.Utc) : now;
                    if (existing == null)
                    {
                        existing = new MockSubscription { storeProductId = storeId };
                        _state.subscriptions.Add(existing);
                    }

                    existing.purchaseTicks = now.Ticks;
                    existing.expirationTicks = start.AddMinutes(minutes).Ticks;
                    break;
            }

            Persist();
            return tx;
        }

        private CustomerSnapshot BuildSnapshot()
        {
            var now = Now;
            var entitlements = new Dictionary<string, EntitlementStatus>();
            var activeSubs = new List<string>();
            var purchased = new List<string>(_state.nonConsumables);
            var transactions = new List<StoreTransactionRecord>();
            var expirations = new Dictionary<string, DateTime?>();

            foreach (var t in _state.transactions)
            {
                transactions.Add(new StoreTransactionRecord(t.transactionId, t.storeProductId, new DateTime(t.purchaseTicks, DateTimeKind.Utc)));
                if (!purchased.Contains(t.storeProductId)) purchased.Add(t.storeProductId);
            }

            foreach (var s in _state.subscriptions)
            {
                var active = s.expirationTicks > now.Ticks;
                if (active) activeSubs.Add(s.storeProductId);
                expirations[s.storeProductId] = new DateTime(s.expirationTicks, DateTimeKind.Utc);
                if (!purchased.Contains(s.storeProductId)) purchased.Add(s.storeProductId);

                var def = _context.Config.FindByStoreId(s.storeProductId);
                if (def == null || !def.HasEntitlement) continue;
                var status = new EntitlementStatus(def.entitlementId, active, s.storeProductId,
                    new DateTime(s.expirationTicks, DateTimeKind.Utc), active, new DateTime(s.purchaseTicks, DateTimeKind.Utc), true, "MOCK", "NORMAL");
                if (!entitlements.TryGetValue(def.entitlementId, out var current) || (!current.IsActive && active)) entitlements[def.entitlementId] = status;
            }

            foreach (var storeId in _state.nonConsumables)
            {
                var def = _context.Config.FindByStoreId(storeId);
                if (def == null || !def.HasEntitlement) continue;
                entitlements[def.entitlementId] = new EntitlementStatus(def.entitlementId, true, storeId, null, false, null, true, "MOCK", "NORMAL");
            }

            return new CustomerSnapshot(_state.appUserId, new List<EntitlementStatus>(entitlements.Values), activeSubs, purchased, transactions, false, now,
                expirations);
        }

        private ProductInfo ToInfo(ProductDefinition p)
        {
            var price = ParsePrice(p.mockPrice);
            var title = p.id + " (Mock)";
            return new ProductInfo(p, p.StoreProductId, title, "Mock product " + p.id, string.IsNullOrEmpty(p.mockPrice) ? "$0.99" : p.mockPrice, price, "USD");
        }

        private static decimal ParsePrice(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0.99m;
            var digits = new System.Text.StringBuilder();
            foreach (var c in text)
            {
                if (char.IsDigit(c) || c == '.') digits.Append(c);
            }

            return decimal.TryParse(digits.ToString(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0m;
        }

        private void Respond(Action action)
        {
            var delay = _context != null && _context.Config.mock != null ? _context.Config.mock.responseDelaySeconds : 0f;
            if (_context?.Scheduler == null) action();
            else _context.Scheduler.Schedule(delay, action);
        }

        private void Load()
        {
            if (!Settings.persistPurchases)
            {
                _state = new MockState();
                return;
            }

            var json = _context.Storage.GetString(StorageKeys.MockState);
            _state = string.IsNullOrEmpty(json) ? new MockState() : (JsonUtility.FromJson<MockState>(json) ?? new MockState());
        }

        private void Persist()
        {
            if (!Settings.persistPurchases) return;
            _context.Storage.SetString(StorageKeys.MockState, JsonUtility.ToJson(_state));
            _context.Storage.Save();
        }
    }
}
