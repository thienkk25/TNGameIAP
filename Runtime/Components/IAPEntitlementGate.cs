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

        [Tooltip("Entitlement id, e.g. no_ads. Empty = VIP (products ticked Is Vip). (Id quyền lợi; để trống = VIP.)")]
        public string entitlementId;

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
                return GameIAP.IsVip;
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
