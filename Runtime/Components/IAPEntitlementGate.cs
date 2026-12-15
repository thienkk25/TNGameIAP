using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace TNGame.IAP
{
    /// <summary>
    /// Shows/hides objects depending on an entitlement (e.g. VIP badge, hide banner ads).
    /// (Ẩn/hiện object theo quyền lợi, ví dụ huy hiệu VIP, ẩn banner quảng cáo.)
    /// </summary>
    [AddComponentMenu("TNGame/IAP/IAP Entitlement Gate")]
    public sealed class IAPEntitlementGate : MonoBehaviour
    {
        [Serializable] public sealed class BoolEvent : UnityEvent<bool> { }

        [Tooltip("Entitlement id, e.g. vip or no_ads. (Id quyền lợi, ví dụ vip hoặc no_ads.)")]
        public string entitlementId = "vip";

        [Tooltip("Enabled when the entitlement is active. (Bật khi có quyền lợi.)")]
        public GameObject[] showWhenActive = new GameObject[0];

        [Tooltip("Enabled when the entitlement is NOT active (e.g. ads, upsell). (Bật khi KHÔNG có quyền lợi.)")]
        public GameObject[] showWhenInactive = new GameObject[0];

        public BoolEvent onChanged = new BoolEvent();

        private void OnEnable()
        {
            GameIAP.EntitlementsChanged += OnChanged;
            GameIAP.Initialized += Apply;
            Apply();
        }

        private void OnDisable()
        {
            GameIAP.EntitlementsChanged -= OnChanged;
            GameIAP.Initialized -= Apply;
        }

        public bool IsActive
        {
            get
            {
                if (!string.IsNullOrEmpty(entitlementId)) return GameIAP.HasEntitlement(entitlementId);
                // Old scenes saved with an empty id keep working. (Scene cũ để trống id vẫn chạy như trước.)
#pragma warning disable 618
                return GameIAP.IsVip;
#pragma warning restore 618
            }
        }

        public void Apply()
        {
            if (this == null) return;
            var active = IsActive;
            foreach (var go in showWhenActive) if (go) go.SetActive(active);
            foreach (var go in showWhenInactive) if (go) go.SetActive(!active);
            onChanged.Invoke(active);
        }

        private void OnChanged(IReadOnlyList<EntitlementStatus> _) => Apply();
    }
}
