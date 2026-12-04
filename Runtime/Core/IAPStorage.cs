using System.Collections.Generic;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>
    /// Key/value persistence used for the inventory, transaction ledger and entitlement cache.
    /// Replace it to save into your own save system / cloud save.
    /// (Lưu trữ key/value cho kho đồ, sổ giao dịch và cache quyền lợi. Thay bằng hệ thống save của bạn nếu muốn.)
    /// </summary>
    public interface IIAPStorage
    {
        string GetString(string key, string defaultValue = null);
        void SetString(string key, string value);
        void DeleteKey(string key);
        void Save();
    }

    /// <summary>Default storage backed by PlayerPrefs. (Lưu trữ mặc định dùng PlayerPrefs.)</summary>
    public sealed class PlayerPrefsStorage : IIAPStorage
    {
        public string GetString(string key, string defaultValue = null)
        {
            return PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : defaultValue;
        }

        public void SetString(string key, string value)
        {
            PlayerPrefs.SetString(key, value);
        }

        public void DeleteKey(string key)
        {
            PlayerPrefs.DeleteKey(key);
        }

        public void Save()
        {
            PlayerPrefs.Save();
        }
    }

    /// <summary>In-memory storage, useful for tests. (Lưu trữ trong bộ nhớ, dùng cho test.)</summary>
    public sealed class MemoryStorage : IIAPStorage
    {
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>();

        public string GetString(string key, string defaultValue = null)
        {
            return _values.TryGetValue(key, out var v) ? v : defaultValue;
        }

        public void SetString(string key, string value)
        {
            _values[key] = value;
        }

        public void DeleteKey(string key)
        {
            _values.Remove(key);
        }

        public void Save()
        {
        }
    }

    internal static class StorageKeys
    {
        public const string Prefix = "tngame.iap.";
        public const string Inventory = Prefix + "inventory";
        public const string Ledger = Prefix + "ledger";
        public const string Entitlements = Prefix + "entitlements";
        public const string MockState = Prefix + "mock.state";
        public const string SyncDirty = Prefix + "sync.dirty";

        /// <summary>Keys mirrored to remote storage (the mock state stays local). (Các key được đồng bộ lên lưu trữ từ xa.)</summary>
        public static readonly string[] Synced = { Inventory, Ledger, Entitlements };
    }
}
