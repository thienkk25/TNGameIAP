using TNGame.IAP;
using UnityEngine;

namespace TNGame.IAP.Samples
{
    /// <summary>
    /// Already have your own wallet/save system? Route purchased rewards into it.
    /// Register in Awake so purchases recovered at startup also reach it.
    /// (Đã có hệ thống ví/save riêng? Chuyển phần thưởng mua được vào đó. Đăng ký trong Awake để giao dịch
    /// được trao lại lúc khởi động cũng tới được đây.)
    /// </summary>
    public sealed class EconomyBridge : MonoBehaviour, IRewardHandler
    {
        private void Awake()
        {
            GameIAP.SetRewardHandler(this);
        }

        private void OnDestroy()
        {
            GameIAP.SetRewardHandler(null);
        }

        public void Grant(RewardGrant grant)
        {
            // Replace with your own code, e.g. MyWallet.Add(grant.ItemId, grant.Amount); MySave.Flush();
            // (Thay bằng code của bạn.)
            Debug.Log("Give " + grant.Amount + " " + grant.ItemId + " from " + grant.Product.id + " (" + grant.Source + ")");
        }
    }
}
