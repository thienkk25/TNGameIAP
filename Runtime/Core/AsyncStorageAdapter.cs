using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>
    /// Asynchronous remote storage: your backend, cloud save, Firebase, PlayFab…
    /// Wrap it in <see cref="AsyncStorageAdapter"/> to use it with TNGame IAP.
    /// (Lưu trữ từ xa bất đồng bộ: backend, cloud save, Firebase, PlayFab… Bọc bằng AsyncStorageAdapter để dùng.)
    /// </summary>
    public interface IAsyncIAPStorage
    {
        /// <summary>
        /// Load the given keys. Missing keys may be absent from the result. Pass an exception on failure.
        /// (Tải các key. Key không có thì bỏ qua. Lỗi thì truyền exception.)
        /// </summary>
        void Load(IReadOnlyList<string> keys, Action<IReadOnlyDictionary<string, string>, Exception> done);

        /// <summary>
        /// Save changed keys; a null value means delete. Pass an exception on failure (it will be retried).
        /// (Lưu các key thay đổi; giá trị null = xoá. Lỗi thì truyền exception, sẽ được thử lại.)
        /// </summary>
        void Save(IReadOnlyDictionary<string, string> changes, Action<Exception> done);
    }

    /// <summary>
    /// Storage that must load its data before IAPManager reads it. IAPManager calls <see cref="Preload"/>
    /// at the start of Initialize. (Lưu trữ cần tải dữ liệu trước khi IAPManager đọc; được gọi đầu Initialize.)
    /// </summary>
    public interface IPreloadableStorage
    {
        void Preload(Action<IAPError> done);
    }

    /// <summary>
    /// Makes an <see cref="IAsyncIAPStorage"/> usable as <see cref="IIAPStorage"/>: reads and writes go to a local
    /// cache (PlayerPrefs by default) so the game works offline, and changes are pushed to the remote storage.
    /// On start, remote and local data are merged: the transaction ledger is a union (nothing is ever delivered twice),
    /// entitlements keep the newest sync, other keys prefer remote unless the local change was never uploaded.
    /// (Biến IAsyncIAPStorage thành IIAPStorage: đọc/ghi qua cache local (mặc định PlayerPrefs) để chơi offline,
    /// thay đổi được đẩy lên từ xa. Khi khởi động, dữ liệu local và từ xa được gộp: sổ giao dịch lấy hợp,
    /// quyền lợi lấy bản đồng bộ mới nhất, key khác ưu tiên từ xa trừ khi thay đổi local chưa được đẩy lên.)
    /// </summary>
    public sealed class AsyncStorageAdapter : IIAPStorage, IPreloadableStorage
    {
        [Serializable]
        private sealed class DirtyList
        {
            public List<string> keys = new List<string>();
        }

        private readonly IAsyncIAPStorage _remote;
        private readonly IIAPStorage _local;
        private readonly HashSet<string> _synced;
        private readonly HashSet<string> _dirty = new HashSet<string>();
        private bool _pushing;
        private bool _pushAgain;

        /// <summary>
        /// Optional conflict resolver (key, local, remote) → value to keep. Return null to fall back to the default rule.
        /// (Bộ giải quyết xung đột tuỳ chọn (key, local, remote) → giá trị giữ lại. Trả null để dùng quy tắc mặc định.)
        /// </summary>
        public Func<string, string, string, string> Resolver { get; set; }

        /// <summary>True after a successful preload. (Đúng sau khi tải từ xa thành công.)</summary>
        public bool IsRemoteLoaded { get; private set; }

        /// <summary>Raised when a push to the remote storage fails (it is retried on the next save). (Khi đẩy lên thất bại.)</summary>
        public event Action<Exception> PushFailed;

        /// <param name="remote">Your remote storage. (Lưu trữ từ xa của bạn.)</param>
        /// <param name="localCache">Local cache, default PlayerPrefs. (Cache local, mặc định PlayerPrefs.)</param>
        public AsyncStorageAdapter(IAsyncIAPStorage remote, IIAPStorage localCache = null)
        {
            _remote = remote ?? throw new ArgumentNullException(nameof(remote));
            _local = localCache ?? new PlayerPrefsStorage();
            _synced = new HashSet<string>(StorageKeys.Synced);
            LoadDirty();
        }

        // ------------------------------------------------------------------ IIAPStorage (local, synchronous)

        public string GetString(string key, string defaultValue = null)
        {
            return _local.GetString(key, defaultValue);
        }

        public void SetString(string key, string value)
        {
            _local.SetString(key, value);
            MarkDirty(key);
        }

        public void DeleteKey(string key)
        {
            _local.DeleteKey(key);
            MarkDirty(key);
        }

        public void Save()
        {
            SaveDirty();
            _local.Save();
            Push();
        }

        // ------------------------------------------------------------------ preload / merge

        public void Preload(Action<IAPError> done)
        {
            var context = SynchronizationContext.Current;
            var keys = new List<string>(_synced);
            try
            {
                _remote.Load(keys, (values, error) => OnMain(context, () =>
                {
                    if (error != null)
                    {
                        IAPLog.Warning("Remote storage load failed, using local cache: " + error.Message);
                        done?.Invoke(new IAPError(IAPErrorCode.NetworkError, "Remote storage load failed: " + error.Message));
                        return;
                    }

                    Merge(keys, values);
                    IsRemoteLoaded = true;
                    done?.Invoke(null);
                }));
            }
            catch (Exception e)
            {
                IAPLog.Exception(e, "IAsyncIAPStorage.Load");
                done?.Invoke(new IAPError(IAPErrorCode.NetworkError, "Remote storage load threw: " + e.Message));
            }
        }

        private void Merge(List<string> keys, IReadOnlyDictionary<string, string> remoteValues)
        {
            foreach (var key in keys)
            {
                string remote = null;
                if (remoteValues != null) remoteValues.TryGetValue(key, out remote);
                var local = _local.GetString(key);
                var merged = Resolver?.Invoke(key, local, remote) ?? DefaultResolve(key, local, remote, _dirty.Contains(key));

                if (merged != local)
                {
                    if (merged == null) _local.DeleteKey(key);
                    else _local.SetString(key, merged);
                }

                if (merged != remote) _dirty.Add(key);
                else _dirty.Remove(key);
            }

            SaveDirty();
            _local.Save();
            Push();
        }

        /// <summary>Default merge rule, public so custom resolvers can reuse it. (Quy tắc gộp mặc định.)</summary>
        public static string DefaultResolve(string key, string local, string remote, bool localHasUnsyncedChanges)
        {
            if (string.IsNullOrEmpty(remote)) return local;
            if (string.IsNullOrEmpty(local)) return remote;
            if (key == StorageKeys.Ledger) return TransactionLedger.MergeJson(local, remote);
            if (key == StorageKeys.Entitlements)
                return EntitlementService.ReadSyncedTicks(local) >= EntitlementService.ReadSyncedTicks(remote) ? local : remote;
            return localHasUnsyncedChanges ? local : remote;
        }

        // ------------------------------------------------------------------ push

        private void MarkDirty(string key)
        {
            if (_synced.Contains(key)) _dirty.Add(key);
        }

        private void Push()
        {
            if (_dirty.Count == 0) return;
            if (_pushing)
            {
                _pushAgain = true;
                return;
            }

            _pushing = true;
            var changes = new Dictionary<string, string>();
            foreach (var key in _dirty) changes[key] = _local.GetString(key);
            _dirty.Clear();
            SaveDirty();

            var context = SynchronizationContext.Current;
            void Finished(Exception error)
            {
                _pushing = false;
                if (error != null)
                {
                    foreach (var key in changes.Keys) _dirty.Add(key);
                    SaveDirty();
                    _local.Save();
                    IAPLog.Warning("Remote storage save failed, will retry on next save: " + error.Message);
                    try
                    {
                        PushFailed?.Invoke(error);
                    }
                    catch (Exception e)
                    {
                        IAPLog.Exception(e, "PushFailed");
                    }

                    return;
                }

                if (_pushAgain)
                {
                    _pushAgain = false;
                    Push();
                }
            }

            try
            {
                _remote.Save(changes, error => OnMain(context, () => Finished(error)));
            }
            catch (Exception e)
            {
                Finished(e);
            }
        }

        /// <summary>Push pending changes now, e.g. when the app is paused. (Đẩy thay đổi ngay, ví dụ khi app tạm dừng.)</summary>
        public void Flush()
        {
            Push();
        }

        public bool HasUnsyncedChanges => _dirty.Count > 0 || _pushing;

        // ------------------------------------------------------------------ helpers

        private void LoadDirty()
        {
            var json = _local.GetString(StorageKeys.SyncDirty);
            var list = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<DirtyList>(json);
            if (list == null) return;
            foreach (var k in list.keys) _dirty.Add(k);
        }

        private void SaveDirty()
        {
            var list = new DirtyList();
            list.keys.AddRange(_dirty);
            _local.SetString(StorageKeys.SyncDirty, JsonUtility.ToJson(list));
        }

        /// <summary>Runs the callback on the Unity main thread even if the backend answers on another thread. (Chạy callback trên main thread.)</summary>
        private static void OnMain(SynchronizationContext context, Action action)
        {
            if (context == null || SynchronizationContext.Current == context)
            {
                action();
                return;
            }

            context.Post(_ => action(), null);
        }
    }
}
