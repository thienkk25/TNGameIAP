using System;

namespace TNGame.IAP
{
    /// <summary>
    /// Turns the products ticked <see cref="ProductDefinition.isVip"/> into one VIP entitlement, so VIP works
    /// without setting up an entitlement in RevenueCat. Lifetime wins, otherwise the latest expiration.
    /// (Gộp các sản phẩm được tick Is Vip thành một quyền lợi VIP, không cần tạo entitlement trên RevenueCat.
    /// Vĩnh viễn được ưu tiên, sau đó là ngày hết hạn xa nhất.)
    /// </summary>
    internal static class VipResolver
    {
        /// <summary>
        /// Reserved id under which the VIP status is cached, so it never mixes with your RevenueCat entitlements.
        /// (Id dành riêng để lưu trạng thái VIP, không lẫn với entitlement RevenueCat của bạn.)
        /// </summary>
        public const string VipId = "tngame.vip";

        public static bool HasVipProducts(IAPConfig config)
        {
            if (config?.products == null) return false;
            foreach (var p in config.products)
            {
                if (p != null && p.isVip && p.type != ProductType.Consumable) return true;
            }

            return false;
        }

        /// <summary>
        /// VIP status from the ticked products in a customer snapshot, or null when none was ever bought.
        /// (Trạng thái VIP từ các sản phẩm được tick, null nếu chưa từng mua.)
        /// </summary>
        public static EntitlementStatus Resolve(IAPConfig config, CustomerSnapshot customer, DateTime utcNow)
        {
            if (customer == null || !HasVipProducts(config)) return null;

            const string vipId = VipId;
            EntitlementStatus best = null;
            foreach (var p in config.products)
            {
                if (p == null || !p.isVip) continue;

                EntitlementStatus candidate = null;
                switch (p.type)
                {
                    case ProductType.NonConsumable:
                        if (customer.HasPurchased(p)) candidate = new EntitlementStatus(vipId, true, p.StoreProductId, null);
                        break;

                    case ProductType.Subscription:
                        candidate = FromSubscription(vipId, p, customer, utcNow);
                        break;
                }

                // The product's own entitlement (if any) also counts, e.g. attached in RevenueCat.
                // (Entitlement riêng của sản phẩm, nếu có, cũng được tính.)
                if (p.type != ProductType.Consumable && p.HasEntitlement)
                {
                    var own = customer.FindEntitlement(p.entitlementId);
                    if (own != null)
                        candidate = Pick(candidate, new EntitlementStatus(vipId, own.IsActive, own.ProductId, own.ExpirationDateUtc, own.WillRenew,
                            own.LatestPurchaseDateUtc, own.IsSandbox, own.Store, own.PeriodType), utcNow);
                }

                best = Pick(best, candidate, utcNow);
            }

            return best;
        }

        private static EntitlementStatus FromSubscription(string vipId, ProductDefinition p, CustomerSnapshot customer, DateTime utcNow)
        {
            DateTime? latest = null;
            string storeId = null;
            foreach (var kv in customer.SubscriptionExpirations)
            {
                if (!kv.Value.HasValue || !p.MatchesStoreId(kv.Key)) continue;
                if (latest == null || kv.Value.Value > latest.Value)
                {
                    latest = kv.Value;
                    storeId = kv.Key;
                }
            }

            if (latest.HasValue) return new EntitlementStatus(vipId, latest.Value > utcNow, storeId, latest);

            // Store gave no expiration: trust "active" for a day, then ask again. (Store không trả ngày hết hạn: tin "đang hoạt động" trong 1 ngày.)
            if (customer.HasActiveSubscription(p))
                return new EntitlementStatus(vipId, true, p.StoreProductId, customer.RequestDateUtc.AddDays(1));

            return null;
        }

        private static EntitlementStatus Pick(EntitlementStatus a, EntitlementStatus b, DateTime utcNow)
        {
            if (a == null) return b;
            if (b == null) return a;
            var aActive = a.IsActiveAt(utcNow);
            var bActive = b.IsActiveAt(utcNow);
            if (aActive != bActive) return aActive ? a : b;
            if (a.IsLifetime != b.IsLifetime) return a.IsLifetime ? a : b;
            return (b.ExpirationDateUtc ?? DateTime.MinValue) > (a.ExpirationDateUtc ?? DateTime.MinValue) ? b : a;
        }
    }
}
