using System;
using UnityEngine;

namespace TNGame.IAP.RevenueCat
{
    /// <summary>
    /// RevenueCat listener that forwards customer updates to TNGame.IAP (and to a previous listener if any).
    /// (Listener RevenueCat chuyển cập nhật khách hàng cho TNGame.IAP và listener cũ nếu có.)
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class CustomerInfoForwarder : Purchases.UpdatedCustomerInfoListener
    {
        public Action<Purchases.CustomerInfo> Received;
        public Purchases.UpdatedCustomerInfoListener Inner;

        public override void CustomerInfoReceived(Purchases.CustomerInfo customerInfo)
        {
            if (Inner != null && Inner != this) Inner.CustomerInfoReceived(customerInfo);
            Received?.Invoke(customerInfo);
        }
    }
}
