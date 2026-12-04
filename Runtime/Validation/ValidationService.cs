using System;
using System.Collections.Generic;

namespace TNGame.IAP
{
    /// <summary>Data handed to validators. (Dữ liệu truyền cho validator.)</summary>
    public sealed class ValidationRequest
    {
        public ProductDefinition Product { get; }
        public string StoreProductId { get; }
        public string TransactionId { get; }

        /// <summary>Customer info returned with the transaction (already verified by RevenueCat's servers). (Thông tin khách hàng đã được RevenueCat xác minh.)</summary>
        public CustomerSnapshot Customer { get; }

        public string AppUserId { get; }
        public PurchaseSource Source { get; }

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

        private ValidationResult(bool valid, string reason)
        {
            IsValid = valid;
            Reason = reason;
        }

        public static ValidationResult Valid()
        {
            return new ValidationResult(true, null);
        }

        public static ValidationResult Invalid(string reason)
        {
            return new ValidationResult(false, reason);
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
    /// If any validator rejects or times out, nothing is granted.
    /// (Xác minh: chạy kiểm tra có sẵn rồi lần lượt các validator tuỳ chỉnh (ví dụ server của bạn).
    /// Nếu một validator từ chối hoặc quá thời gian thì không trao gì.)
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
            RunStep(chain, 0, request, done);
        }

        private void RunStep(List<IPurchaseValidator> chain, int index, ValidationRequest request, Action<ValidationResult> done)
        {
            if (index >= chain.Count)
            {
                done(ValidationResult.Valid());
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

                RunStep(chain, index + 1, request, done);
            }

            if (index > 0 || !UseBuiltInValidator)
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
