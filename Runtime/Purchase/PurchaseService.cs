using System;
using System.Collections.Generic;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>
    /// Purchase: talks to the store, then sends every paid transaction through
    /// Validation → Inventory → Entitlements. Also handles Restore and recovery of undelivered purchases.
    /// (Thanh toán: gọi store, rồi đưa mọi giao dịch đã trả tiền qua Xác minh → Kho đồ → Quyền lợi.
    /// Đồng thời xử lý Khôi phục và trao lại giao dịch chưa được trao.)
    /// </summary>
    public sealed class PurchaseService
    {
        private sealed class DeliveryInput
        {
            public ProductDefinition Product;
            public string StoreProductId;
            public string TransactionId;
            public CustomerSnapshot Customer;
            public PurchaseSource Source;
            public DateTime? PurchaseDateUtc;
            public string OriginalJson;
            public string Signature;
        }

        private readonly IAPManager _manager;
        private readonly HashSet<string> _inFlight = new HashSet<string>();

        /// <summary>Raised when the store payment sheet is about to open. (Trước khi mở màn hình thanh toán.)</summary>
        public event Action<ProductDefinition> PurchaseStarted;

        /// <summary>Raised for every finished purchase, restore item or recovered transaction. (Sau mỗi giao dịch kết thúc.)</summary>
        public event Action<PurchaseResult> PurchaseCompleted;

        internal PurchaseService(IAPManager manager)
        {
            _manager = manager;
        }

        /// <summary>True while a payment sheet is open. (Đang có giao dịch.)</summary>
        public bool IsPurchasing { get; private set; }

        // ------------------------------------------------------------------ buy

        /// <summary>Buy a product by game id. (Mua sản phẩm theo id game.)</summary>
        public void Buy(string productId, Action<PurchaseResult> callback)
        {
            if (!_manager.IsInitialized)
            {
                Finish(PurchaseResult.Fail(PurchaseStatus.NotInitialized, null, productId,
                    new IAPError(IAPErrorCode.NotInitialized, "GameIAP is not initialized yet. Use GameIAP.WhenReady(...).")), callback, false);
                return;
            }

            var product = _manager.Config.FindProduct(productId);
            if (product == null)
            {
                Finish(PurchaseResult.Fail(PurchaseStatus.ProductNotFound, null, productId,
                    new IAPError(IAPErrorCode.ProductNotFound, "Product '" + productId + "' is not in IAPConfig.")), callback, false);
                return;
            }

            if (!product.IsAvailable)
            {
                Finish(PurchaseResult.Fail(PurchaseStatus.ProductNotFound, product, productId,
                    new IAPError(IAPErrorCode.ProductUnavailable, "'" + product.id + "' is " + product.PlatformsLabel +
                                                                  " and is not sold on this platform. (Gói này không bán trên nền tảng này.)")), callback, false);
                return;
            }

            if (IsPurchasing)
            {
                Finish(PurchaseResult.Fail(PurchaseStatus.PurchaseInProgress, product, productId,
                    new IAPError(IAPErrorCode.InProgress, "Another purchase is in progress.")), callback, false);
                return;
            }

            if (IsAlreadyOwned(product))
            {
                Finish(PurchaseResult.Fail(PurchaseStatus.AlreadyOwned, product, productId,
                    new IAPError(IAPErrorCode.AlreadyOwned, "'" + product.id + "' is already owned.")), callback, false);
                return;
            }

            IsPurchasing = true;
            SafeInvoke(PurchaseStarted, product, "PurchaseStarted");
            IAPLog.Info("Buying " + product.id + " (" + product.StoreProductId + ") via " + _manager.Store.Name);

            _manager.Store.Purchase(product, storeResult => OnStoreResult(product, storeResult, callback));
        }

        /// <summary>Buy a RevenueCat package from an offering (paywalls / experiments). (Mua package từ offering.)</summary>
        public void BuyPackage(string offeringId, string packageId, Action<PurchaseResult> callback)
        {
            if (!_manager.IsInitialized)
            {
                Finish(PurchaseResult.Fail(PurchaseStatus.NotInitialized, null, packageId,
                    new IAPError(IAPErrorCode.NotInitialized, "GameIAP is not initialized yet.")), callback, false);
                return;
            }

            if (IsPurchasing)
            {
                Finish(PurchaseResult.Fail(PurchaseStatus.PurchaseInProgress, null, packageId,
                    new IAPError(IAPErrorCode.InProgress, "Another purchase is in progress.")), callback, false);
                return;
            }

            IsPurchasing = true;
            SafeInvoke(PurchaseStarted, null, "PurchaseStarted");
            _manager.Store.PurchasePackage(offeringId, packageId, storeResult =>
            {
                var product = _manager.Config.FindByStoreId(storeResult.StoreProductId) ?? _manager.Config.FindProduct(packageId);
                OnStoreResult(product, storeResult, callback, packageId);
            });
        }

        private void OnStoreResult(ProductDefinition product, StorePurchaseResult storeResult, Action<PurchaseResult> callback, string fallbackId = null)
        {
            var productId = product != null ? product.id : fallbackId ?? storeResult.StoreProductId;

            if (storeResult.Customer != null) _manager.ApplyCustomer(storeResult.Customer, false);

            if (storeResult.Status != PurchaseStatus.Success)
            {
                if (storeResult.Status == PurchaseStatus.AlreadyOwned)
                {
                    // The store says it is owned: sync so the item/entitlement is delivered. (Store báo đã sở hữu: đồng bộ để trao lại.)
                    _manager.RefreshCustomerInfo(null);
                }

                Finish(PurchaseResult.Fail(storeResult.Status, product, productId, storeResult.Error, storeResult.StoreProductId), callback, true);
                return;
            }

            if (product == null)
            {
                IAPLog.Warning("Purchased store product '" + storeResult.StoreProductId +
                               "' is not in IAPConfig: entitlements are updated but no inventory reward is granted.");
                Finish(new PurchaseResult(PurchaseStatus.Success, null, productId, storeResult.StoreProductId, storeResult.TransactionId, null, null,
                    PurchaseSource.Purchase), callback, true);
                return;
            }

            var input = new DeliveryInput
            {
                Product = product,
                StoreProductId = storeResult.StoreProductId,
                TransactionId = storeResult.TransactionId,
                Customer = storeResult.Customer,
                Source = PurchaseSource.Purchase,
                PurchaseDateUtc = storeResult.PurchaseDateUtc,
                OriginalJson = storeResult.OriginalJson,
                Signature = storeResult.Signature
            };
            Deliver(input, result => Finish(result, callback, true));
        }

        // ------------------------------------------------------------------ restore

        /// <summary>
        /// Restore purchases (required by Apple for non-consumables/subscriptions).
        /// (Khôi phục giao dịch - Apple bắt buộc có nút này cho sản phẩm vĩnh viễn/đăng ký.)
        /// </summary>
        public void Restore(Action<RestoreResult> callback)
        {
            if (!_manager.IsInitialized)
            {
                SafeCallback(callback, new RestoreResult(new IAPError(IAPErrorCode.NotInitialized, "GameIAP is not initialized yet."), null, null));
                return;
            }

            _manager.Store.Restore((customer, error) =>
            {
                if (error != null || customer == null)
                {
                    SafeCallback(callback, new RestoreResult(error ?? new IAPError(IAPErrorCode.Unknown, "Restore returned no data."), null, null));
                    return;
                }

                _manager.ApplyCustomer(customer, false);
                Reconcile(customer, false, PurchaseSource.Restore,
                    restored => SafeCallback(callback, new RestoreResult(null, restored, _manager.Entitlements.Active)));
            });
        }

        // ------------------------------------------------------------------ pending deliveries

        /// <summary>
        /// Paid transactions that are not delivered yet according to the last store data, e.g. because your server
        /// rejected or timed out. Show them in UI ("1 purchase is waiting") if you like.
        /// (Giao dịch đã trả tiền nhưng chưa được trao theo dữ liệu store gần nhất, ví dụ do server từ chối hoặc quá thời gian.)
        /// </summary>
        public IReadOnlyList<PendingDelivery> GetPendingDeliveries()
        {
            var customer = _manager.Customer;
            return customer == null ? new PendingDelivery[0] : CollectUndelivered(customer, true);
        }

        /// <summary>
        /// Fetch fresh customer info and try to deliver every pending transaction again (e.g. after your server is back).
        /// The callback receives one result per attempted transaction.
        /// (Lấy CustomerInfo mới và thử trao lại mọi giao dịch đang chờ, ví dụ khi server hoạt động lại.)
        /// </summary>
        public void RetryPendingDeliveries(Action<IReadOnlyList<PurchaseResult>> callback)
        {
            if (!_manager.IsInitialized || IsPurchasing)
            {
                SafeCallback(callback, (IReadOnlyList<PurchaseResult>)new PurchaseResult[0]);
                return;
            }

            _manager.Store.GetCustomerInfo((customer, error) =>
            {
                customer = customer ?? _manager.Customer;
                if (customer == null)
                {
                    SafeCallback(callback, (IReadOnlyList<PurchaseResult>)new PurchaseResult[0]);
                    return;
                }

                if (error == null) _manager.ApplyCustomer(customer, false);
                Reconcile(customer, true, PurchaseSource.Recovered, results => SafeCallback(callback, (IReadOnlyList<PurchaseResult>)results));
            });
        }

        // ------------------------------------------------------------------ reconciliation

        private List<PendingDelivery> CollectUndelivered(CustomerSnapshot customer, bool includeConsumables)
        {
            var list = new List<PendingDelivery>();
            var config = _manager.Config;
            var inventory = _manager.Inventory;

            foreach (var product in config.products)
            {
                if (product == null || product.type != ProductType.NonConsumable) continue;
                if (inventory.IsDelivered(product, null) || !customer.HasPurchased(product)) continue;
                list.Add(new PendingDelivery(product, product.StoreProductId, null, null));
            }

            if (includeConsumables && config.recoverUnprocessedTransactions)
            {
                var since = inventory.Ledger.CreatedUtc;
                foreach (var tx in customer.NonSubscriptionTransactions)
                {
                    var product = config.FindByStoreId(tx.StoreProductId);
                    if (product == null || product.type != ProductType.Consumable) continue;
                    if (string.IsNullOrEmpty(tx.TransactionId) || tx.PurchaseDateUtc < since) continue;
                    if (inventory.IsDelivered(product, tx.TransactionId)) continue;
                    list.Add(new PendingDelivery(product, tx.StoreProductId, tx.TransactionId, tx.PurchaseDateUtc));
                }
            }

            return list;
        }

        /// <summary>
        /// Delivers what the store knows but this device has not delivered yet:
        /// non-consumables (always) and consumables bought after this device started tracking (optional).
        /// (Trao những gì store biết nhưng máy chưa trao: sản phẩm vĩnh viễn, và vật phẩm tiêu hao mua sau khi máy bắt đầu theo dõi.)
        /// </summary>
        internal void Reconcile(CustomerSnapshot customer, bool includeConsumables, PurchaseSource source, Action<List<PurchaseResult>> done)
        {
            var results = new List<PurchaseResult>();
            var work = new List<Action<Action>>();

            foreach (var pending in CollectUndelivered(customer, includeConsumables))
            {
                var p = pending;
                var input = new DeliveryInput
                {
                    Product = p.Product,
                    StoreProductId = p.StoreProductId,
                    TransactionId = p.TransactionId,
                    Customer = customer,
                    Source = p.Product.type == ProductType.Consumable ? PurchaseSource.Recovered : source,
                    PurchaseDateUtc = p.PurchaseDateUtc
                };
                work.Add(next => Deliver(input, r =>
                {
                    results.Add(r);
                    next();
                }));
            }

            RunSequential(work, 0, () =>
            {
                foreach (var r in results)
                {
                    if (r.IsSuccess) SafeInvoke(PurchaseCompleted, r, "PurchaseCompleted");
                }

                done?.Invoke(results);
            });
        }

        // ------------------------------------------------------------------ delivery pipeline

        private void Deliver(DeliveryInput input, Action<PurchaseResult> done)
        {
            var product = input.Product;
            var key = InventoryService.LedgerKey(product, input.TransactionId);
            if (_manager.Inventory.IsDelivered(product, input.TransactionId))
            {
                done(new PurchaseResult(PurchaseStatus.Success, product, product.id, input.StoreProductId, input.TransactionId, null, null, input.Source));
                return;
            }

            if (!_inFlight.Add(key))
            {
                done(PurchaseResult.Fail(PurchaseStatus.PurchaseInProgress, product, product.id,
                    new IAPError(IAPErrorCode.InProgress, "Transaction is already being processed."), input.StoreProductId, input.TransactionId, input.Source));
                return;
            }

            var request = BuildRequest(input);
            _manager.Validation.Validate(request, validation =>
            {
                _inFlight.Remove(key);
                if (!validation.IsValid)
                {
                    done(PurchaseResult.Fail(PurchaseStatus.ValidationFailed, product, product.id,
                        new IAPError(IAPErrorCode.ValidationFailed, validation.Reason), input.StoreProductId, input.TransactionId, input.Source));
                    return;
                }

                var rewards = _manager.Inventory.Deliver(product, input.TransactionId, input.Source, validation);
                done(new PurchaseResult(PurchaseStatus.Success, product, product.id, input.StoreProductId, input.TransactionId, rewards, null,
                    input.Source, validation.GrantedByServer));
            });
        }

        private ValidationRequest BuildRequest(DeliveryInput input)
        {
            var request = new ValidationRequest(input.Product, input.StoreProductId, input.TransactionId, input.Customer, _manager.AppUserId, input.Source);
            var tx = input.Customer?.FindTransaction(input.TransactionId);
            request.PurchaseDateUtc = input.PurchaseDateUtc ?? tx?.PurchaseDateUtc;
            request.OriginalJson = input.OriginalJson;
            request.Signature = input.Signature;
            request.StoreName = _manager.Store.Name;
            request.Platform = IAPPlatform.Current(_manager.Config);

            var info = _manager.GetProductInfo(input.Product.id);
            if (info != null)
            {
                request.Price = info.Price;
                request.CurrencyCode = info.CurrencyCode;
                request.PriceString = info.PriceString;
            }

            return request;
        }

        private bool IsAlreadyOwned(ProductDefinition product)
        {
            switch (product.type)
            {
                case ProductType.NonConsumable:
                    return _manager.Inventory.OwnsProduct(product.id);
                case ProductType.Subscription:
                    var entitlementId = product.HasEntitlement ? product.entitlementId : product.isVip ? VipResolver.VipId : null;
                    if (entitlementId == null) return false;
                    var e = _manager.Entitlements.GetFromSource(EntitlementService.StoreSource, entitlementId);
                    return e != null && e.IsActiveAt(_manager.Entitlements.Now) && product.MatchesStoreId(e.ProductId);
                default:
                    return false;
            }
        }

        private void Finish(PurchaseResult result, Action<PurchaseResult> callback, bool wasPurchasing)
        {
            if (wasPurchasing) IsPurchasing = false;

            if (result.IsSuccess) IAPLog.Info(result.ToString());
            else if (result.Status == PurchaseStatus.Cancelled) IAPLog.Verbose(result.ToString());
            else IAPLog.Warning(result.ToString());

            SafeInvoke(PurchaseCompleted, result, "PurchaseCompleted");
            SafeCallback(callback, result);
        }

        private static void RunSequential(List<Action<Action>> work, int index, Action done)
        {
            if (index >= work.Count)
            {
                done();
                return;
            }

            work[index](() => RunSequential(work, index + 1, done));
        }

        private static void SafeInvoke<T>(Action<T> evt, T arg, string name)
        {
            if (evt == null) return;
            try
            {
                evt(arg);
            }
            catch (Exception e)
            {
                IAPLog.Exception(e, name);
            }
        }

        private static void SafeCallback<T>(Action<T> callback, T arg)
        {
            SafeInvoke(callback, arg, "user");
        }
    }

    /// <summary>Platform name sent to your server. (Tên nền tảng gửi cho server.)</summary>
    public static class IAPPlatform
    {
        public static string Current(IAPConfig config)
        {
            if (Application.isEditor) return "editor";
            switch (Application.platform)
            {
                case RuntimePlatform.IPhonePlayer:
                    return "ios";
                case RuntimePlatform.Android:
                    return config != null && config.useAmazon ? "amazon" : "android";
                case RuntimePlatform.OSXPlayer:
                    return "macos";
                default:
                    return Application.platform.ToString().ToLowerInvariant();
            }
        }
    }
}
