using System;
using System.Collections.Generic;
using TNGame.IAP;
using UnityEngine;
using UnityEngine.Networking;

namespace TNGame.IAP.Samples
{
    /// <summary>
    /// Entitlements granted by YOUR server (event VIP, gifts, compensation). Merged with RevenueCat:
    /// GameIAP.IsVip is true if your server returns an active "vip" entitlement or the player owns a VIP product.
    /// (Quyền lợi do server CỦA BẠN cấp (VIP event, quà, đền bù). Gộp với RevenueCat: GameIAP.IsVip đúng nếu một trong hai nguồn có.)
    ///
    /// Register in Awake (Đăng ký trong Awake):
    ///   GameIAP.AddEntitlementProvider(new ServerEntitlementProvider("https://api.mygame.com/entitlements", () => MyAuth.Token));
    ///
    /// Expected JSON (JSON mong đợi):
    /// { "items": [ { "id": "vip", "active": true, "expiresUtc": "2026-12-31T00:00:00Z" },
    ///              { "id": "no_ads", "active": true, "expiresUtc": "" } ] }   // empty = lifetime (trống = vĩnh viễn)
    /// </summary>
    public sealed class ServerEntitlementProvider : IEntitlementProvider
    {
        [Serializable]
        private sealed class Item
        {
            public string id;
            public bool active;
            public string expiresUtc;
        }

        [Serializable]
        private sealed class Response
        {
            public List<Item> items = new List<Item>();
        }

        private readonly string _url;
        private readonly Func<string> _authToken;

        public ServerEntitlementProvider(string url, Func<string> authToken = null)
        {
            _url = url;
            _authToken = authToken;
        }

        public string Name => "MyServer";

        public void Fetch(string appUserId, Action<IReadOnlyList<EntitlementStatus>, IAPError> done)
        {
            var web = UnityWebRequest.Get(_url + "?appUserId=" + UnityWebRequest.EscapeURL(appUserId ?? string.Empty));
            web.timeout = 10;
            var token = _authToken?.Invoke();
            if (!string.IsNullOrEmpty(token)) web.SetRequestHeader("Authorization", "Bearer " + token);

            web.SendWebRequest().completed += _ =>
            {
                try
                {
                    if (web.result != UnityWebRequest.Result.Success)
                    {
                        done(null, new IAPError(IAPErrorCode.NetworkError, web.error));
                        return;
                    }

                    var response = JsonUtility.FromJson<Response>(web.downloadHandler.text);
                    var list = new List<EntitlementStatus>();
                    foreach (var item in response.items)
                    {
                        DateTime? expires = null;
                        if (!string.IsNullOrEmpty(item.expiresUtc) && DateTime.TryParse(item.expiresUtc, null,
                                System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var d))
                            expires = d;
                        list.Add(new EntitlementStatus(item.id, item.active, null, expires, store: "SERVER"));
                    }

                    done(list, null);
                }
                catch (Exception e)
                {
                    done(null, new IAPError(IAPErrorCode.Unknown, "Bad server response: " + e.Message));
                }
                finally
                {
                    web.Dispose();
                }
            };
        }
    }
}
