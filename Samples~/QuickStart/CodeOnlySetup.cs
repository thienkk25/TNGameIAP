using TNGame.IAP;
using UnityEngine;

namespace TNGame.IAP.Samples
{
    /// <summary>
    /// Configure everything from code instead of the asset (disable Auto Initialize or delete the asset).
    /// (Cấu hình hoàn toàn bằng code thay vì asset.)
    /// </summary>
    public sealed class CodeOnlySetup : MonoBehaviour
    {
        private async void Start()
        {
            var config = IAPConfig.Create()
                .WithApiKeys("appl_XXXXXXXX", "goog_XXXXXXXX")
                .AddConsumable("gems_100", new Reward("gem", 100))
                .AddConsumable("gems_500", Reward.Item("gem", 500), Reward.Item("coin", 1000))
                // Bundle: items + unlock + 24h boost + your own code (Gói: vật phẩm + mở khoá + boost 24h + code riêng)
                .AddConsumable("starter_pack",
                    Reward.Item("gem", 300),
                    Reward.Unlock("skin_dragon"),
                    Reward.Timed("xp_x2", System.TimeSpan.FromHours(24)),
                    Reward.Custom("hero", "hero_02"))
                .AddNonConsumable("remove_ads", "no_ads", new Reward("no_ads", 1))
                .AddVipSubscription("vip_monthly")   // VIP while active (VIP trong thời hạn)
                .AddVipSubscription("vip_yearly")
                .AddVipLifetime("vip_lifetime");    // VIP forever (VIP vĩnh viễn)

            var ok = await GameIAP.InitializeAsync(config);
            Debug.Log("IAP ready (Sẵn sàng): " + ok);
        }

        /// <summary>Hook to a UI Button. (Nối vào UI Button.)</summary>
        public async void BuyGems()
        {
            // Buy with async/await (Mua với async/await)
            var result = await GameIAP.BuyAsync("gems_100");
            Debug.Log(result);
        }
    }
}
