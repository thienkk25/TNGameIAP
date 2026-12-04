using System;
using System.Collections.Generic;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>
    /// Entitlements = what the player is allowed to use (VIP, no ads, premium pass...).
    /// The source of truth is RevenueCat; the last known state is cached so it also works offline.
    /// (Quyền lợi = những gì người chơi được dùng (VIP, gỡ quảng cáo, premium...). Nguồn chuẩn là RevenueCat;
    /// trạng thái cuối cùng được cache để dùng được khi offline.)
    /// </summary>
    public sealed class EntitlementService
    {
        [Serializable]
        private sealed class Cache
        {
            public long syncedTicks;
            public List<EntitlementStatus> items = new List<EntitlementStatus>();
        }

        private readonly IIAPStorage _storage;
        private readonly Func<DateTime> _clock;
        private readonly string _vipId;
        private readonly Dictionary<string, EntitlementStatus> _items = new Dictionary<string, EntitlementStatus>();
        private readonly HashSet<string> _lastActive = new HashSet<string>();

        /// <summary>Raised after every refresh that changed something. (Sau mỗi lần làm mới có thay đổi.)</summary>
        public event Action<IReadOnlyList<EntitlementStatus>> Changed;

        /// <summary>(entitlementId, isActive) when one entitlement turns on/off. (Khi một quyền lợi bật/tắt.)</summary>
        public event Action<string, bool> EntitlementChanged;

        internal EntitlementService(IIAPStorage storage, string vipEntitlementId, Func<DateTime> clock = null)
        {
            _storage = storage;
            _vipId = vipEntitlementId;
            _clock = clock ?? (() => DateTime.UtcNow);
            LoadCache();
        }

        /// <summary>UTC time of the last successful sync with the store, null if never. (Lần đồng bộ cuối.)</summary>
        public DateTime? LastSyncUtc { get; private set; }

        /// <summary>True when the data comes from the offline cache, not from a fresh store response. (Dữ liệu đang lấy từ cache.)</summary>
        public bool IsFromCache { get; private set; }

        /// <summary>Is the entitlement active right now (also checks expiration offline)? (Quyền lợi có đang hiệu lực?)</summary>
        public bool IsActive(string entitlementId)
        {
            return entitlementId != null && _items.TryGetValue(entitlementId, out var e) && e.IsActiveAt(_clock());
        }

        /// <summary>Shortcut for the VIP entitlement configured in IAPConfig. (Lối tắt cho quyền lợi VIP.)</summary>
        public bool IsVip => IsActive(_vipId);

        public EntitlementStatus Get(string entitlementId)
        {
            return entitlementId != null && _items.TryGetValue(entitlementId, out var e) ? e : null;
        }

        public IReadOnlyList<EntitlementStatus> All => new List<EntitlementStatus>(_items.Values);

        public IReadOnlyList<EntitlementStatus> Active
        {
            get
            {
                var now = _clock();
                var list = new List<EntitlementStatus>();
                foreach (var e in _items.Values)
                {
                    if (e.IsActiveAt(now)) list.Add(e);
                }

                return list;
            }
        }

        /// <summary>
        /// Re-evaluates expirations (e.g. call from a timer while offline) and raises events for expired ones.
        /// (Kiểm tra lại hạn dùng, ví dụ gọi định kỳ khi offline, và phát sự kiện cho quyền lợi đã hết hạn.)
        /// </summary>
        public void CheckExpirations()
        {
            RaiseDiff();
        }

        /// <summary>Clears the offline cache (e.g. on log out). (Xoá cache offline.)</summary>
        public void ClearCache()
        {
            _items.Clear();
            LastSyncUtc = null;
            _storage.DeleteKey(StorageKeys.Entitlements);
            _storage.Save();
            RaiseDiff();
        }

        internal void Apply(CustomerSnapshot snapshot)
        {
            if (snapshot == null) return;
            _items.Clear();
            foreach (var e in snapshot.Entitlements)
            {
                if (e != null && !string.IsNullOrEmpty(e.Id)) _items[e.Id] = e;
            }

            LastSyncUtc = _clock();
            IsFromCache = false;
            SaveCache();
            RaiseDiff(true);
        }

        private void RaiseDiff(bool forceChanged = false)
        {
            var now = _clock();
            var nowActive = new HashSet<string>();
            foreach (var e in _items.Values)
            {
                if (e.IsActiveAt(now)) nowActive.Add(e.Id);
            }

            var changedIds = new List<KeyValuePair<string, bool>>();
            foreach (var id in nowActive)
            {
                if (!_lastActive.Contains(id)) changedIds.Add(new KeyValuePair<string, bool>(id, true));
            }

            foreach (var id in _lastActive)
            {
                if (!nowActive.Contains(id)) changedIds.Add(new KeyValuePair<string, bool>(id, false));
            }

            _lastActive.Clear();
            _lastActive.UnionWith(nowActive);

            foreach (var kv in changedIds)
            {
                IAPLog.Info("Entitlement " + kv.Key + (kv.Value ? " ACTIVE" : " inactive"));
                try
                {
                    EntitlementChanged?.Invoke(kv.Key, kv.Value);
                }
                catch (Exception ex)
                {
                    IAPLog.Exception(ex, "EntitlementChanged");
                }
            }

            if (changedIds.Count == 0 && !forceChanged) return;
            try
            {
                Changed?.Invoke(All);
            }
            catch (Exception ex)
            {
                IAPLog.Exception(ex, "EntitlementsChanged");
            }
        }

        private void LoadCache()
        {
            var json = _storage.GetString(StorageKeys.Entitlements);
            var cache = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Cache>(json);
            if (cache == null) return;
            foreach (var e in cache.items)
            {
                if (e != null && !string.IsNullOrEmpty(e.Id)) _items[e.Id] = e;
            }

            LastSyncUtc = cache.syncedTicks == 0 ? (DateTime?)null : new DateTime(cache.syncedTicks, DateTimeKind.Utc);
            IsFromCache = true;
            var now = _clock();
            foreach (var e in _items.Values)
            {
                if (e.IsActiveAt(now)) _lastActive.Add(e.Id);
            }
        }

        private void SaveCache()
        {
            var cache = new Cache { syncedTicks = LastSyncUtc?.Ticks ?? 0 };
            cache.items.AddRange(_items.Values);
            _storage.SetString(StorageKeys.Entitlements, JsonUtility.ToJson(cache));
            _storage.Save();
        }
    }
}
