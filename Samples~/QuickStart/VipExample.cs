using System.Collections.Generic;
using TNGame.IAP;
using UnityEngine;

namespace TNGame.IAP.Samples
{
    /// <summary>
    /// Reacting to VIP / entitlement changes. (Phản ứng khi VIP / quyền lợi thay đổi.)
    /// </summary>
    public sealed class VipExample : MonoBehaviour
    {
        [SerializeField] private GameObject vipBadge;
        [SerializeField] private GameObject bannerAd;

        private void OnEnable()
        {
            GameIAP.EntitlementsChanged += OnEntitlementsChanged;
            GameIAP.VipChanged += OnVipChanged;
            GameIAP.WhenReady(Apply);
        }

        private void OnDisable()
        {
            GameIAP.EntitlementsChanged -= OnEntitlementsChanged;
            GameIAP.VipChanged -= OnVipChanged;
        }

        private void OnVipChanged(bool isVip)
        {
            Debug.Log(isVip ? "Welcome VIP! (Chào mừng VIP!)" : "VIP expired (VIP đã hết hạn)");
        }

        private void OnEntitlementsChanged(IReadOnlyList<EntitlementStatus> _) => Apply();

        private void Apply()
        {
            var vip = GameIAP.IsVip;                         // owns a product ticked "Is Vip" (sở hữu gói được tick Is Vip)
            var noAds = vip || GameIAP.HasEntitlement("no_ads");

            if (vipBadge) vipBadge.SetActive(vip);
            if (bannerAd) bannerAd.SetActive(!noAds);

            var status = GameIAP.GetEntitlement("vip");
            if (status != null && status.IsActive)
            {
                var left = status.TimeRemaining(System.DateTime.UtcNow);
                Debug.Log(left.HasValue
                    ? "VIP expires in (VIP hết hạn sau) " + left.Value.Days + " days, auto-renew: " + status.WillRenew
                    : "VIP lifetime (VIP vĩnh viễn)");
            }
        }

        /// <summary>Example of a VIP-only reward. (Ví dụ phần thưởng chỉ dành cho VIP.)</summary>
        public void ClaimVipDailyGems()
        {
            if (!GameIAP.IsVip) return;
            GameIAP.AddItem("gem", 50);
        }
    }
}
