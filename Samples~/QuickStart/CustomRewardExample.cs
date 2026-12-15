using System;
using TNGame.IAP;
using UnityEngine;

namespace TNGame.IAP.Samples
{
    /// <summary>
    /// The four reward types: Item, Unlock, Timed and Custom. Register the custom handler in Awake so rewards
    /// recovered at startup reach it; rewards delivered before that are kept and handed over later.
    /// (Bốn loại phần thưởng. Đăng ký handler Custom trong Awake; phần thưởng đến trước đó được giữ lại và giao sau.)
    /// </summary>
    public sealed class CustomRewardExample : MonoBehaviour
    {
        private void Awake()
        {
            GameIAP.SetCustomRewardHandler(OnCustomReward);
        }

        private void OnDestroy()
        {
            GameIAP.SetCustomRewardHandler(null);
        }

        // Custom reward: Reward Id + Data from the config. (Reward Id + Data trong config.)
        private void OnCustomReward(RewardGrant reward)
        {
            switch (reward.ItemId)
            {
                case "hero":
                    Debug.Log("Unlock hero (Mở khoá nhân vật): " + reward.Data);   // e.g. HeroManager.Unlock(reward.Data)
                    break;
                case "popup":
                    Debug.Log("Show popup (Hiện popup): " + reward.Data);
                    break;
                default:
                    Debug.LogWarning("Unknown custom reward (Phần thưởng lạ): " + reward);
                    break;
            }
        }

        private void Update()
        {
            if (!GameIAP.IsInitialized) return;

            // Item: a balance (số dư)
            long gems = GameIAP.GetItem("gem");

            // Unlock: owned or not (đã mở khoá hay chưa)
            bool dragon = GameIAP.HasItem("skin_dragon");

            // Timed: active and time left (còn hiệu lực và thời gian còn lại)
            bool doubleXp = GameIAP.HasTimed("xp_x2");
            TimeSpan left = GameIAP.GetTimeLeft("xp_x2");

            if (Time.frameCount % 600 == 0)
                Debug.Log("gem " + gems + " | skin_dragon " + dragon + " | xp_x2 " + doubleXp + " (" + left.ToString(@"hh\:mm\:ss") + ")");
        }
    }
}
