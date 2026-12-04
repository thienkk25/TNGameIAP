using System;
using System.Text;
using TNGame.IAP;
using UnityEngine;
using UnityEngine.Networking;

namespace TNGame.IAP.Samples
{
    /// <summary>
    /// Optional extra validation on YOUR backend. The backend should call the RevenueCat REST API
    /// (GET /v1/subscribers/{app_user_id} with your SECRET key) and confirm the transaction exists.
    /// Never put the secret key in the game.
    /// (Xác minh thêm trên server CỦA BẠN. Server gọi RevenueCat REST API bằng khoá SECRET để xác nhận giao dịch.
    /// Không bao giờ đặt khoá secret trong game.)
    ///
    /// Register (Đăng ký): GameIAP.WhenReady(() => GameIAP.AddValidator(new CustomServerValidator("https://api.mygame.com/iap/verify")));
    /// </summary>
    public sealed class CustomServerValidator : IPurchaseValidator
    {
        [Serializable]
        private sealed class Body
        {
            public string appUserId;
            public string productId;
            public string storeProductId;
            public string transactionId;
            public string source;
        }

        [Serializable]
        private sealed class Response
        {
            public bool valid;
            public string reason;
        }

        private readonly string _url;

        public CustomServerValidator(string url)
        {
            _url = url;
        }

        public string Name => "MyServer";

        public void Validate(ValidationRequest request, Action<ValidationResult> done)
        {
            var body = new Body
            {
                appUserId = request.AppUserId,
                productId = request.Product.id,
                storeProductId = request.StoreProductId,
                transactionId = request.TransactionId,
                source = request.Source.ToString()
            };

            var web = new UnityWebRequest(_url, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body))),
                downloadHandler = new DownloadHandlerBuffer()
            };
            web.SetRequestHeader("Content-Type", "application/json");

            web.SendWebRequest().completed += _ =>
            {
                try
                {
                    if (web.result != UnityWebRequest.Result.Success)
                    {
                        done(ValidationResult.Invalid("Server unreachable: " + web.error));
                        return;
                    }

                    var response = JsonUtility.FromJson<Response>(web.downloadHandler.text);
                    done(response != null && response.valid ? ValidationResult.Valid() : ValidationResult.Invalid(response?.reason ?? "Rejected"));
                }
                finally
                {
                    web.Dispose();
                }
            };
        }
    }
}
