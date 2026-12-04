using System;
using System.Collections.Generic;

namespace TNGame.IAP
{
    /// <summary>
    /// Everything a validator (and your server) may need about a paid transaction.
    /// (Mọi thông tin validator và server của bạn cần về một giao dịch đã trả tiền.)
    /// </summary>
    public sealed class ValidationRequest
    {
        public ProductDefinition Product { get; }
        public string StoreProductId { get; }

        /// <summary>Store transaction id. Use it as the idempotency key on your server. (Dùng làm khoá idempotency trên server.)</summary>
        public string TransactionId { get; }

        /// <summary>Customer info returned with the transaction (already verified by RevenueCat's servers). (Thông tin khách hàng đã được RevenueCat xác minh.)</summary>
        public CustomerSnapshot Customer { get; }

        /// <summary>RevenueCat app user id. Equals your user id after GameIAP.LogIn. (Mã người dùng RevenueCat.)</summary>
        public string AppUserId { get; }

        public PurchaseSource Source { get; }

        /// <summary>When the store says the purchase happened (UTC), if known. (Thời điểm mua theo store.)</summary>
        public DateTime? PurchaseDateUtc { get; internal set; }

        /// <summary>Localized price paid, if prices were loaded. (Giá đã trả, nếu đã tải giá.)</summary>
        public decimal? Price { get; internal set; }

        /// <summary>ISO 4217 currency code, e.g. "USD", "VND". (Mã tiền tệ.)</summary>
        public string CurrencyCode { get; internal set; }

        public string PriceString { get; internal set; }

        /// <summary>"ios", "android", "amazon", "editor" or another platform name. (Nền tảng.)</summary>
        public string Platform { get; internal set; }

        /// <summary>Store provider name: "RevenueCat", "Mock" or a custom one. (Tên store provider.)</summary>
        public string StoreName { get; internal set; }

        /// <summary>Google Play only: original purchase JSON with the purchase token. (Chỉ Google Play: JSON gốc có purchase token.)</summary>
        public string OriginalJson { get; internal set; }

        /// <summary>Google Play only: purchase signature. (Chỉ Google Play: chữ ký.)</summary>
        public string Signature { get; internal set; }

        public ValidationRequest(ProductDefinition product, string storeProductId, string transactionId, CustomerSnapshot customer, string appUserId,
            PurchaseSource source)
        {
            Product = product;
            StoreProductId = storeProductId;
            TransactionId = transactionId;
            Customer = customer;
            AppUserId = appUserId;
            Source = source;
        }
    }

    /// <summary>Outcome of a validator. (Kết quả của validator.)</summary>
    public readonly struct ValidationResult
    {
        public bool IsValid { get; }
        public string Reason { get; }

        /// <summary>Your server already granted the rewards; the client must not add them. (Server đã trao thưởng, client không được cộng thêm.)</summary>
        public bool GrantedByServer { get; }

        /// <summary>Rewards the server granted (for display). Null = the product's configured rewards. (Phần thưởng server đã trao, để hiển thị.)</summary>
        public IReadOnlyList<Reward> ServerRewards { get; }

        /// <summary>Authoritative balances after the grant, mirrored into the local inventory. (Số dư chuẩn sau khi trao, được chép vào kho local.)</summary>
        public IReadOnlyDictionary<string, long> ServerBalances { get; }

        private ValidationResult(bool valid, string reason, bool grantedByServer, IReadOnlyList<Reward> rewards, IReadOnlyDictionary<string, long> balances)
        {
            IsValid = valid;
            Reason = reason;
            GrantedByServer = grantedByServer;
            ServerRewards = rewards;
            ServerBalances = balances;
        }

        /// <summary>Valid; the client delivers the configured rewards. (Hợp lệ, client trao thưởng theo config.)</summary>
        public static ValidationResult Valid()
        {
            return new ValidationResult(true, null, false, null, null);
        }

        public static ValidationResult Invalid(string reason)
        {
            return new ValidationResult(false, reason, false, null, null);
        }

        /// <summary>
        /// Valid AND already granted by your server (server-authoritative economy). The client only records the
        /// transaction and mirrors <paramref name="balances"/>. Your server must be idempotent per transaction id.
        /// (Hợp lệ VÀ server đã trao thưởng. Client chỉ ghi nhận giao dịch và chép số dư. Server phải idempotent theo transaction id.)
        /// </summary>
        public static ValidationResult GrantedOnServer(IReadOnlyList<Reward> rewards = null, IReadOnlyDictionary<string, long> balances = null)
        {
            return new ValidationResult(true, null, true, rewards, balances);
        }
    }

    /// <summary>
    /// A step that decides whether a paid transaction may be delivered. Call <c>done</c> exactly once
    /// (it may be called later, e.g. after a web request to your backend).
    /// (Một bước quyết định giao dịch đã trả tiền có được trao hay không. Gọi <c>done</c> đúng một lần.)
    /// </summary>
    public interface IPurchaseValidator
    {
        string Name { get; }
        void Validate(ValidationRequest request, Action<ValidationResult> done);
    }

    /// <summary>
    /// Built-in validator. RevenueCat already validates the receipt with Apple/Google on its servers before
    /// reporting success; this step double-checks the returned CustomerInfo is consistent with the product.
    /// (Validator có sẵn. RevenueCat đã xác minh hoá đơn với Apple/Google trên server; bước này kiểm tra lại
    /// CustomerInfo trả về có khớp với sản phẩm không.)
    /// </summary>
    public sealed class StoreReceiptValidator : IPurchaseValidator
    {
        private readonly IAPConfig _config;

        public StoreReceiptValidator(IAPConfig config)
        {
            _config = config;
        }

        public string Name => "StoreReceipt";

        public void Validate(ValidationRequest request, Action<ValidationResult> done)
        {
            done(Check(request));
        }

        private ValidationResult Check(ValidationRequest r)
        {
            if (r.Product == null) return ValidationResult.Invalid("Unknown product.");
            if (r.Customer == null) return ValidationResult.Invalid("No customer info returned by the store.");
            if (_config.rejectFailedVerification && r.Customer.VerificationFailed)
                return ValidationResult.Invalid("RevenueCat signature verification FAILED (response may be tampered).");

            if (!string.IsNullOrEmpty(r.StoreProductId) && !r.Product.MatchesStoreId(r.StoreProductId))
                return ValidationResult.Invalid("Store product '" + r.StoreProductId + "' does not match '" + r.Product.id + "'.");

            switch (r.Product.type)
            {
                case ProductType.Consumable:
                    if (string.IsNullOrEmpty(r.TransactionId)) return ValidationResult.Invalid("Missing transaction id.");
                    break;

                case ProductType.NonConsumable:
                    var ownsEntitlement = r.Product.HasEntitlement && IsEntitlementActive(r);
                    if (!ownsEntitlement && !r.Customer.HasPurchased(r.Product))
                        return ValidationResult.Invalid("Customer info does not contain '" + r.Product.id + "'.");
                    break;

                case ProductType.Subscription:
                    if (r.Product.HasEntitlement)
                    {
                        if (!IsEntitlementActive(r)) return ValidationResult.Invalid("Entitlement '" + r.Product.entitlementId + "' is not active.");
                    }
                    else if (!r.Customer.HasActiveSubscription(r.Product))
                    {
                        return ValidationResult.Invalid("Subscription '" + r.Product.id + "' is not active.");
                    }

                    break;
            }

            return ValidationResult.Valid();
        }

        private static bool IsEntitlementActive(ValidationRequest r)
        {
            var e = r.Customer.FindEntitlement(r.Product.entitlementId);
            return e != null && e.IsActive;
        }
    }

    /// <summary>
    /// Validation: runs the built-in check, then every custom validator in order (e.g. your own server).
    /// If any validator rejects or times out, nothing is granted (it is retried on the next sync).
    /// (Xác minh: chạy kiểm tra có sẵn rồi lần lượt các validator tuỳ chỉnh (ví dụ server của bạn).
    /// Nếu một validator từ chối hoặc quá thời gian thì chưa trao gì, sẽ thử lại ở lần đồng bộ sau.)
    /// </summary>
    public sealed class ValidationService
    {
        private readonly IAPConfig _config;
        private readonly IIAPScheduler _scheduler;
        private readonly List<IPurchaseValidator> _custom = new List<IPurchaseValidator>();
        private readonly StoreReceiptValidator _builtIn;

        /// <summary>Turn off only if a custom validator fully replaces it. (Chỉ tắt nếu validator tuỳ chỉnh thay thế hoàn toàn.)</summary>
        public bool UseBuiltInValidator { get; set; } = true;

        internal ValidationService(IAPConfig config, IIAPScheduler scheduler)
        {
            _config = config;
            _scheduler = scheduler;
            _builtIn = new StoreReceiptValidator(config);
        }

        public IReadOnlyList<IPurchaseValidator> CustomValidators => _custom;

        public void AddValidator(IPurchaseValidator validator)
        {
            if (validator == null) throw new ArgumentNullException(nameof(validator));
            if (!_custom.Contains(validator)) _custom.Add(validator);
        }

        public void RemoveValidator(IPurchaseValidator validator)
        {
            _custom.Remove(validator);
        }

        public void ClearValidators()
        {
            _custom.Clear();
        }

        internal void Validate(ValidationRequest request, Action<ValidationResult> done)
        {
            var chain = new List<IPurchaseValidator>();
            if (UseBuiltInValidator) chain.Add(_builtIn);
            chain.AddRange(_custom);
            RunStep(chain, 0, request, null, result =>
            {
                if (result.IsValid && _config.serverAuthoritative && !result.GrantedByServer)
                {
                    result = ValidationResult.Invalid(
                        "Server Authoritative is on but no validator returned ValidationResult.GrantedOnServer(...). Nothing was granted locally.");
                    IAPLog.Warning(result.Reason);
                }

                done(result);
            });
        }

        private void RunStep(List<IPurchaseValidator> chain, int index, ValidationRequest request, ValidationResult? serverGrant,
            Action<ValidationResult> done)
        {
            if (index >= chain.Count)
            {
                done(serverGrant ?? ValidationResult.Valid());
                return;
            }

            var validator = chain[index];
            var finished = false;

            void Complete(ValidationResult result)
            {
                if (finished) return;
                finished = true;
                if (!result.IsValid)
                {
                    IAPLog.Warning("Validator '" + validator.Name + "' rejected " + request.Product?.id + ": " + result.Reason);
                    done(result);
                    return;
                }

                RunStep(chain, index + 1, request, result.GrantedByServer ? result : serverGrant, done);
            }

            if (validator != _builtIn)
            {
                _scheduler?.ScheduleTimeout(_config.validationTimeoutSeconds,
                    () => Complete(ValidationResult.Invalid("Validator '" + validator.Name + "' timed out after " + _config.validationTimeoutSeconds + "s.")));
            }

            try
            {
                validator.Validate(request, Complete);
            }
            catch (Exception e)
            {
                IAPLog.Exception(e, "validator " + validator.Name);
                Complete(ValidationResult.Invalid("Validator '" + validator.Name + "' threw " + e.GetType().Name + "."));
            }
        }
    }
}
