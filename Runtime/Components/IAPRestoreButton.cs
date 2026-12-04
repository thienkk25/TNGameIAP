using System;
using UnityEngine;
using UnityEngine.Events;

namespace TNGame.IAP
{
    /// <summary>
    /// Restore Purchases button (required by App Review). Wire <c>Button.onClick → IAPRestoreButton.Restore</c>.
    /// (Nút Khôi phục giao dịch, Apple bắt buộc. Nối Button.onClick → IAPRestoreButton.Restore.)
    /// </summary>
    [AddComponentMenu("TNGame/IAP/IAP Restore Button")]
    public sealed class IAPRestoreButton : MonoBehaviour
    {
        [Serializable] public sealed class IntEvent : UnityEvent<int> { }
        [Serializable] public sealed class StringEvent : UnityEvent<string> { }
        [Serializable] public sealed class BoolEvent : UnityEvent<bool> { }

        public BoolEvent onBusy = new BoolEvent();

        [Tooltip("Number of products restored. (Số sản phẩm được khôi phục.)")]
        public IntEvent onRestored = new IntEvent();

        public StringEvent onFailed = new StringEvent();

        public void Restore()
        {
            onBusy.Invoke(true);
            GameIAP.Restore(result =>
            {
                if (this == null) return;
                onBusy.Invoke(false);
                if (result.IsSuccess) onRestored.Invoke(result.Restored.Count + result.ActiveEntitlements.Count);
                else onFailed.Invoke(result.Error.Message);
            });
        }
    }
}
