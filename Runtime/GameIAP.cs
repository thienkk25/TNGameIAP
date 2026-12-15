using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>
    /// One-line API for the whole IAP system. (API một dòng cho toàn bộ hệ thống IAP.)
    /// <code>
    /// GameIAP.Buy("gems_100", result =&gt; { if (result.IsSuccess) ShowToast("+100 gems"); });
    /// if (GameIAP.IsVip) EnableVipPerks();
    /// long gems = GameIAP.GetItem("gem");
    /// </code>
    /// </summary>
    public static class GameIAP
    {
        private static IAPManager s_manager;
        private static readonly List<Action> s_whenReady = new List<Action>();
        private static readonly List<IPurchaseValidator> s_validators = new List<IPurchaseValidator>();
        private static readonly List<IEntitlementProvider> s_entitlementProviders = new List<IEntitlementProvider>();
        private static IRewardHandler s_rewardHandler;
        private static Action<RewardGrant> s_customRewardHandler;

        // ------------------------------------------------------------------ events (survive re-initialization)

        /// <summary>Initialization finished successfully. (Khởi tạo thành công.)</summary>
        public static event Action Initialized;

        /// <summary>Initialization failed. (Khởi tạo thất bại.)</summary>
        public static event Action<IAPError> InitializeFailed;

        /// <summary>Any purchase / restore / recovery finished. (Mọi giao dịch kết thúc.)</summary>
        public static event Action<PurchaseResult> PurchaseCompleted;

        /// <summary>(itemId, newBalance). (Số dư vật phẩm thay đổi.)</summary>
        public static event Action<string, long> InventoryChanged;

        /// <summary>Entitlements were refreshed. (Quyền lợi được làm mới.)</summary>
        public static event Action<IReadOnlyList<EntitlementStatus>> EntitlementsChanged;

        /// <summary>VIP turned on (bought, restored) or off (expired). (VIP vừa bật hoặc tắt.)</summary>
        public static event Action<bool> VipChanged;

        /// <summary>Localized prices were loaded. (Giá đã được tải.)</summary>
        public static event Action<IReadOnlyList<ProductInfo>> ProductsUpdated;

        // ------------------------------------------------------------------ state

        public static IAPManager Manager => s_manager;
        public static IAPState State => s_manager?.State ?? IAPState.NotInitialized;
        public static bool IsInitialized => s_manager != null && s_manager.IsInitialized;
        public static IAPConfig Config => s_manager?.Config;

        public static PurchaseService Purchase => s_manager?.Purchase;
        public static ValidationService Validation => s_manager?.Validation;
        public static InventoryService Inventory => s_manager?.Inventory;
        public static EntitlementService Entitlements => s_manager?.Entitlements;

        /// <summary>Current RevenueCat app user id. (Mã người dùng RevenueCat hiện tại.)</summary>
        public static string AppUserId => s_manager?.AppUserId;

        // ------------------------------------------------------------------ initialization

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            // Supports "Enter Play Mode Options" with domain reload disabled. (Hỗ trợ tắt domain reload.)
            s_manager?.Dispose();
            s_manager = null;
            s_whenReady.Clear();
            s_validators.Clear();
            s_entitlementProviders.Clear();
            s_rewardHandler = null;
            s_customRewardHandler = null;
            CustomStorage = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            if (s_manager != null) return;
            var config = Resources.Load<IAPConfig>(IAPConfig.ResourcesPath);
            if (config != null && config.autoInitialize) Initialize(config);
        }

        /// <summary>Initialize with Assets/Resources/TNGameIAPConfig.asset. (Khởi tạo với config trong Resources.)</summary>
        public static void Initialize(Action<bool> onComplete = null)
        {
            var config = Resources.Load<IAPConfig>(IAPConfig.ResourcesPath);
            if (config == null)
            {
                var error = new IAPError(IAPErrorCode.Configuration,
                    "No IAPConfig found at Resources/" + IAPConfig.ResourcesPath + ". Create one with Tools > TNGame IAP > Settings.");
                IAPLog.Error(error.Message);
                SafeInvoke(InitializeFailed, error);
                onComplete?.Invoke(false);
                return;
            }

            Initialize(config, onComplete);
        }

        /// <summary>Initialize with a config (asset or built with IAPConfig.Create()). (Khởi tạo với config.)</summary>
        public static void Initialize(IAPConfig config, Action<bool> onComplete = null, string appUserId = null)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            IAPLog.Level = config.logLevel;

            if (s_manager != null && s_manager.Config == config && s_manager.State != IAPState.Failed)
            {
                s_manager.Initialize((ok, _) => onComplete?.Invoke(ok), appUserId);
                return;
            }

            var store = StoreProviderRegistry.CreateFor(config, out var error);
            if (store == null)
            {
                IAPLog.Error(error.Message);
                SafeInvoke(InitializeFailed, error);
                onComplete?.Invoke(false);
                return;
            }

            Initialize(new IAPManager(config, store, CustomStorage), onComplete, appUserId);
        }

        /// <summary>
        /// Advanced: initialize with a custom manager (own store provider, storage or scheduler).
        /// (Nâng cao: khởi tạo với manager tuỳ chỉnh.)
        /// </summary>
        public static void Initialize(IAPManager manager, Action<bool> onComplete = null, string appUserId = null)
        {
            if (manager == null) throw new ArgumentNullException(nameof(manager));
            if (s_manager != null && s_manager != manager) s_manager.Dispose();
            s_manager = manager;
            Hook(manager);
            ApplyRegistrations(manager);
            manager.Initialize((ok, error) =>
            {
                if (ok)
                {
                    SafeInvoke(Initialized);
                    var queued = s_whenReady.ToArray();
                    s_whenReady.Clear();
                    foreach (var a in queued) SafeInvoke(a);
                }
                else
                {
                    SafeInvoke(InitializeFailed, error);
                }

                onComplete?.Invoke(ok);
            }, appUserId);
        }

        /// <summary>Run now if ready, otherwise right after initialization. (Chạy ngay nếu sẵn sàng, không thì sau khi khởi tạo.)</summary>
        public static void WhenReady(Action action)
        {
            if (action == null) return;
            if (IsInitialized) SafeInvoke(action);
            else s_whenReady.Add(action);
        }

        public static Task<bool> InitializeAsync(IAPConfig config = null)
        {
            var tcs = new TaskCompletionSource<bool>();
            if (config == null) Initialize(ok => tcs.TrySetResult(ok));
            else Initialize(config, ok => tcs.TrySetResult(ok));
            return tcs.Task;
        }

        // ------------------------------------------------------------------ purchase (Thanh toán)

        /// <summary>Buy a product by its game id. (Mua sản phẩm theo id.)</summary>
        public static void Buy(string productId, Action<PurchaseResult> callback = null)
        {
            if (s_manager == null)
            {
                callback?.Invoke(PurchaseResult.Fail(PurchaseStatus.NotInitialized, null, productId,
                    new IAPError(IAPErrorCode.NotInitialized, "Call GameIAP.Initialize first (or enable Auto Initialize).")));
                return;
            }

            s_manager.Purchase.Buy(productId, callback);
        }

        public static Task<PurchaseResult> BuyAsync(string productId)
        {
            var tcs = new TaskCompletionSource<PurchaseResult>();
            Buy(productId, r => tcs.TrySetResult(r));
            return tcs.Task;
        }

        /// <summary>Buy a package of a RevenueCat offering. (Mua package trong offering RevenueCat.)</summary>
        public static void BuyPackage(string offeringId, string packageId, Action<PurchaseResult> callback = null)
        {
            if (s_manager == null)
            {
                callback?.Invoke(PurchaseResult.Fail(PurchaseStatus.NotInitialized, null, packageId,
                    new IAPError(IAPErrorCode.NotInitialized, "Call GameIAP.Initialize first.")));
                return;
            }

            s_manager.Purchase.BuyPackage(offeringId, packageId, callback);
        }

        /// <summary>Restore purchases (put a Restore button in your shop on iOS). (Khôi phục giao dịch.)</summary>
        public static void Restore(Action<RestoreResult> callback = null)
        {
            if (s_manager == null)
            {
                callback?.Invoke(new RestoreResult(new IAPError(IAPErrorCode.NotInitialized, "Call GameIAP.Initialize first."), null, null));
                return;
            }

            s_manager.Purchase.Restore(callback);
        }

        public static Task<RestoreResult> RestoreAsync()
        {
            var tcs = new TaskCompletionSource<RestoreResult>();
            Restore(r => tcs.TrySetResult(r));
            return tcs.Task;
        }

        public static bool IsPurchasing => s_manager != null && s_manager.Purchase.IsPurchasing;

        // ------------------------------------------------------------------ products

        public static ProductInfo GetProduct(string productId)
        {
            return s_manager?.GetProductInfo(productId);
        }

        public static IReadOnlyList<ProductInfo> Products => s_manager != null ? s_manager.Products : new ProductInfo[0];

        /// <summary>Localized price, e.g. "$0.99" / "25.000 ₫"; fallback if not loaded. (Giá bản địa hoá.)</summary>
        public static string GetPrice(string productId, string fallback = "")
        {
            var info = GetProduct(productId);
            return info != null && !string.IsNullOrEmpty(info.PriceString) ? info.PriceString : fallback;
        }

        public static void GetOfferings(Action<IReadOnlyList<OfferingInfo>, IAPError> callback)
        {
            if (s_manager == null)
            {
                callback?.Invoke(new OfferingInfo[0], new IAPError(IAPErrorCode.NotInitialized, "Call GameIAP.Initialize first."));
                return;
            }

            s_manager.GetOfferings(callback);
        }

        // ------------------------------------------------------------------ entitlements (Quyền lợi)

        /// <summary>
        /// Entitlement id to return from your server (IEntitlementProvider) to give VIP without a purchase, e.g. an event gift.
        /// (Id quyền lợi server trả về để tặng VIP không cần mua, ví dụ quà sự kiện.)
        /// </summary>
        public const string VipEntitlementId = VipResolver.VipId;

        /// <summary>
        /// True while the player owns a product ticked "Is Vip" in the config: forever for Non-Consumable, while active for Subscription.
        /// (Đúng khi người chơi sở hữu sản phẩm được tick "Is Vip": vĩnh viễn với Non-Consumable, trong thời hạn với Subscription.)
        /// </summary>
        public static bool IsVip => s_manager != null && s_manager.Entitlements.IsVip;

        public static bool HasEntitlement(string entitlementId)
        {
            return s_manager != null && s_manager.Entitlements.IsActive(entitlementId);
        }

        public static EntitlementStatus GetEntitlement(string entitlementId)
        {
            return s_manager?.Entitlements.Get(entitlementId);
        }

        /// <summary>Force a refresh from RevenueCat (e.g. when the shop opens). (Làm mới từ RevenueCat.)</summary>
        public static void RefreshEntitlements(Action<bool> callback = null)
        {
            if (s_manager == null)
            {
                callback?.Invoke(false);
                return;
            }

            s_manager.RefreshCustomerInfo((ok, _) => callback?.Invoke(ok));
        }

        // ------------------------------------------------------------------ inventory (Kho đồ)

        public static long GetItem(string itemId)
        {
            return s_manager?.Inventory.Get(itemId) ?? 0;
        }

        public static bool HasItem(string itemId, long amount = 1)
        {
            return s_manager != null && s_manager.Inventory.Has(itemId, amount);
        }

        /// <summary>Timed reward still active, e.g. HasTimed("xp_x2"). (Phần thưởng có thời hạn còn hiệu lực.)</summary>
        public static bool HasTimed(string itemId)
        {
            return s_manager != null && s_manager.Inventory.HasTimed(itemId);
        }

        /// <summary>Time left of a timed reward, zero when expired. (Thời gian còn lại, 0 nếu hết hạn.)</summary>
        public static TimeSpan GetTimeLeft(string itemId)
        {
            return s_manager?.Inventory.GetTimeLeft(itemId) ?? TimeSpan.Zero;
        }

        /// <summary>Add time to a timed reward, e.g. from a quest. (Cộng thêm thời gian, ví dụ thưởng nhiệm vụ.)</summary>
        public static void AddTime(string itemId, TimeSpan duration)
        {
            s_manager?.Inventory.AddTime(itemId, duration);
        }

        public static void AddItem(string itemId, long amount)
        {
            s_manager?.Inventory.Add(itemId, amount);
        }

        public static bool TrySpendItem(string itemId, long amount)
        {
            return s_manager != null && s_manager.Inventory.TrySpend(itemId, amount);
        }

        /// <summary>Owns a non-consumable product (e.g. "remove_ads")? (Đã sở hữu sản phẩm vĩnh viễn?)</summary>
        public static bool OwnsProduct(string productId)
        {
            return s_manager != null && s_manager.Inventory.OwnsProduct(productId);
        }

        // ------------------------------------------------------------------ own server (Server riêng)
        // Register these in Awake (before auto-initialize runs) so purchases recovered at startup also go through them.
        // (Đăng ký trong Awake, trước khi tự khởi tạo, để giao dịch được trao lại lúc khởi động cũng đi qua chúng.)

        /// <summary>
        /// Storage used when GameIAP creates its manager, e.g. <c>new AsyncStorageAdapter(myCloud)</c>. Set before initialization.
        /// (Lưu trữ dùng khi GameIAP tạo manager. Đặt trước khi khởi tạo.)
        /// </summary>
        public static IIAPStorage CustomStorage { get; set; }

        /// <summary>
        /// Add your own validator (e.g. backend check). Can be called before initialization.
        /// (Thêm validator riêng, ví dụ kiểm tra từ server. Gọi được trước khi khởi tạo.)
        /// </summary>
        public static void AddValidator(IPurchaseValidator validator)
        {
            if (validator == null) throw new ArgumentNullException(nameof(validator));
            if (!s_validators.Contains(validator)) s_validators.Add(validator);
            s_manager?.Validation.AddValidator(validator);
        }

        public static void RemoveValidator(IPurchaseValidator validator)
        {
            s_validators.Remove(validator);
            s_manager?.Validation.RemoveValidator(validator);
        }

        /// <summary>
        /// Route purchased rewards to your own economy. Can be called before initialization; pass null to use the built-in inventory.
        /// (Chuyển phần thưởng sang hệ thống kinh tế riêng. Gọi được trước khi khởi tạo; truyền null để dùng kho có sẵn.)
        /// </summary>
        public static void SetRewardHandler(IRewardHandler handler)
        {
            s_rewardHandler = handler;
            if (s_manager != null) s_manager.Inventory.RewardHandler = handler;
        }

        /// <summary>
        /// Receives rewards of type Custom (Item Id + Data from the config), e.g. unlock a hero, open a popup, call your server.
        /// Call it in Awake. Custom rewards delivered before a handler is set are kept and handed over later, so none is lost.
        /// (Nhận phần thưởng loại Custom (Item Id + Data trong config), ví dụ mở khoá nhân vật, mở popup, gọi server.
        /// Gọi trong Awake. Phần thưởng đến trước khi có handler được giữ lại và giao sau, không bị mất.)
        /// <code>
        /// GameIAP.SetCustomRewardHandler(reward =&gt;
        /// {
        ///     if (reward.ItemId == "hero") HeroManager.Unlock(reward.Data);
        /// });
        /// </code>
        /// </summary>
        public static void SetCustomRewardHandler(Action<RewardGrant> handler)
        {
            s_customRewardHandler = handler;
            if (s_manager != null) s_manager.Inventory.CustomRewardHandler = handler;
        }

        /// <summary>
        /// Add an entitlement source such as your server (VIP from events, gifts...). Can be called before initialization.
        /// (Thêm nguồn quyền lợi như server của bạn. Gọi được trước khi khởi tạo.)
        /// </summary>
        public static void AddEntitlementProvider(IEntitlementProvider provider)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            if (!s_entitlementProviders.Contains(provider)) s_entitlementProviders.Add(provider);
            if (s_manager == null) return;
            s_manager.AddEntitlementProvider(provider);
            if (s_manager.IsInitialized) s_manager.RefreshExternalEntitlements(null);
        }

        public static void RemoveEntitlementProvider(IEntitlementProvider provider)
        {
            s_entitlementProviders.Remove(provider);
            s_manager?.RemoveEntitlementProvider(provider);
        }

        /// <summary>Paid purchases not delivered yet (e.g. server was down). (Giao dịch đã trả tiền nhưng chưa trao.)</summary>
        public static IReadOnlyList<PendingDelivery> PendingDeliveries =>
            s_manager != null ? s_manager.Purchase.GetPendingDeliveries() : new PendingDelivery[0];

        /// <summary>Try to deliver pending purchases again now. (Thử trao lại các giao dịch đang chờ.)</summary>
        public static void RetryPendingDeliveries(Action<IReadOnlyList<PurchaseResult>> callback = null)
        {
            if (s_manager == null)
            {
                callback?.Invoke(new PurchaseResult[0]);
                return;
            }

            s_manager.Purchase.RetryPendingDeliveries(callback);
        }

        private static void ApplyRegistrations(IAPManager manager)
        {
            foreach (var v in s_validators) manager.Validation.AddValidator(v);
            foreach (var p in s_entitlementProviders) manager.AddEntitlementProvider(p);
            if (s_rewardHandler != null) manager.Inventory.RewardHandler = s_rewardHandler;
            if (s_customRewardHandler != null) manager.Inventory.CustomRewardHandler = s_customRewardHandler;
        }

        // ------------------------------------------------------------------ user

        public static void LogIn(string appUserId, Action<bool> callback = null)
        {
            if (s_manager == null)
            {
                callback?.Invoke(false);
                return;
            }

            s_manager.LogIn(appUserId, (ok, _) => callback?.Invoke(ok));
        }

        public static void LogOut(Action<bool> callback = null)
        {
            if (s_manager == null)
            {
                callback?.Invoke(false);
                return;
            }

            s_manager.LogOut((ok, _) => callback?.Invoke(ok));
        }

        // ------------------------------------------------------------------ internals

        private static void Hook(IAPManager manager)
        {
            manager.Purchase.PurchaseCompleted += r => SafeInvoke(PurchaseCompleted, r);
            manager.Inventory.ItemChanged += (id, value) =>
            {
                try
                {
                    InventoryChanged?.Invoke(id, value);
                }
                catch (Exception e)
                {
                    IAPLog.Exception(e, "InventoryChanged");
                }
            };
            manager.Entitlements.Changed += list => SafeInvoke(EntitlementsChanged, list);
            manager.Entitlements.EntitlementChanged += (id, active) =>
            {
                if (id == VipResolver.VipId) SafeInvoke(VipChanged, active);
            };
            manager.ProductsUpdated += list => SafeInvoke(ProductsUpdated, list);
        }

        private static void SafeInvoke(Action action)
        {
            if (action == null) return;
            try
            {
                action();
            }
            catch (Exception e)
            {
                IAPLog.Exception(e, "GameIAP");
            }
        }

        private static void SafeInvoke<T>(Action<T> action, T arg)
        {
            if (action == null) return;
            try
            {
                action(arg);
            }
            catch (Exception e)
            {
                IAPLog.Exception(e, "GameIAP");
            }
        }
    }
}
