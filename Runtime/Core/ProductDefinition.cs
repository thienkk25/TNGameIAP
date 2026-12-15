using System;
using System.Collections.Generic;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>Kind of store product. (Loại sản phẩm trên store.)</summary>
    public enum ProductType
    {
        /// <summary>Can be bought many times, e.g. 100 gems. (Mua nhiều lần, ví dụ 100 kim cương.)</summary>
        Consumable = 0,

        /// <summary>Bought once and owned forever, e.g. Remove Ads. (Mua một lần, sở hữu vĩnh viễn, ví dụ Gỡ quảng cáo.)</summary>
        NonConsumable = 1,

        /// <summary>Auto-renewing subscription, e.g. VIP monthly. (Gói đăng ký tự gia hạn, ví dụ VIP tháng.)</summary>
        Subscription = 2
    }

    /// <summary>Which stores sell a product. (Store nào bán sản phẩm.)</summary>
    public enum ProductPlatforms
    {
        /// <summary>App Store and Google Play. (Cả App Store và Google Play.)</summary>
        All = 0,

        /// <summary>Only App Store builds: iOS, iPadOS, tvOS, macOS, visionOS. (Chỉ bản build Apple.)</summary>
        AppleOnly = 1,

        /// <summary>Only Android builds: Google Play (and Amazon). (Chỉ bản build Android.)</summary>
        GoogleOnly = 2
    }

    /// <summary>Store family of the current build. (Nhóm store của bản build hiện tại.)</summary>
    internal enum StoreFamily
    {
        /// <summary>Windows / Linux / WebGL: no platform filter. (Không lọc theo nền tảng.)</summary>
        Other = 0,
        Apple = 1,
        Google = 2
    }

    /// <summary>What a reward does when the product is bought. (Phần thưởng làm gì khi mua sản phẩm.)</summary>
    public enum RewardType
    {
        /// <summary>Adds Amount to the item balance, e.g. 100 gems. (Cộng dồn số lượng, ví dụ 100 kim cương.)</summary>
        Item = 0,

        /// <summary>Unlocks the item forever (balance 1), never stacks, e.g. a skin. (Mở khoá vĩnh viễn, không cộng dồn, ví dụ skin.)</summary>
        Unlock = 1,

        /// <summary>Active for a duration, buying again extends it, e.g. 2x XP 24h. (Có thời hạn, mua tiếp thì cộng thêm thời gian.)</summary>
        Timed = 2,

        /// <summary>Calls your code (GameIAP.SetCustomRewardHandler) with Item Id and Data. (Gọi code của bạn kèm Id và Data.)</summary>
        Custom = 3
    }

    /// <summary>
    /// What the player gets when a product is purchased. Optional: a product can have no reward
    /// (e.g. VIP or entitlement only), one, or many (a bundle).
    /// (Thứ người chơi nhận khi mua. Tuỳ chọn: sản phẩm có thể không có, có một, hoặc nhiều phần thưởng.)
    /// <code>
    /// Reward.Item("gem", 100)                        // +100 gem
    /// Reward.Unlock("skin_dragon")                   // unlock forever (mở khoá vĩnh viễn)
    /// Reward.Timed("xp_x2", TimeSpan.FromHours(24))  // active 24h (có hiệu lực 24 giờ)
    /// Reward.Custom("hero", "hero_02")               // your code decides (code của bạn tự xử lý)
    /// </code>
    /// </summary>
    [Serializable]
    public sealed class Reward
    {
        [Tooltip("Item: add amount. Unlock: own forever. Timed: active for a duration. Custom: call your code. " +
                 "(Item: cộng dồn. Unlock: mở khoá vĩnh viễn. Timed: có thời hạn. Custom: gọi code của bạn.)")]
        public RewardType type = RewardType.Item;

        [Tooltip("Item / reward id, e.g. \"gem\", \"skin_dragon\", \"xp_x2\". (Mã vật phẩm / phần thưởng.)")]
        public string itemId;

        [Tooltip("Item: amount added per purchase. (Số lượng cộng mỗi lần mua.)")]
        public long amount = 1;

        [Tooltip("Timed: minutes added per purchase (1440 = 1 day). (Số phút cộng thêm mỗi lần mua, 1440 = 1 ngày.)")]
        public long durationMinutes = 1440;

        [Tooltip("Custom: any text passed to your handler, e.g. a hero id or JSON. (Dữ liệu tuỳ ý gửi cho handler của bạn.)")]
        public string data;

        public Reward()
        {
        }

        /// <summary>Item reward, same as <see cref="Item"/>. (Phần thưởng cộng dồn.)</summary>
        public Reward(string itemId, long amount)
        {
            this.itemId = itemId;
            this.amount = amount;
        }

        public static Reward Item(string itemId, long amount) => new Reward(itemId, amount);

        public static Reward Unlock(string itemId) => new Reward { type = RewardType.Unlock, itemId = itemId, amount = 1 };

        public static Reward Timed(string itemId, TimeSpan duration) =>
            new Reward { type = RewardType.Timed, itemId = itemId, durationMinutes = (long)Math.Ceiling(duration.TotalMinutes) };

        public static Reward Custom(string rewardId, string data = null) => new Reward { type = RewardType.Custom, itemId = rewardId, data = data };

        public TimeSpan Duration => TimeSpan.FromMinutes(Math.Max(0, durationMinutes));

        internal bool IsValid
        {
            get
            {
                if (string.IsNullOrEmpty(itemId)) return false;
                switch (type)
                {
                    case RewardType.Item: return amount > 0;
                    case RewardType.Timed: return durationMinutes > 0;
                    default: return true;
                }
            }
        }

        internal Reward Clone()
        {
            return new Reward { type = type, itemId = itemId, amount = amount, durationMinutes = durationMinutes, data = data };
        }

        public override string ToString()
        {
            switch (type)
            {
                case RewardType.Unlock: return "unlock " + itemId;
                case RewardType.Timed: return itemId + " +" + FormatDuration(Duration);
                case RewardType.Custom: return "custom " + itemId + (string.IsNullOrEmpty(data) ? string.Empty : " (" + data + ")");
                default: return itemId + " x" + amount;
            }
        }

        internal static string FormatDuration(TimeSpan d)
        {
            if (d.TotalMinutes < 60) return (int)d.TotalMinutes + "m";
            if (d.TotalHours < 24) return d.Minutes == 0 ? (int)d.TotalHours + "h" : (int)d.TotalHours + "h" + d.Minutes + "m";
            return d.Hours == 0 ? (int)d.TotalDays + "d" : (int)d.TotalDays + "d" + d.Hours + "h";
        }
    }

    /// <summary>
    /// One product sold in the game. The <see cref="id"/> is what your game code uses;
    /// store ids default to the same value and can be overridden per platform.
    /// (Một sản phẩm bán trong game. <see cref="id"/> là mã game dùng; mã store mặc định giống id
    /// và có thể ghi đè theo từng nền tảng.)
    /// </summary>
    [Serializable]
    public sealed class ProductDefinition
    {
        [Tooltip("Id used by game code: GameIAP.Buy(id). (Mã dùng trong code game.)")]
        public string id;

        public ProductType type = ProductType.Consumable;

        [Tooltip("Buying this product makes GameIAP.IsVip true: forever for Non-Consumable, while active for Subscription. Not for Consumable. " +
                 "(Mua sản phẩm này thì GameIAP.IsVip = true: vĩnh viễn với Non-Consumable, trong thời hạn với Subscription.)")]
        public bool isVip;

        [Tooltip("Which stores sell this product. On the other platform it is not loaded, GetProduct returns null and Buy fails. " +
                 "In the Editor this follows the active build target. " +
                 "(Store nào bán gói này. Ở nền tảng còn lại gói không được tải, GetProduct trả về null và Buy báo lỗi. " +
                 "Trong Editor theo build target đang chọn.)")]
        public ProductPlatforms platforms = ProductPlatforms.All;

        [Tooltip("App Store product id. Empty = same as Id. (Mã sản phẩm App Store, để trống = giống Id.)")]
        public string appleProductId;

        [Tooltip("Google Play product id. Empty = same as Id. (Mã sản phẩm Google Play, để trống = giống Id.)")]
        public string googleProductId;

        [Tooltip("Optional. RevenueCat entitlement unlocked by this product, e.g. \"no_ads\". Not needed for VIP: tick Is Vip instead. " +
                 "(Tuỳ chọn. Quyền lợi RevenueCat mà sản phẩm mở khoá. VIP không cần ô này, chỉ cần tick Is Vip.)")]
        public string entitlementId;

        [Tooltip("Optional. What the player gets per purchase: items, unlocks, timed boosts or custom rewards. " +
                 "(Tuỳ chọn. Người chơi nhận gì mỗi lần mua: vật phẩm, mở khoá, có thời hạn hoặc tuỳ chỉnh.)")]
        public List<Reward> rewards = new List<Reward>();

        [Tooltip("Price label shown by the Mock store in the Editor. (Giá hiển thị khi dùng Mock store.)")]
        public string mockPrice = "$0.99";

        public ProductDefinition()
        {
        }

        public ProductDefinition(string id, ProductType type, string entitlementId = null, params Reward[] rewards)
        {
            this.id = id;
            this.type = type;
            this.entitlementId = entitlementId;
            this.rewards = rewards != null ? new List<Reward>(rewards) : new List<Reward>();
        }

        public bool HasEntitlement => !string.IsNullOrEmpty(entitlementId);

        /// <summary>
        /// True when this build's store sells the product (see <see cref="platforms"/>).
        /// (Đúng khi store của bản build này bán sản phẩm.)
        /// </summary>
        public bool IsAvailable => IsAvailableOn(CurrentStore);

        /// <summary>Tests can pretend to be another platform. (Test có thể giả lập nền tảng khác.)</summary>
        internal static StoreFamily? StoreOverride;

        internal static StoreFamily CurrentStore
        {
            get
            {
                if (StoreOverride.HasValue) return StoreOverride.Value;
#if UNITY_IOS || UNITY_VISIONOS || UNITY_TVOS || UNITY_STANDALONE_OSX
                return StoreFamily.Apple;
#elif UNITY_ANDROID
                return StoreFamily.Google;
#else
                return StoreFamily.Other;
#endif
            }
        }

        internal bool IsAvailableOn(StoreFamily store)
        {
            switch (platforms)
            {
                case ProductPlatforms.AppleOnly: return store != StoreFamily.Google;
                case ProductPlatforms.GoogleOnly: return store != StoreFamily.Apple;
                default: return true;
            }
        }

        /// <summary>"Apple only" / "Google only" / "all platforms". (Tên nền tảng để ghi log.)</summary>
        internal string PlatformsLabel =>
            platforms == ProductPlatforms.AppleOnly ? "Apple only" : platforms == ProductPlatforms.GoogleOnly ? "Google only" : "all platforms";

        /// <summary>Store product id for the platform the game is running on. (Mã store cho nền tảng hiện tại.)</summary>
        public string StoreProductId
        {
            get
            {
                switch (CurrentStore)
                {
                    case StoreFamily.Apple: return string.IsNullOrEmpty(appleProductId) ? id : appleProductId;
                    case StoreFamily.Google: return string.IsNullOrEmpty(googleProductId) ? id : googleProductId;
                    default: return id;
                }
            }
        }

        /// <summary>
        /// True when a store product id (from App Store, Google Play or RevenueCat) belongs to this product.
        /// Google subscriptions are reported as "productId:basePlanId", so the base plan suffix is ignored.
        /// (Đúng khi mã store thuộc sản phẩm này. Gói đăng ký Google có dạng "productId:basePlanId".)
        /// </summary>
        public bool MatchesStoreId(string storeProductId)
        {
            if (string.IsNullOrEmpty(storeProductId)) return false;
            var normalized = NormalizeStoreId(storeProductId);
            return Same(normalized, id)
                   || Same(normalized, appleProductId)
                   || Same(normalized, googleProductId)
                   || Same(storeProductId, id)
                   || Same(storeProductId, appleProductId)
                   || Same(storeProductId, googleProductId);
        }

        internal static string NormalizeStoreId(string storeProductId)
        {
            if (string.IsNullOrEmpty(storeProductId)) return storeProductId;
            var colon = storeProductId.IndexOf(':');
            return colon > 0 ? storeProductId.Substring(0, colon) : storeProductId;
        }

        private static bool Same(string a, string b)
        {
            return !string.IsNullOrEmpty(b) && string.Equals(a, b, StringComparison.Ordinal);
        }

        public override string ToString()
        {
            return id + " (" + type + ")";
        }
    }
}
