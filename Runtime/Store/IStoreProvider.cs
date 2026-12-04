using System;
using System.Collections.Generic;

namespace TNGame.IAP
{
    /// <summary>Everything a store provider may need. (Mọi thứ store provider cần.)</summary>
    public sealed class StoreContext
    {
        public IAPConfig Config { get; }
        public IIAPStorage Storage { get; }
        public IIAPScheduler Scheduler { get; }

        /// <summary>Optional app user id to configure with (null = anonymous). (Mã người dùng, null = ẩn danh.)</summary>
        public string AppUserId { get; }

        public StoreContext(IAPConfig config, IIAPStorage storage, IIAPScheduler scheduler, string appUserId)
        {
            Config = config;
            Storage = storage;
            Scheduler = scheduler;
            AppUserId = appUserId;
        }
    }

    /// <summary>
    /// Bridge between TNGame.IAP and a payment backend (RevenueCat, Mock, or your own).
    /// All callbacks must be invoked on the Unity main thread.
    /// (Cầu nối giữa TNGame.IAP và backend thanh toán. Mọi callback phải chạy trên main thread.)
    /// </summary>
    public interface IStoreProvider
    {
        string Name { get; }

        /// <summary>Current RevenueCat app user id. (Mã người dùng RevenueCat hiện tại.)</summary>
        string AppUserId { get; }

        /// <summary>Raised when the store pushes new customer info (renewal, refund, pending approved...). (Khi store đẩy thông tin khách hàng mới.)</summary>
        event Action<CustomerSnapshot> CustomerUpdated;

        void Initialize(StoreContext context, Action<IAPError> done);

        void FetchProducts(IReadOnlyList<ProductDefinition> products, Action<IReadOnlyList<ProductInfo>, IAPError> done);

        void GetCustomerInfo(Action<CustomerSnapshot, IAPError> done);

        void Purchase(ProductDefinition product, Action<StorePurchaseResult> done);

        void PurchasePackage(string offeringId, string packageId, Action<StorePurchaseResult> done);

        void Restore(Action<CustomerSnapshot, IAPError> done);

        void GetOfferings(Action<IReadOnlyList<OfferingInfo>, IAPError> done);

        void LogIn(string appUserId, Action<CustomerSnapshot, IAPError> done);

        void LogOut(Action<CustomerSnapshot, IAPError> done);
    }
}
