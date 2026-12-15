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

    /// <summary>
    /// An item given to the player when a product is purchased.
    /// (Vật phẩm trao cho người chơi khi mua sản phẩm.)
    /// </summary>
    [Serializable]
    public sealed class Reward
    {
        [Tooltip("Inventory item id, e.g. \"gem\", \"coin\", \"no_ads\". (Mã vật phẩm trong kho.)")]
        public string itemId;

        [Tooltip("Amount granted per purchase. (Số lượng trao mỗi lần mua.)")]
        public long amount = 1;

        public Reward()
        {
        }

        public Reward(string itemId, long amount)
        {
            this.itemId = itemId;
            this.amount = amount;
        }

        public override string ToString()
        {
            return itemId + " x" + amount;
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

        [Tooltip("App Store product id. Empty = same as Id. (Mã sản phẩm App Store, để trống = giống Id.)")]
        public string appleProductId;

        [Tooltip("Google Play product id. Empty = same as Id. (Mã sản phẩm Google Play, để trống = giống Id.)")]
        public string googleProductId;

        [Tooltip("Optional. RevenueCat entitlement unlocked by this product, e.g. \"no_ads\". Not needed for VIP: tick Is Vip instead. " +
                 "(Tuỳ chọn. Quyền lợi RevenueCat mà sản phẩm mở khoá. VIP không cần ô này, chỉ cần tick Is Vip.)")]
        public string entitlementId;

        [Tooltip("Items added to the inventory on purchase. (Vật phẩm cộng vào kho khi mua.)")]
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

        /// <summary>Store product id for the platform the game is running on. (Mã store cho nền tảng hiện tại.)</summary>
        public string StoreProductId
        {
            get
            {
#if UNITY_IOS || UNITY_VISIONOS || UNITY_TVOS || UNITY_STANDALONE_OSX
                return string.IsNullOrEmpty(appleProductId) ? id : appleProductId;
#elif UNITY_ANDROID
                return string.IsNullOrEmpty(googleProductId) ? id : googleProductId;
#else
                return id;
#endif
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
