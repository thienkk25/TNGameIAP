using System;
using System.Collections.Generic;
using UnityEngine;

namespace TNGame.IAP.RevenueCat
{
    /// <summary>
    /// Store provider backed by the RevenueCat Unity SDK. RevenueCat talks to StoreKit / Google Play Billing,
    /// validates receipts on its servers and returns entitlements, so there is no per-platform payment code.
    /// This assembly only compiles when the RevenueCat SDK is installed (define TNGAME_IAP_REVENUECAT).
    /// (Store provider dùng RevenueCat Unity SDK. RevenueCat giao tiếp với StoreKit / Google Play Billing,
    /// xác minh hoá đơn trên server và trả về quyền lợi, nên không cần code thanh toán riêng cho từng nền tảng.)
    /// </summary>
    public sealed class RevenueCatStoreProvider : IStoreProvider
    {
        private const string TypeSubscription = "subs";
        private const string TypeInApp = "inapp";

        // RevenueCat error codes (PurchasesErrorCode). (Mã lỗi RevenueCat.)
        private const int ErrPurchaseCancelled = 1;
        private const int ErrStoreProblem = 2;
        private const int ErrPurchaseNotAllowed = 3;
        private const int ErrPurchaseInvalid = 4;
        private const int ErrProductNotAvailable = 5;
        private const int ErrProductAlreadyPurchased = 6;
        private const int ErrNetwork = 10;
        private const int ErrInvalidCredentials = 11;
        private const int ErrOperationInProgress = 15;
        private const int ErrPaymentPending = 20;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            StoreProviderRegistry.Register(StoreProviderRegistry.RevenueCat, () => new RevenueCatStoreProvider());
        }

        private readonly Dictionary<string, Purchases.Package> _packages = new Dictionary<string, Purchases.Package>();
        private StoreContext _context;
        private Purchases _purchases;
        private CustomerInfoForwarder _forwarder;

        public string Name => StoreProviderRegistry.RevenueCat;

        public string AppUserId => _purchases != null ? SafeGetAppUserId() : null;

        public event Action<CustomerSnapshot> CustomerUpdated;

        // ------------------------------------------------------------------ setup

        public void Initialize(StoreContext context, Action<IAPError> done)
        {
            _context = context;
            var config = context.Config;
            var apiKey = config.GetApiKeyForCurrentPlatform();
            if (string.IsNullOrEmpty(apiKey))
            {
                done(new IAPError(IAPErrorCode.Configuration, "RevenueCat API key for this platform is empty in IAPConfig."));
                return;
            }

            var existing = FindExisting();
            bool needsConfigure;
            if (existing != null)
            {
                // Reuse a Purchases object already placed in the scene. (Dùng lại Purchases có sẵn trong scene.)
                _purchases = existing;
                needsConfigure = existing.useRuntimeSetup;
                _forwarder = existing.gameObject.GetComponent<CustomerInfoForwarder>();
                if (_forwarder == null) _forwarder = existing.gameObject.AddComponent<CustomerInfoForwarder>();
                if (existing.listener != _forwarder) _forwarder.Inner = existing.listener;
                IAPLog.Info("Using existing RevenueCat Purchases object '" + existing.name + "'.");
            }
            else
            {
                var go = new GameObject("TNGameIAP_RevenueCat");
                go.SetActive(false); // set fields before Awake/Start (đặt field trước Awake/Start)
                UnityEngine.Object.DontDestroyOnLoad(go);
                _purchases = go.AddComponent<Purchases>();
                _purchases.useRuntimeSetup = true;
                _purchases.useAmazon = config.useAmazon;
                _purchases.productIdentifiers = new string[0];
                _forwarder = go.AddComponent<CustomerInfoForwarder>();
                go.SetActive(true);
                needsConfigure = true;
            }

            _purchases.listener = _forwarder;
            _forwarder.Received = info => CustomerUpdated?.Invoke(Map(info));

            // Purchases creates its native wrapper in Start(), so configure on the next frame.
            // (Purchases tạo wrapper trong Start(), nên cấu hình ở frame kế tiếp.)
            context.Scheduler.Schedule(0f, () =>
            {
                try
                {
                    _purchases.SetLogLevel(MapLogLevel(config.logLevel));
                    if (needsConfigure)
                    {
                        var builder = Purchases.PurchasesConfiguration.Builder.Init(apiKey)
                            .SetUseAmazon(config.useAmazon)
                            .SetEntitlementVerificationMode(config.enableSignatureVerification
                                ? Purchases.EntitlementVerificationMode.Informational
                                : Purchases.EntitlementVerificationMode.Disabled);
                        if (!string.IsNullOrEmpty(context.AppUserId)) builder = builder.SetAppUserId(context.AppUserId);
                        _purchases.Configure(builder.Build());
                    }
                    else if (!string.IsNullOrEmpty(context.AppUserId))
                    {
                        IAPLog.Warning("Purchases object is configured from its Inspector; the appUserId passed to Initialize is ignored. Use GameIAP.LogIn instead.");
                    }

                    done(null);
                }
                catch (Exception e)
                {
                    done(new IAPError(IAPErrorCode.StoreUnavailable, "RevenueCat configure failed: " + e.Message));
                }
            });
        }

        private static Purchases FindExisting()
        {
#if UNITY_2023_1_OR_NEWER
            return UnityEngine.Object.FindAnyObjectByType<Purchases>();
#else
            return UnityEngine.Object.FindObjectOfType<Purchases>();
#endif
        }

        // ------------------------------------------------------------------ products

        public void FetchProducts(IReadOnlyList<ProductDefinition> products, Action<IReadOnlyList<ProductInfo>, IAPError> done)
        {
            var subs = new List<string>();
            var inApp = new List<string>();
            foreach (var p in products)
            {
                if (p == null || string.IsNullOrEmpty(p.id)) continue;
                (p.type == ProductType.Subscription ? subs : inApp).Add(p.StoreProductId);
            }

            var results = new List<ProductInfo>();
            IAPError firstError = null;
            var pending = 0;
            var batches = new List<KeyValuePair<string, string[]>>();
            if (subs.Count > 0) batches.Add(new KeyValuePair<string, string[]>(TypeSubscription, subs.ToArray()));
            if (inApp.Count > 0) batches.Add(new KeyValuePair<string, string[]>(TypeInApp, inApp.ToArray()));

            if (batches.Count == 0)
            {
                done(results, null);
                return;
            }

            pending = batches.Count;
            foreach (var batch in batches)
            {
                _purchases.GetProducts(batch.Value, (storeProducts, error) =>
                {
                    if (error != null && firstError == null) firstError = MapError(error);
                    if (storeProducts != null)
                    {
                        foreach (var sp in storeProducts)
                        {
                            var info = ToInfo(sp);
                            if (info != null && results.Find(r => r.StoreProductId == info.StoreProductId) == null) results.Add(info);
                        }
                    }

                    if (--pending == 0) done(results, firstError);
                }, batch.Key);
            }
        }

        // ------------------------------------------------------------------ purchase

        public void Purchase(ProductDefinition product, Action<StorePurchaseResult> done)
        {
            var storeId = product.StoreProductId;
            var type = product.type == ProductType.Subscription ? TypeSubscription : TypeInApp;
            _purchases.PurchaseProduct(storeId, result => done(MapPurchase(result, storeId)), type);
        }

        public void PurchasePackage(string offeringId, string packageId, Action<StorePurchaseResult> done)
        {
            if (!_packages.TryGetValue(PackageKey(offeringId, packageId), out var package))
            {
                done(StorePurchaseResult.Failure(PurchaseStatus.ProductNotFound, packageId,
                    new IAPError(IAPErrorCode.ProductNotFound, "Package '" + packageId + "' of offering '" + offeringId + "' not loaded. Call GameIAP.GetOfferings first.")));
                return;
            }

            var storeId = package.StoreProduct != null ? package.StoreProduct.Identifier : packageId;
            _purchases.PurchasePackage(package, result => done(MapPurchase(result, storeId)));
        }

        private StorePurchaseResult MapPurchase(Purchases.PurchaseResult result, string requestedStoreId)
        {
            if (result == null)
                return StorePurchaseResult.Failure(PurchaseStatus.Failed, requestedStoreId, new IAPError(IAPErrorCode.Unknown, "Empty purchase result."));

            var storeId = !string.IsNullOrEmpty(result.ProductIdentifier) ? result.ProductIdentifier : requestedStoreId;
            if (result.UserCancelled)
                return StorePurchaseResult.Failure(PurchaseStatus.Cancelled, storeId, new IAPError(IAPErrorCode.Cancelled, "Purchase cancelled."));

            if (result.Error != null)
            {
                var error = MapError(result.Error);
                var status = PurchaseStatus.Failed;
                if (error.Code == IAPErrorCode.Cancelled) status = PurchaseStatus.Cancelled;
                else if (error.Code == IAPErrorCode.PaymentPending) status = PurchaseStatus.Pending;
                else if (error.Code == IAPErrorCode.AlreadyOwned) status = PurchaseStatus.AlreadyOwned;
                else if (error.Code == IAPErrorCode.ProductUnavailable) status = PurchaseStatus.ProductNotFound;
                return new StorePurchaseResult(status, storeId, null, result.CustomerInfo != null ? Map(result.CustomerInfo) : null, error);
            }

            var tx = result.StoreTransaction;
            var success = StorePurchaseResult.Success(storeId, tx != null ? tx.TransactionIdentifier : null, Map(result.CustomerInfo));
            return tx != null ? success.WithTransactionDetails(tx.PurchaseDate, tx.OriginalJson, tx.Signature) : success;
        }

        // ------------------------------------------------------------------ customer

        public void GetCustomerInfo(Action<CustomerSnapshot, IAPError> done)
        {
            _purchases.GetCustomerInfo((info, error) => done(info != null ? Map(info) : null, error != null ? MapError(error) : null));
        }

        public void Restore(Action<CustomerSnapshot, IAPError> done)
        {
            _purchases.RestorePurchases((info, error) => done(info != null ? Map(info) : null, error != null ? MapError(error) : null));
        }

        public void LogIn(string appUserId, Action<CustomerSnapshot, IAPError> done)
        {
            _purchases.LogIn(appUserId, (info, created, error) => done(info != null ? Map(info) : null, error != null ? MapError(error) : null));
        }

        public void LogOut(Action<CustomerSnapshot, IAPError> done)
        {
            _purchases.LogOut((info, error) => done(info != null ? Map(info) : null, error != null ? MapError(error) : null));
        }

        public void GetOfferings(Action<IReadOnlyList<OfferingInfo>, IAPError> done)
        {
            _purchases.GetOfferings((offerings, error) =>
            {
                var list = new List<OfferingInfo>();
                if (offerings != null && offerings.All != null)
                {
                    var currentId = offerings.Current != null ? offerings.Current.Identifier : null;
                    foreach (var kv in offerings.All)
                    {
                        var offering = kv.Value;
                        if (offering == null) continue;
                        var packages = new List<PackageInfo>();
                        if (offering.AvailablePackages != null)
                        {
                            foreach (var p in offering.AvailablePackages)
                            {
                                if (p == null) continue;
                                _packages[PackageKey(offering.Identifier, p.Identifier)] = p;
                                packages.Add(new PackageInfo(p.Identifier, offering.Identifier, p.PackageType, ToInfo(p.StoreProduct)));
                            }
                        }

                        list.Add(new OfferingInfo(offering.Identifier, offering.ServerDescription, offering.Identifier == currentId, packages));
                    }
                }

                done(list, error != null ? MapError(error) : null);
            });
        }

        // ------------------------------------------------------------------ mapping (chuyển đổi dữ liệu)

        private CustomerSnapshot Map(Purchases.CustomerInfo info)
        {
            if (info == null) return null;

            var entitlements = new List<EntitlementStatus>();
            var verificationFailed = false;
            if (info.Entitlements != null)
            {
                verificationFailed = info.Entitlements.Verification == Purchases.VerificationResult.Failed;
                if (info.Entitlements.All != null)
                {
                    foreach (var kv in info.Entitlements.All)
                    {
                        var e = kv.Value;
                        if (e == null) continue;
                        entitlements.Add(new EntitlementStatus(e.Identifier, e.IsActive, e.ProductIdentifier, e.ExpirationDate, e.WillRenew,
                            e.LatestPurchaseDate, e.IsSandbox, e.Store, e.PeriodType));
                    }
                }
            }

            var transactions = new List<StoreTransactionRecord>();
            if (info.NonSubscriptionTransactions != null)
            {
                foreach (var t in info.NonSubscriptionTransactions)
                {
                    if (t != null) transactions.Add(new StoreTransactionRecord(t.TransactionIdentifier, t.ProductIdentifier, t.PurchaseDate));
                }
            }

            return new CustomerSnapshot(info.OriginalAppUserId, entitlements, info.ActiveSubscriptions, info.AllPurchasedProductIdentifiers,
                transactions, verificationFailed, info.RequestDate, info.AllExpirationDates);
        }

        private ProductInfo ToInfo(Purchases.StoreProduct sp)
        {
            if (sp == null) return null;
            var def = _context.Config.FindByStoreId(sp.Identifier);
            return new ProductInfo(def, sp.Identifier, sp.Title, sp.Description, sp.PriceString, (decimal)sp.Price, sp.CurrencyCode);
        }

        private static IAPError MapError(Purchases.Error error)
        {
            if (error == null) return null;
            IAPErrorCode code;
            switch (error.Code)
            {
                case ErrPurchaseCancelled: code = IAPErrorCode.Cancelled; break;
                case ErrPaymentPending: code = IAPErrorCode.PaymentPending; break;
                case ErrProductAlreadyPurchased: code = IAPErrorCode.AlreadyOwned; break;
                case ErrProductNotAvailable: code = IAPErrorCode.ProductUnavailable; break;
                case ErrNetwork: code = IAPErrorCode.NetworkError; break;
                case ErrPurchaseNotAllowed: code = IAPErrorCode.NotAllowed; break;
                case ErrInvalidCredentials: code = IAPErrorCode.Configuration; break;
                case ErrOperationInProgress: code = IAPErrorCode.InProgress; break;
                case ErrStoreProblem:
                case ErrPurchaseInvalid: code = IAPErrorCode.PaymentFailed; break;
                default: code = IAPErrorCode.Unknown; break;
            }

            return new IAPError(code, error.Message, error.Code, error.UnderlyingErrorMessage);
        }

        private static Purchases.LogLevel MapLogLevel(IAPLogLevel level)
        {
            switch (level)
            {
                case IAPLogLevel.Verbose: return Purchases.LogLevel.Debug;
                case IAPLogLevel.Info: return Purchases.LogLevel.Info;
                case IAPLogLevel.Warning: return Purchases.LogLevel.Warn;
                default: return Purchases.LogLevel.Error;
            }
        }

        private static string PackageKey(string offeringId, string packageId)
        {
            return offeringId + "/" + packageId;
        }

        private string SafeGetAppUserId()
        {
            try
            {
                return _purchases.GetAppUserId();
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
