using System;
using System.Collections.Generic;
using System.Text;
using TNGame.IAP;
using UnityEngine;
using UnityEngine.Networking;

namespace TNGame.IAP.Samples
{
    /// <summary>
    /// Validation on YOUR backend. The backend should:
    ///   1. authenticate the player (Authorization header),
    ///   2. call the RevenueCat REST API with your SECRET key (GET /v1/subscribers/{app_user_id}) and confirm the
    ///      transaction belongs to that user,
    ///   3. be idempotent per transactionId (a retry must answer "valid" without granting twice),
    ///   4. optionally grant on the server and return the new balances (server-authoritative mode).
    /// Never put the secret key in the game.
    /// (Xác minh trên server CỦA BẠN. Server cần: 1. xác thực người chơi, 2. gọi RevenueCat REST API bằng khoá SECRET để
    /// xác nhận giao dịch thuộc người chơi, 3. idempotent theo transactionId, 4. tuỳ chọn trao thưởng trên server và trả số dư mới.
    /// Không bao giờ đặt khoá secret trong game.)
    ///
    /// Register in Awake (Đăng ký trong Awake):
    ///   GameIAP.AddValidator(new CustomServerValidator("https://api.mygame.com/iap/verify", () => MyAuth.Token));
    /// </summary>
    public sealed class CustomServerValidator : IPurchaseValidator
    {
        [Serializable]
        private sealed class Body
        {
            public string appUserId;
            public string productId;
            public string productType;
            public string storeProductId;
            public string transactionId;
            public string source;
            public string platform;
            public string store;
            public string purchaseDateUtc;
            public string price;
            public string currency;
            public string googleOriginalJson;
            public string googleSignature;
        }

        [Serializable]
        private sealed class Item
        {
            public string itemId;
            public long amount;
        }

        /// <summary>
        /// Expected JSON (JSON mong đợi):
        /// { "valid": true, "reason": "", "grantedByServer": true,
        ///   "rewards": [{ "itemId": "gem", "amount": 100 }], "balances": [{ "itemId": "gem", "amount": 1300 }] }
        /// </summary>
        [Serializable]
        private sealed class Response
        {
            public bool valid;
            public string reason;
            public bool grantedByServer;
            public List<Item> rewards = new List<Item>();
            public List<Item> balances = new List<Item>();
        }

        private readonly string _url;
        private readonly Func<string> _authToken;

        /// <summary>Extra headers, e.g. API version or game id. (Header bổ sung.)</summary>
        public Dictionary<string, string> Headers { get; } = new Dictionary<string, string>();

        public CustomServerValidator(string url, Func<string> authToken = null)
        {
            _url = url;
            _authToken = authToken;
        }

        public string Name => "MyServer";

        public void Validate(ValidationRequest request, Action<ValidationResult> done)
        {
            var body = new Body
            {
                appUserId = request.AppUserId,
                productId = request.Product.id,
                productType = request.Product.type.ToString(),
                storeProductId = request.StoreProductId,
                transactionId = request.TransactionId,
                source = request.Source.ToString(),
                platform = request.Platform,
                store = request.StoreName,
                purchaseDateUtc = request.PurchaseDateUtc?.ToString("o"),
                price = request.Price?.ToString(System.Globalization.CultureInfo.InvariantCulture),
                currency = request.CurrencyCode,
                googleOriginalJson = request.OriginalJson,
                googleSignature = request.Signature
            };

            var web = new UnityWebRequest(_url, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body))),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 10
            };
            web.SetRequestHeader("Content-Type", "application/json");
            // Same key on every retry so the server can deduplicate. (Cùng khoá mỗi lần thử lại để server lọc trùng.)
            if (!string.IsNullOrEmpty(request.TransactionId)) web.SetRequestHeader("Idempotency-Key", request.TransactionId);
            var token = _authToken?.Invoke();
            if (!string.IsNullOrEmpty(token)) web.SetRequestHeader("Authorization", "Bearer " + token);
            foreach (var h in Headers) web.SetRequestHeader(h.Key, h.Value);

            web.SendWebRequest().completed += _ =>
            {
                try
                {
                    if (web.result != UnityWebRequest.Result.Success)
                    {
                        // Not delivered now, retried later automatically. (Chưa trao, sẽ tự thử lại sau.)
                        done(ValidationResult.Invalid("Server unreachable: " + web.error));
                        return;
                    }

                    var response = JsonUtility.FromJson<Response>(web.downloadHandler.text);
                    if (response == null || !response.valid)
                    {
                        done(ValidationResult.Invalid(response?.reason ?? "Rejected by server"));
                        return;
                    }

                    if (!response.grantedByServer)
                    {
                        done(ValidationResult.Valid());
                        return;
                    }

                    var rewards = new List<Reward>();
                    foreach (var r in response.rewards) rewards.Add(new Reward(r.itemId, r.amount));
                    var balances = new Dictionary<string, long>();
                    foreach (var b in response.balances) balances[b.itemId] = b.amount;
                    done(ValidationResult.GrantedOnServer(rewards, balances));
                }
                finally
                {
                    web.Dispose();
                }
            };
        }
    }
}
