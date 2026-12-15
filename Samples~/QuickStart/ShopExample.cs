using TNGame.IAP;
using UnityEngine;

namespace TNGame.IAP.Samples
{
    /// <summary>
    /// Minimal shop using IMGUI (no UI dependency). Drop on any GameObject and press Play.
    /// (Shop tối giản dùng IMGUI. Gắn vào GameObject bất kỳ rồi bấm Play.)
    /// </summary>
    public sealed class ShopExample : MonoBehaviour
    {
        [SerializeField] private string[] productIds = { "gems_100", "remove_ads", "vip_monthly" };
        private string _status = "Initializing... (Đang khởi tạo...)";

        private void OnEnable()
        {
            GameIAP.PurchaseCompleted += OnPurchaseCompleted;
            GameIAP.InventoryChanged += OnInventoryChanged;
            GameIAP.InitializeFailed += OnInitFailed;
            GameIAP.WhenReady(() => _status = "Ready (Sẵn sàng) - store: " + GameIAP.Manager.Store.Name);
        }

        private void OnDisable()
        {
            GameIAP.PurchaseCompleted -= OnPurchaseCompleted;
            GameIAP.InventoryChanged -= OnInventoryChanged;
            GameIAP.InitializeFailed -= OnInitFailed;
        }

        // ---- Buy (Mua) -------------------------------------------------------------
        public void Buy(string productId)
        {
            _status = "Buying " + productId + "...";
            GameIAP.Buy(productId, result =>
            {
                switch (result.Status)
                {
                    case PurchaseStatus.Success:
                        _status = "Thanks! (Cảm ơn!) +" + string.Join(", ", result.GrantedRewards);
                        break;
                    case PurchaseStatus.Cancelled:
                        _status = "Cancelled (Đã huỷ)";
                        break;
                    case PurchaseStatus.Pending:
                        _status = "Waiting for payment approval (Chờ duyệt thanh toán)";
                        break;
                    case PurchaseStatus.AlreadyOwned:
                        _status = "Already owned (Đã sở hữu)";
                        break;
                    default:
                        _status = "Failed (Lỗi): " + result.Error;
                        break;
                }
            });
        }

        public void Restore()
        {
            _status = "Restoring... (Đang khôi phục...)";
            GameIAP.Restore(r => _status = r.IsSuccess
                ? "Restored " + r.Restored.Count + " item(s), " + r.ActiveEntitlements.Count + " active entitlement(s)"
                : "Restore failed: " + r.Error);
        }

        private void OnPurchaseCompleted(PurchaseResult r)
        {
            if (r.Source == PurchaseSource.Recovered && r.IsSuccess) _status = "Recovered a previous purchase: " + r.ProductId;
        }

        private void OnInventoryChanged(string itemId, long amount)
        {
            Debug.Log("Inventory " + itemId + " = " + amount);
        }

        private void OnInitFailed(IAPError error)
        {
            _status = "Init failed (Khởi tạo lỗi): " + error;
        }

        private void OnGUI()
        {
            GUI.matrix = Matrix4x4.Scale(Vector3.one * Mathf.Max(1f, Screen.dpi / 160f));
            GUILayout.BeginArea(new Rect(10, 10, 360, 600), GUI.skin.box);
            GUILayout.Label("TNGame IAP - Shop");
            GUILayout.Label(_status);
            GUILayout.Space(8);
            GUILayout.Label("Gems: " + GameIAP.GetItem("gem") + "   VIP: " + (GameIAP.HasEntitlement("vip") ? "YES" : "no") +
                            "   No Ads: " + (GameIAP.OwnsProduct("remove_ads") ? "YES" : "no"));
            GUILayout.Space(8);

            GUI.enabled = GameIAP.IsInitialized && !GameIAP.IsPurchasing;
            foreach (var id in productIds)
            {
                if (GUILayout.Button("Buy " + id + "  " + GameIAP.GetPrice(id, "..."), GUILayout.Height(40))) Buy(id);
            }

            if (GUILayout.Button("Restore Purchases (Khôi phục)", GUILayout.Height(32))) Restore();
            if (GUILayout.Button("Spend 10 gems (Tiêu 10 kim cương)"))
                _status = GameIAP.TrySpendItem("gem", 10) ? "Spent 10 gems" : "Not enough gems (Không đủ kim cương)";
            GUI.enabled = true;
            GUILayout.EndArea();
        }
    }
}
