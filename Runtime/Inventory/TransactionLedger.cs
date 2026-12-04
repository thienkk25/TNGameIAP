using System;
using System.Collections.Generic;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>
    /// Remembers which transactions were already delivered so rewards are never granted twice.
    /// (Ghi nhớ giao dịch đã trao để không bao giờ trao thưởng hai lần.)
    /// </summary>
    internal sealed class TransactionLedger
    {
        [Serializable]
        private sealed class Data
        {
            public long createdTicks;
            public List<string> keys = new List<string>();
        }

        private readonly IIAPStorage _storage;
        private readonly Func<DateTime> _clock;
        private readonly HashSet<string> _keys = new HashSet<string>();
        private Data _data;

        public TransactionLedger(IIAPStorage storage, Func<DateTime> clock = null)
        {
            _storage = storage;
            _clock = clock ?? (() => DateTime.UtcNow);
            Load();
        }

        /// <summary>When this device started tracking purchases. Older transactions are never auto-recovered. (Thời điểm bắt đầu theo dõi.)</summary>
        public DateTime CreatedUtc => new DateTime(_data.createdTicks, DateTimeKind.Utc);

        public bool Contains(string key)
        {
            return !string.IsNullOrEmpty(key) && _keys.Contains(key);
        }

        /// <param name="flush">false = caller flushes storage itself (atomic with inventory). (false = nơi gọi tự lưu.)</param>
        public void Add(string key, bool flush = true)
        {
            if (string.IsNullOrEmpty(key) || !_keys.Add(key)) return;
            _data.keys.Add(key);
            Persist(flush);
        }

        public void Remove(string key)
        {
            if (!_keys.Remove(key)) return;
            _data.keys.Remove(key);
            Persist();
        }

        public void Clear()
        {
            _keys.Clear();
            _data = new Data { createdTicks = _clock().Ticks };
            Persist();
        }

        public static string ForTransaction(string transactionId)
        {
            return "tx:" + transactionId;
        }

        public static string ForProduct(string productId)
        {
            return "nc:" + productId;
        }

        private void Load()
        {
            var json = _storage.GetString(StorageKeys.Ledger);
            _data = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Data>(json);
            if (_data == null)
            {
                _data = new Data { createdTicks = _clock().Ticks };
                Persist();
            }

            _keys.Clear();
            foreach (var k in _data.keys) _keys.Add(k);
        }

        private void Persist(bool flush = true)
        {
            _storage.SetString(StorageKeys.Ledger, JsonUtility.ToJson(_data));
            if (flush) _storage.Save();
        }
    }
}
