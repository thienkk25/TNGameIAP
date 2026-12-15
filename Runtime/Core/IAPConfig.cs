using System;
using System.Collections.Generic;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>Which store backend to use. (Chọn backend store.)</summary>
    public enum StoreMode
    {
        /// <summary>Editor = Mock, device = RevenueCat. (Editor dùng Mock, thiết bị dùng RevenueCat.)</summary>
        Auto = 0,

        /// <summary>Always RevenueCat (requires the RevenueCat Unity SDK). (Luôn dùng RevenueCat.)</summary>
        RevenueCat = 1,

        /// <summary>Always the fake Mock store. Refused in release builds. (Luôn dùng store giả, bị chặn ở bản release.)</summary>
        Mock = 2
    }

    /// <summary>What the Mock store answers when you buy. (Kết quả Mock store trả về khi mua.)</summary>
    public enum MockOutcome
    {
        Success = 0,
        Cancelled = 1,
        Failed = 2,
        Pending = 3,
        NetworkError = 4
    }

    /// <summary>Settings for the Editor Mock store. (Cài đặt cho Mock store trong Editor.)</summary>
    [Serializable]
    public sealed class MockSettings
    {
        [Tooltip("Result of every mock purchase. (Kết quả của mọi lần mua giả lập.)")]
        public MockOutcome outcome = MockOutcome.Success;

        [Tooltip("Fake network delay in seconds. (Độ trễ mạng giả lập, giây.)")]
        [Min(0f)] public float responseDelaySeconds = 0.5f;

        [Tooltip("How long a mock subscription stays active, in minutes. (Thời hạn gói đăng ký giả lập, phút.)")]
        [Min(1)] public int subscriptionDurationMinutes = 60 * 24 * 30;

        [Tooltip("Keep mock purchases between play sessions. (Giữ giao dịch giả lập giữa các lần chạy.)")]
        public bool persistPurchases = true;
    }

    /// <summary>
    /// The single configuration asset of TNGame.IAP. Create it with
    /// <c>Tools ▸ TNGame IAP ▸ Settings</c>; it lives at <c>Assets/Resources/TNGameIAPConfig.asset</c>.
    /// You can also build one from code with <see cref="Create"/> and the fluent <c>With*/Add*</c> methods.
    /// (Asset cấu hình duy nhất. Tạo bằng menu Tools ▸ TNGame IAP ▸ Settings, hoặc dựng bằng code.)
    /// </summary>
    [CreateAssetMenu(fileName = "TNGameIAPConfig", menuName = "TNGame/IAP Config", order = 0)]
    public sealed class IAPConfig : ScriptableObject
    {
        /// <summary>Path used with Resources.Load. (Đường dẫn cho Resources.Load.)</summary>
        public const string ResourcesPath = "TNGameIAPConfig";

        [Header("RevenueCat API keys (Khoá API RevenueCat)")]
        [Tooltip("Public Apple API key, starts with appl_. (Khoá public Apple, bắt đầu bằng appl_.)")]
        public string appleApiKey;

        [Tooltip("Public Google API key, starts with goog_. (Khoá public Google, bắt đầu bằng goog_.)")]
        public string googleApiKey;

        [Tooltip("Public Amazon API key (only when Use Amazon is on). (Khoá Amazon, chỉ khi bật Use Amazon.)")]
        public string amazonApiKey;

        [Tooltip("Build for Amazon Appstore instead of Google Play. (Build cho Amazon Appstore thay vì Google Play.)")]
        public bool useAmazon;

        [Header("General (Chung)")]
        [Tooltip("Initialize automatically after the first scene loads. (Tự khởi tạo sau khi scene đầu tiên load.)")]
        public bool autoInitialize = true;

        public StoreMode storeMode = StoreMode.Auto;

        public IAPLogLevel logLevel = IAPLogLevel.Warning;

        [Header("Validation (Xác minh)")]
        [Tooltip("Ask RevenueCat to verify server response signatures (Informational mode). (Bật xác minh chữ ký phản hồi từ RevenueCat.)")]
        public bool enableSignatureVerification = true;

        [Tooltip("Reject purchases whose RevenueCat signature verification FAILED. (Từ chối giao dịch có chữ ký xác minh thất bại.)")]
        public bool rejectFailedVerification = true;

        [Tooltip("Max seconds to wait for custom validators. (Thời gian chờ tối đa cho validator tuỳ chỉnh.)")]
        [Min(1f)] public float validationTimeoutSeconds = 15f;

        [Tooltip("Grant consumables that were paid but never delivered (e.g. app crashed). (Trao lại vật phẩm đã trả tiền nhưng chưa được trao, ví dụ do crash.)")]
        public bool recoverUnprocessedTransactions = true;

        [Header("Own server (Server riêng)")]
        [Tooltip("Rewards are granted by YOUR server. A validator must return ValidationResult.GrantedOnServer(...); the client never adds rewards itself. (Server CỦA BẠN trao thưởng; client không tự cộng.)")]
        public bool serverAuthoritative;

        [Tooltip("When the app returns to the foreground, retry purchases that are paid but not delivered (e.g. server was down). (Khi app quay lại, thử trao lại giao dịch chưa trao.)")]
        public bool retryOnAppResume = true;

        [Header("Mock store (Store giả lập)")]
        public MockSettings mock = new MockSettings();

        [Header("Products (Sản phẩm)")]
        public List<ProductDefinition> products = new List<ProductDefinition>();

        // ------------------------------------------------------------------ lookups

        /// <summary>Find a product by game id (or by store id as fallback). (Tìm sản phẩm theo id game hoặc id store.)</summary>
        public ProductDefinition FindProduct(string productId)
        {
            if (string.IsNullOrEmpty(productId) || products == null) return null;
            for (var i = 0; i < products.Count; i++)
            {
                var p = products[i];
                if (p != null && string.Equals(p.id, productId, StringComparison.Ordinal)) return p;
            }

            return FindByStoreId(productId);
        }

        /// <summary>Find a product by a store / RevenueCat product id. (Tìm sản phẩm theo id store.)</summary>
        public ProductDefinition FindByStoreId(string storeProductId)
        {
            if (string.IsNullOrEmpty(storeProductId) || products == null) return null;
            for (var i = 0; i < products.Count; i++)
            {
                var p = products[i];
                if (p != null && p.MatchesStoreId(storeProductId)) return p;
            }

            return null;
        }

        /// <summary>Products that unlock the given entitlement. (Các sản phẩm mở khoá quyền lợi này.)</summary>
        public List<ProductDefinition> FindByEntitlement(string entitlementId)
        {
            var result = new List<ProductDefinition>();
            if (string.IsNullOrEmpty(entitlementId) || products == null) return result;
            foreach (var p in products)
            {
                if (p != null && string.Equals(p.entitlementId, entitlementId, StringComparison.Ordinal)) result.Add(p);
            }

            return result;
        }

        /// <summary>RevenueCat API key for the current platform. (Khoá API cho nền tảng hiện tại.)</summary>
        public string GetApiKeyForCurrentPlatform()
        {
#if UNITY_IOS || UNITY_VISIONOS || UNITY_TVOS || UNITY_STANDALONE_OSX
            return appleApiKey;
#elif UNITY_ANDROID
            return useAmazon ? amazonApiKey : googleApiKey;
#else
            return Application.platform == RuntimePlatform.IPhonePlayer ? appleApiKey : googleApiKey;
#endif
        }

        /// <summary>
        /// Returns a list of configuration problems (empty when everything is fine).
        /// (Trả về danh sách lỗi cấu hình, rỗng nếu mọi thứ ổn.)
        /// </summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            var ids = new HashSet<string>();
            if (products == null) products = new List<ProductDefinition>();

            for (var i = 0; i < products.Count; i++)
            {
                var p = products[i];
                if (p == null)
                {
                    problems.Add("Product #" + i + " is empty.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(p.id))
                {
                    problems.Add("Product #" + i + " has no id.");
                    continue;
                }

                if (!ids.Add(p.id)) problems.Add("Duplicate product id \"" + p.id + "\".");

                if (p.id.Trim() != p.id) problems.Add("Product id \"" + p.id + "\" has leading/trailing spaces.");

                var hasRewards = p.rewards != null && p.rewards.Count > 0;
                switch (p.type)
                {
                    case ProductType.Consumable:
                        if (p.isVip)
                            problems.Add("Consumable \"" + p.id + "\" cannot be VIP (it is used up): untick Is Vip, or change Type to " +
                                         "Non Consumable / Subscription. (Gói tiêu hao không làm VIP được: bỏ tick Is Vip hoặc đổi Type.)");
                        if (p.HasEntitlement)
                            problems.Add("Consumable \"" + p.id + "\" does not use Entitlement Id: clear it, what the player gets goes in Rewards. " +
                                         "(Gói tiêu hao không dùng Entitlement Id: xoá trống ô này, thứ người chơi nhận nằm ở Rewards.)");
                        if (!hasRewards)
                            problems.Add("Consumable \"" + p.id + "\" gives nothing: add a reward, e.g. Item gem x100. " +
                                         "(Gói tiêu hao chưa có phần thưởng: thêm Rewards, ví dụ Item gem x100.)");
                        break;

                    case ProductType.NonConsumable:
                        if (!hasRewards && !p.HasEntitlement && !p.isVip)
                            problems.Add("Non-Consumable \"" + p.id + "\" gives nothing: add a reward (e.g. Unlock), tick Is Vip or set an Entitlement Id. " +
                                         "(Gói vĩnh viễn chưa trao gì: thêm Rewards, tick Is Vip hoặc đặt Entitlement Id.)");
                        break;

                    case ProductType.Subscription:
                        if (!p.HasEntitlement && !p.isVip)
                            problems.Add("Subscription \"" + p.id + "\" gives nothing: tick Is Vip or set an Entitlement Id. " +
                                         "(Gói đăng ký chưa trao gì: tick Is Vip hoặc đặt Entitlement Id.)");
                        break;
                }

                if (p.rewards != null)
                {
                    foreach (var r in p.rewards)
                    {
                        if (r == null || string.IsNullOrWhiteSpace(r.itemId))
                            problems.Add("Product \"" + p.id + "\" has a reward without item id.");
                        else if (r.type == RewardType.Item && r.amount <= 0)
                            problems.Add("Product \"" + p.id + "\" reward \"" + r.itemId + "\" must have amount > 0.");
                        else if (r.type == RewardType.Timed && r.durationMinutes <= 0)
                            problems.Add("Product \"" + p.id + "\" timed reward \"" + r.itemId + "\" must have a duration > 0.");
                    }
                }
            }

            if (storeMode != StoreMode.Mock)
            {
                if (string.IsNullOrWhiteSpace(appleApiKey) && string.IsNullOrWhiteSpace(googleApiKey) && string.IsNullOrWhiteSpace(amazonApiKey))
                    problems.Add("No RevenueCat API key set (Apple / Google).");
                if (!string.IsNullOrEmpty(appleApiKey) && !appleApiKey.StartsWith("appl_", StringComparison.Ordinal))
                    problems.Add("Apple API key should start with \"appl_\" (use the PUBLIC SDK key, not the secret key).");
                if (!string.IsNullOrEmpty(googleApiKey) && !googleApiKey.StartsWith("goog_", StringComparison.Ordinal))
                    problems.Add("Google API key should start with \"goog_\" (use the PUBLIC SDK key, not the secret key).");
            }

            return problems;
        }

        // ------------------------------------------------------------------ fluent builder (cấu hình bằng code)

        /// <summary>
        /// Create an in-memory config from code (auto-initialize disabled; call GameIAP.Initialize(config)).
        /// (Tạo config bằng code, sau đó gọi GameIAP.Initialize(config).)
        /// </summary>
        public static IAPConfig Create()
        {
            var config = CreateInstance<IAPConfig>();
            config.name = "TNGameIAPConfig (runtime)";
            config.autoInitialize = false;
            return config;
        }

        public IAPConfig WithApiKeys(string apple, string google)
        {
            appleApiKey = apple;
            googleApiKey = google;
            return this;
        }

        public IAPConfig WithAmazon(string amazonKey)
        {
            amazonApiKey = amazonKey;
            useAmazon = true;
            return this;
        }

        public IAPConfig WithStoreMode(StoreMode mode)
        {
            storeMode = mode;
            return this;
        }

        public IAPConfig WithLogLevel(IAPLogLevel level)
        {
            logLevel = level;
            return this;
        }

        /// <summary>Rewards are granted by your server (see ValidationResult.GrantedOnServer). (Server của bạn trao thưởng.)</summary>
        public IAPConfig WithServerAuthoritative(bool enabled = true)
        {
            serverAuthoritative = enabled;
            return this;
        }

        public IAPConfig WithMock(MockOutcome outcome, float delaySeconds = 0.5f, bool persist = true)
        {
            mock.outcome = outcome;
            mock.responseDelaySeconds = delaySeconds;
            mock.persistPurchases = persist;
            return this;
        }

        public IAPConfig AddProduct(ProductDefinition product)
        {
            if (product == null) throw new ArgumentNullException(nameof(product));
            products.Add(product);
            return this;
        }

        /// <summary>e.g. AddConsumable("gems_100", new Reward("gem", 100))</summary>
        public IAPConfig AddConsumable(string id, params Reward[] rewards)
        {
            return AddProduct(new ProductDefinition(id, ProductType.Consumable, null, rewards));
        }

        /// <summary>e.g. AddNonConsumable("remove_ads", "no_ads", new Reward("no_ads", 1))</summary>
        public IAPConfig AddNonConsumable(string id, string entitlementId = null, params Reward[] rewards)
        {
            return AddProduct(new ProductDefinition(id, ProductType.NonConsumable, entitlementId, rewards));
        }

        /// <summary>e.g. AddSubscription("season_pass", "season_pass")</summary>
        public IAPConfig AddSubscription(string id, string entitlementId, params Reward[] rewards)
        {
            return AddProduct(new ProductDefinition(id, ProductType.Subscription, entitlementId, rewards));
        }

        /// <summary>
        /// Sell a product on one platform only, e.g. AddConsumable("ios_pack", ...).SetPlatforms("ios_pack", ProductPlatforms.AppleOnly).
        /// (Chỉ bán sản phẩm trên một nền tảng.)
        /// </summary>
        public IAPConfig SetPlatforms(string productId, ProductPlatforms platforms)
        {
            var product = FindProduct(productId);
            if (product == null) throw new ArgumentException("Product '" + productId + "' is not in IAPConfig.", nameof(productId));
            product.platforms = platforms;
            return this;
        }

        /// <summary>VIP while the subscription is active, e.g. AddVipSubscription("vip_monthly"). (VIP trong thời hạn gói.)</summary>
        public IAPConfig AddVipSubscription(string id, params Reward[] rewards)
        {
            return AddProduct(new ProductDefinition(id, ProductType.Subscription, null, rewards) { isVip = true });
        }

        /// <summary>VIP forever after one purchase, e.g. AddVipLifetime("vip_lifetime"). (VIP vĩnh viễn sau một lần mua.)</summary>
        public IAPConfig AddVipLifetime(string id, params Reward[] rewards)
        {
            return AddProduct(new ProductDefinition(id, ProductType.NonConsumable, null, rewards) { isVip = true });
        }
    }
}
