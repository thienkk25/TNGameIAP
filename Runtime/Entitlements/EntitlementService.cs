using System;
using System.Collections.Generic;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>
    /// Entitlements = what the player is allowed to use (VIP, no ads, premium pass...).
    /// Sources: RevenueCat (the store) plus optional sources such as your own server (<see cref="IEntitlementProvider"/>
    /// or <see cref="SetExternal"/>). The last known state is cached so it also works offline.
    /// (Quyền lợi = những gì người chơi được dùng (VIP, gỡ quảng cáo, premium...). Nguồn: RevenueCat cộng các nguồn
    /// tuỳ chọn như server của bạn. Trạng thái cuối cùng được cache để dùng được khi offline.)
    /// </summary>
    public sealed class EntitlementService
    {
        /// <summary>Source name used for store (RevenueCat) entitlements. (Tên nguồn cho quyền lợi từ store.)</summary>
        public const string StoreSource = "store";

        [Serializable]
        private sealed class SourceCache
        {
            public string source;
            public List<EntitlementStatus> items = new List<EntitlementStatus>();
        }

        [Serializable]
        private sealed class Cache
        {
            public long syncedTicks;
            public List<EntitlementStatus> items = new List<EntitlementStatus>();
            public List<SourceCache> external = new List<SourceCache>();
        }

        private readonly IIAPStorage _storage;
        private readonly Func<DateTime> _clock;
        private readonly Dictionary<string, EntitlementStatus> _store = new Dictionary<string, EntitlementStatus>();
        private readonly Dictionary<string, Dictionary<string, EntitlementStatus>> _external = new Dictionary<string, Dictionary<string, EntitlementStatus>>();
        private readonly HashSet<string> _lastActive = new HashSet<string>();

        /// <summary>Raised after every refresh. (Sau mỗi lần làm mới.)</summary>
        public event Action<IReadOnlyList<EntitlementStatus>> Changed;

        /// <summary>(entitlementId, isActive) when one entitlement turns on/off. (Khi một quyền lợi bật/tắt.)</summary>
        public event Action<string, bool> EntitlementChanged;

        internal EntitlementService(IIAPStorage storage, Func<DateTime> clock = null)
        {
            _storage = storage;
            _clock = clock ?? (() => DateTime.UtcNow);
            LoadCache();
        }

        /// <summary>UTC time of the last successful sync with the store, null if never. (Lần đồng bộ cuối với store.)</summary>
        public DateTime? LastSyncUtc { get; private set; }

        /// <summary>True when store data comes from the offline cache, not from a fresh response. (Dữ liệu store đang lấy từ cache.)</summary>
        public bool IsFromCache { get; private set; }

        /// <summary>Is the entitlement active right now from any source (also checks expiration offline)? (Quyền lợi có đang hiệu lực?)</summary>
        public bool IsActive(string entitlementId)
        {
            if (entitlementId == null) return false;
            var now = _clock();
            if (_store.TryGetValue(entitlementId, out var s) && s.IsActiveAt(now)) return true;
            foreach (var source in _external.Values)
            {
                if (source.TryGetValue(entitlementId, out var e) && e.IsActiveAt(now)) return true;
            }

            return false;
        }

        /// <summary>True while the player owns a product ticked "Is Vip". (Đúng khi người chơi sở hữu sản phẩm được tick "Is Vip".)</summary>
        public bool IsVip => IsActive(VipResolver.VipId);

        /// <summary>
        /// Best status across sources: an active one with the latest expiration (lifetime wins).
        /// (Trạng thái tốt nhất giữa các nguồn: đang hoạt động và hết hạn muộn nhất, vĩnh viễn được ưu tiên.)
        /// </summary>
        public EntitlementStatus Get(string entitlementId)
        {
            if (entitlementId == null) return null;
            var now = _clock();
            EntitlementStatus best = null;
            foreach (var candidate in Candidates(entitlementId))
            {
                if (best == null || Better(candidate, best, now)) best = candidate;
            }

            return best;
        }

        /// <summary>Status of an entitlement from one source only ("store" or a provider name). (Trạng thái từ một nguồn.)</summary>
        public EntitlementStatus GetFromSource(string source, string entitlementId)
        {
            if (source == StoreSource) return _store.TryGetValue(entitlementId, out var s) ? s : null;
            return _external.TryGetValue(source, out var map) && map.TryGetValue(entitlementId, out var e) ? e : null;
        }

        public IReadOnlyList<EntitlementStatus> All
        {
            get
            {
                var list = new List<EntitlementStatus>();
                foreach (var id in AllIds()) list.Add(Get(id));
                return list;
            }
        }

        public IReadOnlyList<EntitlementStatus> Active
        {
            get
            {
                var list = new List<EntitlementStatus>();
                foreach (var id in AllIds())
                {
                    if (IsActive(id)) list.Add(Get(id));
                }

                return list;
            }
        }

        /// <summary>
        /// Replace the entitlements of an external source (e.g. from your login response). Pass an empty list to clear.
        /// (Thay quyền lợi của một nguồn ngoài, ví dụ từ phản hồi đăng nhập. Truyền danh sách rỗng để xoá.)
        /// </summary>
        public void SetExternal(string source, IEnumerable<EntitlementStatus> entitlements)
        {
            if (string.IsNullOrEmpty(source)) throw new ArgumentException("Source name is required.", nameof(source));
            if (source == StoreSource) throw new ArgumentException("'" + StoreSource + "' is reserved for RevenueCat.", nameof(source));

            var map = new Dictionary<string, EntitlementStatus>();
            if (entitlements != null)
            {
                foreach (var e in entitlements)
                {
                    if (e == null || string.IsNullOrEmpty(e.Id)) continue;
                    if (!map.TryGetValue(e.Id, out var existing) || Better(e, existing, _clock())) map[e.Id] = e;
                }
            }

            if (map.Count == 0) _external.Remove(source);
            else _external[source] = map;
            SaveCache();
            RaiseDiff(true);
        }

        /// <summary>Remove one external source, or all when null (e.g. on log out). (Xoá một nguồn ngoài, hoặc tất cả khi null.)</summary>
        public void ClearExternal(string source = null)
        {
            if (source == null) _external.Clear();
            else _external.Remove(source);
            SaveCache();
            RaiseDiff(true);
        }

        public IReadOnlyCollection<string> ExternalSources => _external.Keys;

        internal DateTime Now => _clock();

        /// <summary>
        /// Re-evaluates expirations (e.g. call from a timer while offline) and raises events for expired ones.
        /// (Kiểm tra lại hạn dùng, ví dụ gọi định kỳ khi offline, và phát sự kiện cho quyền lợi đã hết hạn.)
        /// </summary>
        public void CheckExpirations()
        {
            RaiseDiff();
        }

        /// <summary>Clears the offline cache of every source. (Xoá cache offline của mọi nguồn.)</summary>
        public void ClearCache()
        {
            _store.Clear();
            _external.Clear();
            LastSyncUtc = null;
            _storage.DeleteKey(StorageKeys.Entitlements);
            _storage.Save();
            RaiseDiff();
        }

        internal void Apply(CustomerSnapshot snapshot, EntitlementStatus vip = null)
        {
            if (snapshot == null) return;
            _store.Clear();
            foreach (var e in snapshot.Entitlements)
            {
                if (e != null && !string.IsNullOrEmpty(e.Id)) _store[e.Id] = e;
            }

            // VIP from products ticked "Is Vip". (VIP từ các sản phẩm được tick "Is Vip".)
            if (vip != null) _store[VipResolver.VipId] = vip;

            LastSyncUtc = _clock();
            IsFromCache = false;
            SaveCache();
            RaiseDiff(true);
        }

        internal void Reload()
        {
            _store.Clear();
            _external.Clear();
            LoadCache(false);
            RaiseDiff(true);
        }

        internal static long ReadSyncedTicks(string json)
        {
            if (string.IsNullOrEmpty(json)) return 0;
            try
            {
                var cache = JsonUtility.FromJson<Cache>(json);
                return cache?.syncedTicks ?? 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        // ------------------------------------------------------------------ internals

        private IEnumerable<EntitlementStatus> Candidates(string id)
        {
            if (_store.TryGetValue(id, out var s)) yield return s;
            foreach (var source in _external.Values)
            {
                if (source.TryGetValue(id, out var e)) yield return e;
            }
        }

        private HashSet<string> AllIds()
        {
            var ids = new HashSet<string>(_store.Keys);
            foreach (var source in _external.Values) ids.UnionWith(source.Keys);
            return ids;
        }

        private static bool Better(EntitlementStatus a, EntitlementStatus b, DateTime now)
        {
            var aActive = a.IsActiveAt(now);
            var bActive = b.IsActiveAt(now);
            if (aActive != bActive) return aActive;
            if (a.IsLifetime != b.IsLifetime) return a.IsLifetime;
            return (a.ExpirationDateUtc ?? DateTime.MinValue) > (b.ExpirationDateUtc ?? DateTime.MinValue);
        }

        private void RaiseDiff(bool forceChanged = false)
        {
            var nowActive = new HashSet<string>();
            foreach (var id in AllIds())
            {
                if (IsActive(id)) nowActive.Add(id);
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

        private void LoadCache(bool primeLastActive = true)
        {
            var json = _storage.GetString(StorageKeys.Entitlements);
            var cache = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Cache>(json);
            if (cache == null) return;
            foreach (var e in cache.items)
            {
                if (e != null && !string.IsNullOrEmpty(e.Id)) _store[e.Id] = e;
            }

            if (cache.external != null)
            {
                foreach (var src in cache.external)
                {
                    if (src == null || string.IsNullOrEmpty(src.source)) continue;
                    var map = new Dictionary<string, EntitlementStatus>();
                    foreach (var e in src.items)
                    {
                        if (e != null && !string.IsNullOrEmpty(e.Id)) map[e.Id] = e;
                    }

                    if (map.Count > 0) _external[src.source] = map;
                }
            }

            LastSyncUtc = cache.syncedTicks == 0 ? (DateTime?)null : new DateTime(cache.syncedTicks, DateTimeKind.Utc);
            IsFromCache = true;
            if (!primeLastActive) return;
            foreach (var id in AllIds())
            {
                if (IsActive(id)) _lastActive.Add(id);
            }
        }

        private void SaveCache()
        {
            var cache = new Cache { syncedTicks = LastSyncUtc?.Ticks ?? 0 };
            cache.items.AddRange(_store.Values);
            foreach (var kv in _external)
            {
                var src = new SourceCache { source = kv.Key };
                src.items.AddRange(kv.Value.Values);
                cache.external.Add(src);
            }

            _storage.SetString(StorageKeys.Entitlements, JsonUtility.ToJson(cache));
            _storage.Save();
        }
    }
}
