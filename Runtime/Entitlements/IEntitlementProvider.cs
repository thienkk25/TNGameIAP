using System;
using System.Collections.Generic;

namespace TNGame.IAP
{
    /// <summary>
    /// Extra source of entitlements outside the store, e.g. VIP granted by your server for an event,
    /// a pre-registration gift or support compensation. Merged with RevenueCat: an entitlement is active if ANY
    /// source says it is active.
    /// (Nguồn quyền lợi ngoài store, ví dụ VIP do server tặng trong event, quà đăng ký trước, đền bù từ CSKH.
    /// Được gộp với RevenueCat: quyền lợi hoạt động nếu BẤT KỲ nguồn nào báo đang hoạt động.)
    /// </summary>
    public interface IEntitlementProvider
    {
        /// <summary>Unique source name, e.g. "MyServer". (Tên nguồn, duy nhất.)</summary>
        string Name { get; }

        /// <summary>
        /// Fetch the entitlements of a user. Call <c>done</c> once, on the main thread; pass an error to keep the cached values.
        /// (Lấy quyền lợi của người dùng. Gọi <c>done</c> một lần trên main thread; truyền lỗi để giữ giá trị cache.)
        /// </summary>
        void Fetch(string appUserId, Action<IReadOnlyList<EntitlementStatus>, IAPError> done);
    }
}
