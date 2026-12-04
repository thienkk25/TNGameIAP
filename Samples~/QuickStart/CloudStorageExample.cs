using System;
using System.Collections.Generic;
using TNGame.IAP;
using UnityEngine;

namespace TNGame.IAP.Samples
{
    /// <summary>
    /// Keep inventory, delivery ledger and entitlement cache in your cloud save / backend.
    /// Plug in any async backend (Firebase, PlayFab, REST...) by implementing IAsyncIAPStorage.
    /// The game keeps working offline (local cache) and syncs when the backend is reachable.
    /// (Lưu kho đồ, sổ giao dịch và cache quyền lợi lên cloud save / backend. Cài IAsyncIAPStorage cho backend bất kỳ.
    /// Game vẫn chạy offline nhờ cache local và đồng bộ khi kết nối được.)
    /// </summary>
    public sealed class CloudStorageExample : MonoBehaviour
    {
        private void Awake()
        {
            // Must be set before GameIAP initializes (auto-initialize runs after Awake).
            // (Phải đặt trước khi GameIAP khởi tạo; tự khởi tạo chạy sau Awake.)
            var adapter = new AsyncStorageAdapter(new MyCloudSave());
            adapter.PushFailed += e => Debug.LogWarning("Cloud save failed, will retry: " + e.Message);
            GameIAP.CustomStorage = adapter;
        }

        /// <summary>Replace the bodies with your backend calls. (Thay phần thân bằng lời gọi backend của bạn.)</summary>
        private sealed class MyCloudSave : IAsyncIAPStorage
        {
            public void Load(IReadOnlyList<string> keys, Action<IReadOnlyDictionary<string, string>, Exception> done)
            {
                // e.g. MyBackend.GetValues(keys, values => done(values, null), error => done(null, error));
                done(new Dictionary<string, string>(), null);
            }

            public void Save(IReadOnlyDictionary<string, string> changes, Action<Exception> done)
            {
                // e.g. MyBackend.SetValues(changes /* null value = delete */, () => done(null), error => done(error));
                done(null);
            }
        }
    }
}
