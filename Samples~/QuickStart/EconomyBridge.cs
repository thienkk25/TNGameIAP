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

        // Item, Unlock and Timed rewards come here; Custom rewards go to GameIAP.SetCustomRewardHandler.
        // (Phần thưởng Item, Unlock, Timed đến đây; Custom đi tới GameIAP.SetCustomRewardHandler.)
        public void Grant(RewardGrant grant)
        {
            // Replace with your own code. (Thay bằng code của bạn.)
            switch (grant.Type)
            {
                case RewardType.Item:
                    Debug.Log("MyWallet.Add(" + grant.ItemId + ", " + grant.Amount + ")");
                    break;
                case RewardType.Unlock:
                    Debug.Log("MySave.Unlock(" + grant.ItemId + ")");
                    break;
                case RewardType.Timed:
                    Debug.Log("MyBoosts.Extend(" + grant.ItemId + ", " + grant.Duration + ")");
                    break;
            }
        }
    }
}
