using System;
using UnityEngine;
using UnityEngine.Events;

namespace TNGame.IAP
{
    /// <summary>
    /// No-code buy button. Add it next to a UI Button, set the product id and wire
    /// <c>Button.onClick → IAPBuyButton.Buy</c>. Use the events to update labels (Text, TMP_Text...).
    /// (Nút mua không cần code: gắn cạnh UI Button, nhập product id và nối Button.onClick → IAPBuyButton.Buy.)
    /// </summary>
    [AddComponentMenu("TNGame/IAP/IAP Buy Button")]
    public sealed class IAPBuyButton : MonoBehaviour
    {
        [Serializable] public sealed class StringEvent : UnityEvent<string> { }
        [Serializable] public sealed class BoolEvent : UnityEvent<bool> { }

        [Tooltip("Product id from IAPConfig. (Id sản phẩm trong IAPConfig.)")]
        public string productId;

        [Tooltip("Shown until the store price is loaded. (Hiển thị trước khi tải được giá.)")]
        public string fallbackPrice = "...";

        [Tooltip("Localized price, e.g. \"$0.99\". Hook to Text.text / TMP_Text.text. (Giá bản địa hoá.)")]
        public StringEvent onPrice = new StringEvent();

        [Tooltip("True while the purchase is running, e.g. to disable the button. (Đúng khi đang mua.)")]
        public BoolEvent onBusy = new BoolEvent();

        [Tooltip("True when a non-consumable/subscription is owned. (Đúng khi đã sở hữu.)")]
        public BoolEvent onOwned = new BoolEvent();

        public UnityEvent onSuccess = new UnityEvent();

        [Tooltip("Error message when the purchase fails (not called on cancel). (Thông báo lỗi khi mua thất bại.)")]
        public StringEvent onFailed = new StringEvent();

        private void OnEnable()
        {
            GameIAP.ProductsUpdated += OnProductsUpdated;
            GameIAP.EntitlementsChanged += OnEntitlementsChanged;
            GameIAP.PurchaseCompleted += OnAnyPurchase;
            onPrice.Invoke(fallbackPrice);
            GameIAP.WhenReady(Refresh);
        }

        private void OnDisable()
        {
            GameIAP.ProductsUpdated -= OnProductsUpdated;
            GameIAP.EntitlementsChanged -= OnEntitlementsChanged;
            GameIAP.PurchaseCompleted -= OnAnyPurchase;
        }

        /// <summary>Call from Button.onClick. (Gọi từ Button.onClick.)</summary>
        public void Buy()
        {
            onBusy.Invoke(true);
            GameIAP.Buy(productId, result =>
            {
                if (this == null) return;
                onBusy.Invoke(false);
                if (result.IsSuccess) onSuccess.Invoke();
                else if (!result.IsCancelled) onFailed.Invoke(result.Error != null ? result.Error.Message : result.Status.ToString());
                Refresh();
            });
        }

        public void Refresh()
        {
            if (this == null || !isActiveAndEnabled) return;
            onPrice.Invoke(GameIAP.GetPrice(productId, fallbackPrice));
            onOwned.Invoke(IsOwned());
        }

        private bool IsOwned()
        {
            var def = GameIAP.Config != null ? GameIAP.Config.FindProduct(productId) : null;
            if (def == null) return false;
            if (def.type == ProductType.NonConsumable) return GameIAP.OwnsProduct(def.id) || (def.HasEntitlement && GameIAP.HasEntitlement(def.entitlementId));
            if (def.type == ProductType.Subscription) return def.HasEntitlement && GameIAP.HasEntitlement(def.entitlementId);
            return false;
        }

        private void OnProductsUpdated(System.Collections.Generic.IReadOnlyList<ProductInfo> _) => Refresh();
        private void OnEntitlementsChanged(System.Collections.Generic.IReadOnlyList<EntitlementStatus> _) => Refresh();
        private void OnAnyPurchase(PurchaseResult _) => Refresh();
    }
}
