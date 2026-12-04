using System;
using System.Collections.Generic;

namespace TNGame.IAP
{
    /// <summary>Lifecycle of the manager. (Vòng đời của manager.)</summary>
    public enum IAPState
    {
        NotInitialized = 0,
        Initializing,
        Ready,
        Failed
    }

    /// <summary>
    /// Game IAP Manager: owns the store provider and the four services
    /// (Purchase, Validation, Inventory, Entitlements). Most games use the static <see cref="GameIAP"/> facade instead.
    /// (Bộ quản lý IAP: giữ store provider và bốn dịch vụ. Hầu hết game chỉ cần dùng facade tĩnh GameIAP.)
    /// </summary>
    public sealed class IAPManager
    {
        private readonly List<Action<bool, IAPError>> _initCallbacks = new List<Action<bool, IAPError>>();
        private readonly Dictionary<string, ProductInfo> _products = new Dictionary<string, ProductInfo>();
        private string _pendingAppUserId;

        public IAPConfig Config { get; }
        public IStoreProvider Store { get; }
        public IIAPStorage Storage { get; }
        public IIAPScheduler Scheduler { get; }

        public PurchaseService Purchase { get; }
        public ValidationService Validation { get; }
        public InventoryService Inventory { get; }
        public EntitlementService Entitlements { get; }

        public IAPState State { get; private set; } = IAPState.NotInitialized;
        public bool IsInitialized => State == IAPState.Ready;
        public IAPError InitializationError { get; private set; }

        /// <summary>RevenueCat app user id (anonymous "$RCAnonymousID:..." until LogIn). (Mã người dùng RevenueCat.)</summary>
        public string AppUserId => Store?.AppUserId;

        /// <summary>Last customer info received from the store. (CustomerInfo gần nhất.)</summary>
        public CustomerSnapshot Customer { get; private set; }

        /// <summary>Raised once initialization finishes (success, error). (Khi khởi tạo xong.)</summary>
        public event Action<bool, IAPError> Initialized;

        /// <summary>Raised when products (prices) are refreshed. (Khi giá sản phẩm được làm mới.)</summary>
        public event Action<IReadOnlyList<ProductInfo>> ProductsUpdated;

        /// <summary>Raised whenever new customer info arrives. (Khi có CustomerInfo mới.)</summary>
        public event Action<CustomerSnapshot> CustomerUpdated;

        /// <param name="config">Configuration asset. (Asset cấu hình.)</param>
        /// <param name="store">Store provider (RevenueCat, Mock or custom). (Store provider.)</param>
        /// <param name="storage">Persistence, default PlayerPrefs. (Lưu trữ, mặc định PlayerPrefs.)</param>
        /// <param name="scheduler">Main-thread scheduler, default hidden runner. (Bộ lập lịch main thread.)</param>
        /// <param name="clock">UTC clock for entitlement expiry (tests). (Đồng hồ UTC, dùng cho test.)</param>
        public IAPManager(IAPConfig config, IStoreProvider store, IIAPStorage storage = null, IIAPScheduler scheduler = null, Func<DateTime> clock = null)
        {
            Config = config ? config : throw new ArgumentNullException(nameof(config));
            Store = store ?? throw new ArgumentNullException(nameof(store));
            Storage = storage ?? new PlayerPrefsStorage();
            Scheduler = scheduler ?? IAPRunner.Instance;

            Inventory = new InventoryService(Storage, clock);
            Entitlements = new EntitlementService(Storage, config.vipEntitlementId, clock);
            Validation = new ValidationService(config, Scheduler);
            Purchase = new PurchaseService(this);

            Store.CustomerUpdated += OnStoreCustomerUpdated;
        }

        // ------------------------------------------------------------------ initialization

        /// <summary>Connect to the store, load entitlements and prices. (Kết nối store, tải quyền lợi và giá.)</summary>
        public void Initialize(Action<bool, IAPError> callback = null, string appUserId = null)
        {
            if (State == IAPState.Ready)
            {
                Invoke(callback, true, null);
                return;
            }

            if (callback != null) _initCallbacks.Add(callback);
            if (State == IAPState.Initializing) return;

            State = IAPState.Initializing;
            InitializationError = null;
            _pendingAppUserId = appUserId;
            IAPLog.Level = Config.logLevel;

            foreach (var problem in Config.Validate()) IAPLog.Warning("Config: " + problem);

            Store.Initialize(new StoreContext(Config, Storage, Scheduler, _pendingAppUserId), error =>
            {
                if (error != null)
                {
                    FinishInit(error);
                    return;
                }

                Store.GetCustomerInfo((customer, customerError) =>
                {
                    if (customerError != null)
                        IAPLog.Warning("Could not load customer info, using cached entitlements: " + customerError);
                    else
                        Customer = customer;

                    // Products failing (e.g. offline) must not block the game. (Lỗi tải giá không được chặn game.)
                    RefreshProducts((ok, productError) =>
                    {
                        State = IAPState.Ready;
                        if (Customer != null) ApplyCustomer(Customer, true);
                        FinishInit(null);
                    });
                });
            });
        }

        private void FinishInit(IAPError error)
        {
            if (error != null)
            {
                State = IAPState.Failed;
                InitializationError = error;
                IAPLog.Error("Initialization failed: " + error);
            }
            else
            {
                IAPLog.Info("Ready with store '" + Store.Name + "', user " + AppUserId);
            }

            var ok = error == null;
            var callbacks = _initCallbacks.ToArray();
            _initCallbacks.Clear();
            foreach (var cb in callbacks) Invoke(cb, ok, error);
            Invoke(Initialized, ok, error);
        }

        // ------------------------------------------------------------------ products

        public ProductInfo GetProductInfo(string productId)
        {
            var def = Config.FindProduct(productId);
            if (def == null) return null;
            return _products.TryGetValue(def.id, out var info) ? info : null;
        }

        public IReadOnlyList<ProductInfo> Products => new List<ProductInfo>(_products.Values);

        /// <summary>Reload localized prices from the store. (Tải lại giá bản địa hoá.)</summary>
        public void RefreshProducts(Action<bool, IAPError> callback)
        {
            Store.FetchProducts(Config.products, (infos, error) =>
            {
                if (error != null) IAPLog.Warning("Could not load products: " + error);
                if (infos != null)
                {
                    foreach (var info in infos)
                    {
                        if (info == null) continue;
                        var def = info.Definition ?? Config.FindByStoreId(info.StoreProductId);
                        if (def == null) continue;
                        info.Definition = def;
                        _products[def.id] = info;
                    }

                    foreach (var def in Config.products)
                    {
                        if (def != null && !string.IsNullOrEmpty(def.id) && !_products.ContainsKey(def.id))
                            IAPLog.Warning("Store did not return product '" + def.StoreProductId + "'. Check the product id in App Store Connect / Play Console / RevenueCat.");
                    }

                    try
                    {
                        ProductsUpdated?.Invoke(Products);
                    }
                    catch (Exception e)
                    {
                        IAPLog.Exception(e, "ProductsUpdated");
                    }
                }

                Invoke(callback, error == null, error);
            });
        }

        // ------------------------------------------------------------------ customer / user

        /// <summary>Fetch the latest customer info (entitlements) from the store. (Lấy CustomerInfo mới nhất.)</summary>
        public void RefreshCustomerInfo(Action<bool, IAPError> callback)
        {
            if (State != IAPState.Ready)
            {
                Invoke(callback, false, new IAPError(IAPErrorCode.NotInitialized, "Not initialized."));
                return;
            }

            Store.GetCustomerInfo((customer, error) =>
            {
                if (customer != null) ApplyCustomer(customer, true);
                Invoke(callback, error == null, error);
            });
        }

        public void GetOfferings(Action<IReadOnlyList<OfferingInfo>, IAPError> callback)
        {
            if (State != IAPState.Ready)
            {
                callback?.Invoke(new OfferingInfo[0], new IAPError(IAPErrorCode.NotInitialized, "Not initialized."));
                return;
            }

            Store.GetOfferings((offerings, error) =>
            {
                if (offerings != null)
                {
                    foreach (var o in offerings)
                    foreach (var p in o.Packages)
                    {
                        if (p.Product != null && p.Product.Definition == null) p.Product.Definition = Config.FindByStoreId(p.Product.StoreProductId);
                    }
                }

                try
                {
                    callback?.Invoke(offerings ?? new OfferingInfo[0], error);
                }
                catch (Exception e)
                {
                    IAPLog.Exception(e, "GetOfferings");
                }
            });
        }

        /// <summary>
        /// Identify the player with your own account id (keeps purchases across devices).
        /// (Định danh người chơi bằng id tài khoản của bạn, giữ giao dịch giữa các thiết bị.)
        /// </summary>
        public void LogIn(string appUserId, Action<bool, IAPError> callback)
        {
            if (State != IAPState.Ready)
            {
                Invoke(callback, false, new IAPError(IAPErrorCode.NotInitialized, "Not initialized."));
                return;
            }

            Store.LogIn(appUserId, (customer, error) =>
            {
                if (customer != null) ApplyCustomer(customer, true);
                Invoke(callback, error == null, error);
            });
        }

        public void LogOut(Action<bool, IAPError> callback)
        {
            if (State != IAPState.Ready)
            {
                Invoke(callback, false, new IAPError(IAPErrorCode.NotInitialized, "Not initialized."));
                return;
            }

            Store.LogOut((customer, error) =>
            {
                if (customer != null) ApplyCustomer(customer, false);
                Invoke(callback, error == null, error);
            });
        }

        internal void ApplyCustomer(CustomerSnapshot customer, bool reconcile)
        {
            if (customer == null) return;
            Customer = customer;
            Entitlements.Apply(customer);

            try
            {
                CustomerUpdated?.Invoke(customer);
            }
            catch (Exception e)
            {
                IAPLog.Exception(e, "CustomerUpdated");
            }

            // Never reconcile during a purchase: the purchase callback delivers it. (Không đối soát khi đang mua.)
            if (reconcile && State == IAPState.Ready && !Purchase.IsPurchasing)
                Purchase.Reconcile(customer, true, PurchaseSource.Recovered, null);
        }

        private void OnStoreCustomerUpdated(CustomerSnapshot customer)
        {
            IAPLog.Verbose("Customer info pushed by store.");
            ApplyCustomer(customer, true);
        }

        /// <summary>Unhooks events (used when re-initializing GameIAP). (Gỡ sự kiện khi khởi tạo lại.)</summary>
        public void Dispose()
        {
            Store.CustomerUpdated -= OnStoreCustomerUpdated;
            State = IAPState.NotInitialized;
        }

        private static void Invoke(Action<bool, IAPError> callback, bool ok, IAPError error)
        {
            if (callback == null) return;
            try
            {
                callback(ok, error);
            }
            catch (Exception e)
            {
                IAPLog.Exception(e, "initialize");
            }
        }
    }
}
