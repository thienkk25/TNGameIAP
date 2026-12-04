using TNGame.IAP;
using UnityEngine;

namespace TNGame.IAP.Samples
{
    /// <summary>
    /// Already have your own wallet/save system? Route purchased rewards into it.
    /// (Đã có hệ thống ví/save riêng? Chuyển phần thưởng mua được vào đó.)
    /// </summary>
    public sealed class EconomyBridge : MonoBehaviour, IRewardHandler
    {
        private void Start()
        {
            GameIAP.WhenReady(() => GameIAP.Inventory.RewardHandler = this);
        }

        public void Grant(RewardGrant grant)
        {
            // Replace with your own code, e.g. MyWallet.Add(grant.ItemId, grant.Amount); MySave.Flush();
            // (Thay bằng code của bạn.)
            Debug.Log("Give " + grant.Amount + " " + grant.ItemId + " from " + grant.Product.id + " (" + grant.Source + ")");
        }
    }
}
