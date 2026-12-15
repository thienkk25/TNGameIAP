using System;
using System.Collections.Generic;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>Error categories, independent of the store SDK. (Nhóm lỗi, không phụ thuộc SDK store.)</summary>
    public enum IAPErrorCode
    {
        None = 0,
        Unknown,
        NotInitialized,
        Configuration,
        StoreUnavailable,
        ProductNotFound,
        ProductUnavailable,
        Cancelled,
        PaymentPending,
        PaymentFailed,
        AlreadyOwned,
        NetworkError,
        ValidationFailed,
        InProgress,
        NotAllowed
    }

    /// <summary>An error from TNGame.IAP or the underlying store. (Lỗi từ TNGame.IAP hoặc store.)</summary>
    public sealed class IAPError
    {
        public IAPErrorCode Code { get; }
        public string Message { get; }

        /// <summary>Native error code from RevenueCat (0 when not applicable). (Mã lỗi gốc từ RevenueCat.)</summary>
        public int NativeCode { get; }

        /// <summary>Extra native information, e.g. RevenueCat underlying message. (Thông tin gốc bổ sung.)</summary>
        public string NativeMessage { get; }

        public IAPError(IAPErrorCode code, string message, int nativeCode = 0, string nativeMessage = null)
        {
            Code = code;
            Message = message ?? code.ToString();
            NativeCode = nativeCode;
            NativeMessage = nativeMessage;
        }

        public override string ToString()
        {
            var s = Code + ": " + Message;
            if (NativeCode != 0) s += " (native " + NativeCode + ")";
            if (!string.IsNullOrEmpty(NativeMessage)) s += " - " + NativeMessage;
            return s;
        }
    }

    /// <summary>Final status of a purchase. (Trạng thái cuối cùng của giao dịch.)</summary>
    public enum PurchaseStatus
    {
        /// <summary>Paid, validated and rewards granted. (Đã thanh toán, xác minh và trao thưởng.)</summary>
        Success = 0,

        /// <summary>The player closed the payment sheet. (Người chơi huỷ.)</summary>
        Cancelled,

        /// <summary>Store or network error. (Lỗi store hoặc mạng.)</summary>
        Failed,

        /// <summary>Waiting for payment (e.g. Ask to Buy, cash). Rewards come later automatically. (Chờ thanh toán, thưởng sẽ tự trao sau.)</summary>
        Pending,

        /// <summary>Non-consumable or subscription already owned. (Đã sở hữu.)</summary>
        AlreadyOwned,

        /// <summary>Payment went through but validation rejected it, nothing granted. (Thanh toán xong nhưng xác minh từ chối.)</summary>
        ValidationFailed,

        NotInitialized,
        ProductNotFound,

        /// <summary>Another purchase is still running. (Đang có giao dịch khác chạy.)</summary>
        PurchaseInProgress
    }

    /// <summary>Where a granted transaction came from. (Nguồn gốc giao dịch được trao.)</summary>
    public enum PurchaseSource
    {
        /// <summary>A purchase the player just made. (Giao dịch vừa mua.)</summary>
        Purchase = 0,

        /// <summary>Restore Purchases / reinstall. (Khôi phục giao dịch.)</summary>
        Restore = 1,

        /// <summary>Paid earlier but not delivered (crash, pending payment approved). (Đã trả trước đó nhưng chưa trao.)</summary>
        Recovered = 2
    }

    /// <summary>Result of <c>GameIAP.Buy</c>. (Kết quả của GameIAP.Buy.)</summary>
    public sealed class PurchaseResult
    {
        private static readonly IReadOnlyList<Reward> NoRewards = new Reward[0];

        public PurchaseStatus Status { get; }
        public PurchaseSource Source { get; }

        /// <summary>Product definition from the config (may be null for unknown store products). (Định nghĩa sản phẩm.)</summary>
        public ProductDefinition Product { get; }

        /// <summary>Game product id. (Mã sản phẩm trong game.)</summary>
        public string ProductId { get; }

        public string StoreProductId { get; }
        public string TransactionId { get; }

        /// <summary>Rewards added to the inventory by this purchase. (Vật phẩm đã cộng vào kho.)</summary>
        public IReadOnlyList<Reward> GrantedRewards { get; }

        public IAPError Error { get; }

        /// <summary>
        /// True when your server granted the rewards (server-authoritative mode); the local inventory only mirrors
        /// balances returned by the server. (Đúng khi server của bạn đã trao thưởng; kho local chỉ phản chiếu số dư server trả về.)
        /// </summary>
        public bool GrantedByServer { get; }

        public bool IsSuccess => Status == PurchaseStatus.Success;
        public bool IsCancelled => Status == PurchaseStatus.Cancelled;

        internal PurchaseResult(PurchaseStatus status, ProductDefinition product, string productId, string storeProductId,
            string transactionId, IReadOnlyList<Reward> rewards, IAPError error, PurchaseSource source, bool grantedByServer = false)
        {
            GrantedByServer = grantedByServer;
            Status = status;
            Product = product;
            ProductId = product != null ? product.id : productId;
            StoreProductId = storeProductId;
            TransactionId = transactionId;
            GrantedRewards = rewards ?? NoRewards;
            Error = error;
            Source = source;
        }

        internal static PurchaseResult Fail(PurchaseStatus status, ProductDefinition product, string productId, IAPError error,
            string storeProductId = null, string transactionId = null, PurchaseSource source = PurchaseSource.Purchase)
        {
            return new PurchaseResult(status, product, productId, storeProductId, transactionId, null, error, source);
        }

        public override string ToString()
        {
            var s = "Purchase " + ProductId + ": " + Status;
            if (GrantedRewards.Count > 0) s += " [" + string.Join(", ", GrantedRewards) + "]";
            if (Error != null) s += " (" + Error + ")";
            return s;
        }
    }

    /// <summary>
    /// A paid transaction the store knows about that has not been delivered on this device yet
    /// (e.g. your server was down). (Giao dịch đã trả tiền mà store biết nhưng máy chưa trao, ví dụ server của bạn đang lỗi.)
    /// </summary>
    public sealed class PendingDelivery
    {
        public ProductDefinition Product { get; }
        public string StoreProductId { get; }

        /// <summary>Null for non-consumables (keyed by product). (Null với sản phẩm vĩnh viễn.)</summary>
        public string TransactionId { get; }

        public DateTime? PurchaseDateUtc { get; }

        public PendingDelivery(ProductDefinition product, string storeProductId, string transactionId, DateTime? purchaseDateUtc)
        {
            Product = product;
            StoreProductId = storeProductId;
            TransactionId = transactionId;
            PurchaseDateUtc = purchaseDateUtc;
        }

        public override string ToString()
        {
            return Product.id + (TransactionId != null ? " tx " + TransactionId : string.Empty);
        }
    }

    /// <summary>Result of <c>GameIAP.Restore</c>. (Kết quả khôi phục giao dịch.)</summary>
    public sealed class RestoreResult
    {
        public bool IsSuccess => Error == null;
        public IAPError Error { get; }

        /// <summary>Non-consumables re-granted to the inventory. (Sản phẩm vĩnh viễn được trao lại.)</summary>
        public IReadOnlyList<PurchaseResult> Restored { get; }

        /// <summary>Entitlements active after restoring. (Quyền lợi đang hoạt động sau khi khôi phục.)</summary>
        public IReadOnlyList<EntitlementStatus> ActiveEntitlements { get; }

        internal RestoreResult(IAPError error, IReadOnlyList<PurchaseResult> restored, IReadOnlyList<EntitlementStatus> active)
        {
            Error = error;
            Restored = restored ?? new PurchaseResult[0];
            ActiveEntitlements = active ?? new EntitlementStatus[0];
        }
    }

    /// <summary>Localized store info of a product. (Thông tin sản phẩm đã bản địa hoá từ store.)</summary>
    public sealed class ProductInfo
    {
        public ProductDefinition Definition { get; internal set; }
        public string Id => Definition != null ? Definition.id : StoreProductId;
        public string StoreProductId { get; }
        public string Title { get; }
        public string Description { get; }

        /// <summary>Localized price string, e.g. "$0.99", "25.000 ₫". (Giá đã định dạng.)</summary>
        public string PriceString { get; }

        public decimal Price { get; }
        public string CurrencyCode { get; }

        public ProductInfo(ProductDefinition definition, string storeProductId, string title, string description,
            string priceString, decimal price, string currencyCode)
        {
            Definition = definition;
            StoreProductId = storeProductId;
            Title = title;
            Description = description;
            PriceString = priceString;
            Price = price;
            CurrencyCode = currencyCode;
        }

        public override string ToString()
        {
            return Id + " " + PriceString;
        }
    }

    /// <summary>A RevenueCat offering (group of packages for a paywall). (Offering của RevenueCat.)</summary>
    public sealed class OfferingInfo
    {
        public string Id { get; }
        public string Description { get; }
        public bool IsCurrent { get; }
        public IReadOnlyList<PackageInfo> Packages { get; }

        public OfferingInfo(string id, string description, bool isCurrent, IReadOnlyList<PackageInfo> packages)
        {
            Id = id;
            Description = description;
            IsCurrent = isCurrent;
            Packages = packages ?? new PackageInfo[0];
        }
    }

    /// <summary>A package inside an offering, e.g. "$rc_monthly". (Gói trong offering.)</summary>
    public sealed class PackageInfo
    {
        public string Id { get; }
        public string OfferingId { get; }
        public string PackageType { get; }
        public ProductInfo Product { get; }

        public PackageInfo(string id, string offeringId, string packageType, ProductInfo product)
        {
            Id = id;
            OfferingId = offeringId;
            PackageType = packageType;
            Product = product;
        }
    }

    /// <summary>
    /// State of one entitlement such as "vip". Serializable so it can be cached for offline play.
    /// (Trạng thái một quyền lợi, ví dụ "vip". Có thể lưu cache để chơi offline.)
    /// </summary>
    [Serializable]
    public sealed class EntitlementStatus
    {
        [SerializeField] private string id;
        [SerializeField] private bool isActive;
        [SerializeField] private string productId;
        [SerializeField] private bool willRenew;
        [SerializeField] private long expirationTicks;
        [SerializeField] private long latestPurchaseTicks;
        [SerializeField] private bool isSandbox;
        [SerializeField] private string store;
        [SerializeField] private string periodType;

        public string Id => id;

        /// <summary>Active according to the last store response. Prefer <see cref="IsActiveAt"/> / GameIAP.HasEntitlement. (Đang hoạt động theo phản hồi gần nhất.)</summary>
        public bool IsActive => isActive;

        public string ProductId => productId;
        public bool WillRenew => willRenew;
        public bool IsSandbox => isSandbox;
        public string Store => store;

        /// <summary>"NORMAL", "TRIAL" or "INTRO" for subscriptions. (Loại chu kỳ.)</summary>
        public string PeriodType => periodType;

        /// <summary>Expiration in UTC, null = lifetime. (Ngày hết hạn UTC, null = vĩnh viễn.)</summary>
        public DateTime? ExpirationDateUtc => expirationTicks == 0 ? (DateTime?)null : new DateTime(expirationTicks, DateTimeKind.Utc);

        public DateTime? LatestPurchaseDateUtc => latestPurchaseTicks == 0 ? (DateTime?)null : new DateTime(latestPurchaseTicks, DateTimeKind.Utc);

        public bool IsLifetime => expirationTicks == 0;

        public EntitlementStatus(string id, bool isActive, string productId, DateTime? expirationUtc, bool willRenew = false,
            DateTime? latestPurchaseUtc = null, bool isSandbox = false, string store = null, string periodType = null)
        {
            this.id = id;
            this.isActive = isActive;
            this.productId = productId;
            this.willRenew = willRenew;
            expirationTicks = expirationUtc.HasValue ? ToUtc(expirationUtc.Value).Ticks : 0;
            latestPurchaseTicks = latestPurchaseUtc.HasValue ? ToUtc(latestPurchaseUtc.Value).Ticks : 0;
            this.isSandbox = isSandbox;
            this.store = store;
            this.periodType = periodType;
        }

        /// <summary>Active and not expired at the given UTC time. (Còn hiệu lực tại thời điểm UTC.)</summary>
        public bool IsActiveAt(DateTime utcNow)
        {
            return isActive && (expirationTicks == 0 || ToUtc(utcNow).Ticks < expirationTicks);
        }

        /// <summary>Time left before expiration, null for lifetime. (Thời gian còn lại.)</summary>
        public TimeSpan? TimeRemaining(DateTime utcNow)
        {
            if (expirationTicks == 0) return null;
            var left = new DateTime(expirationTicks, DateTimeKind.Utc) - ToUtc(utcNow);
            return left < TimeSpan.Zero ? TimeSpan.Zero : left;
        }

        internal static DateTime ToUtc(DateTime value)
        {
            return value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        }

        public override string ToString()
        {
            return id + (isActive ? " active" : " inactive") + (expirationTicks == 0 ? " (lifetime)" : " until " + ExpirationDateUtc.Value.ToString("u"));
        }
    }

    /// <summary>A non-subscription transaction known by the store. (Giao dịch không phải đăng ký mà store biết.)</summary>
    public sealed class StoreTransactionRecord
    {
        public string TransactionId { get; }
        public string StoreProductId { get; }
        public DateTime PurchaseDateUtc { get; }

        public StoreTransactionRecord(string transactionId, string storeProductId, DateTime purchaseDateUtc)
        {
            TransactionId = transactionId;
            StoreProductId = storeProductId;
            PurchaseDateUtc = EntitlementStatus.ToUtc(purchaseDateUtc);
        }
    }

    /// <summary>
    /// Store-agnostic copy of RevenueCat CustomerInfo. (Bản sao CustomerInfo không phụ thuộc SDK.)
    /// </summary>
    public sealed class CustomerSnapshot
    {
        public string AppUserId { get; }
        public IReadOnlyList<EntitlementStatus> Entitlements { get; }
        public IReadOnlyList<string> ActiveSubscriptions { get; }
        public IReadOnlyList<string> PurchasedProductIds { get; }
        public IReadOnlyList<StoreTransactionRecord> NonSubscriptionTransactions { get; }

        /// <summary>Expiration per subscription store product id (RevenueCat AllExpirationDates). (Ngày hết hạn của từng gói đăng ký.)</summary>
        public IReadOnlyDictionary<string, DateTime?> SubscriptionExpirations { get; }

        /// <summary>RevenueCat signature verification failed (possible tampering). (Xác minh chữ ký thất bại.)</summary>
        public bool VerificationFailed { get; }

        public DateTime RequestDateUtc { get; }

        public CustomerSnapshot(string appUserId, IReadOnlyList<EntitlementStatus> entitlements, IReadOnlyList<string> activeSubscriptions,
            IReadOnlyList<string> purchasedProductIds, IReadOnlyList<StoreTransactionRecord> transactions, bool verificationFailed,
            DateTime requestDateUtc, IReadOnlyDictionary<string, DateTime?> subscriptionExpirations = null)
        {
            SubscriptionExpirations = subscriptionExpirations ?? new Dictionary<string, DateTime?>();
            AppUserId = appUserId;
            Entitlements = entitlements ?? new EntitlementStatus[0];
            ActiveSubscriptions = activeSubscriptions ?? new string[0];
            PurchasedProductIds = purchasedProductIds ?? new string[0];
            NonSubscriptionTransactions = transactions ?? new StoreTransactionRecord[0];
            VerificationFailed = verificationFailed;
            RequestDateUtc = requestDateUtc;
        }

        public EntitlementStatus FindEntitlement(string entitlementId)
        {
            foreach (var e in Entitlements)
            {
                if (e != null && e.Id == entitlementId) return e;
            }

            return null;
        }

        public bool HasPurchased(ProductDefinition product)
        {
            foreach (var id in PurchasedProductIds)
            {
                if (product.MatchesStoreId(id)) return true;
            }

            return false;
        }

        public bool HasActiveSubscription(ProductDefinition product)
        {
            foreach (var id in ActiveSubscriptions)
            {
                if (product.MatchesStoreId(id)) return true;
            }

            return false;
        }

        public StoreTransactionRecord FindTransaction(string transactionId)
        {
            if (string.IsNullOrEmpty(transactionId)) return null;
            foreach (var t in NonSubscriptionTransactions)
            {
                if (t.TransactionId == transactionId) return t;
            }

            return null;
        }
    }

    /// <summary>What a store provider returns after a purchase attempt. (Kết quả thô từ store provider.)</summary>
    public sealed class StorePurchaseResult
    {
        public PurchaseStatus Status { get; }
        public string StoreProductId { get; }
        public string TransactionId { get; }
        public CustomerSnapshot Customer { get; }
        public IAPError Error { get; }

        /// <summary>Purchase time reported by the store (UTC), if known. (Thời điểm mua do store báo.)</summary>
        public DateTime? PurchaseDateUtc { get; private set; }

        /// <summary>Google Play only: original purchase JSON (contains the purchase token). (Chỉ Google Play: JSON gốc, có purchase token.)</summary>
        public string OriginalJson { get; private set; }

        /// <summary>Google Play only: purchase signature. (Chỉ Google Play: chữ ký giao dịch.)</summary>
        public string Signature { get; private set; }

        /// <summary>Attach raw transaction details for server validation. (Gắn chi tiết giao dịch gốc để server xác minh.)</summary>
        public StorePurchaseResult WithTransactionDetails(DateTime? purchaseDateUtc, string originalJson = null, string signature = null)
        {
            PurchaseDateUtc = purchaseDateUtc.HasValue ? EntitlementStatus.ToUtc(purchaseDateUtc.Value) : (DateTime?)null;
            OriginalJson = originalJson;
            Signature = signature;
            return this;
        }

        public StorePurchaseResult(PurchaseStatus status, string storeProductId, string transactionId, CustomerSnapshot customer, IAPError error)
        {
            Status = status;
            StoreProductId = storeProductId;
            TransactionId = transactionId;
            Customer = customer;
            Error = error;
        }

        public static StorePurchaseResult Success(string storeProductId, string transactionId, CustomerSnapshot customer)
        {
            return new StorePurchaseResult(PurchaseStatus.Success, storeProductId, transactionId, customer, null);
        }

        public static StorePurchaseResult Failure(PurchaseStatus status, string storeProductId, IAPError error)
        {
            return new StorePurchaseResult(status, storeProductId, null, null, error);
        }
    }
}
