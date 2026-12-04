using System;
using System.Collections.Generic;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>A reward delivered to the player. (Phần thưởng đã trao cho người chơi.)</summary>
    public sealed class RewardGrant
    {
        public string ItemId { get; }
        public long Amount { get; }
        public ProductDefinition Product { get; }
        public string TransactionId { get; }
        public PurchaseSource Source { get; }

        public RewardGrant(string itemId, long amount, ProductDefinition product, string transactionId, PurchaseSource source)
        {
            ItemId = itemId;
            Amount = amount;
            Product = product;
            TransactionId = transactionId;
            Source = source;
        }
    }

    /// <summary>
    /// Plug your own economy in: when set, purchased rewards go to this handler instead of the built-in balances.
    /// (Gắn hệ thống kinh tế riêng: khi đặt, thưởng mua được sẽ chuyển cho handler này thay vì kho có sẵn.)
    /// </summary>
    public interface IRewardHandler
    {
        void Grant(RewardGrant grant);
    }

    /// <summary>
    /// Inventory: balances of items such as gems/coins and ownership of non-consumables.
    /// Grants are idempotent (keyed by transaction id) so a purchase is never delivered twice.
    /// (Kho đồ: số dư vật phẩm như kim cương/xu và sở hữu sản phẩm vĩnh viễn. Trao thưởng không bao giờ bị lặp.)
    /// </summary>
    public sealed class InventoryService
    {
        [Serializable]
        private sealed class Entry
        {
            public string id;
            public long amount;
        }

        [Serializable]
        private sealed class Data
        {
            public List<Entry> items = new List<Entry>();
            public List<string> ownedProducts = new List<string>();
        }

        private readonly IIAPStorage _storage;
        private readonly TransactionLedger _ledger;
        private readonly Dictionary<string, long> _balances = new Dictionary<string, long>();
        private readonly HashSet<string> _owned = new HashSet<string>();

        /// <summary>(itemId, newBalance) whenever a balance changes. (Khi số dư thay đổi.)</summary>
        public event Action<string, long> ItemChanged;

        /// <summary>Every reward delivered from a purchase/restore. (Mỗi phần thưởng được trao.)</summary>
        public event Action<RewardGrant> RewardGranted;

        /// <summary>Optional bridge to your own economy. (Cầu nối tới hệ thống kinh tế của bạn.)</summary>
        public IRewardHandler RewardHandler { get; set; }

        internal InventoryService(IIAPStorage storage, Func<DateTime> clock = null)
        {
            _storage = storage;
            _ledger = new TransactionLedger(storage, clock);
            Load();
        }

        internal TransactionLedger Ledger => _ledger;

        // ------------------------------------------------------------------ public API

        /// <summary>Current amount of an item. (Số lượng hiện có.)</summary>
        public long Get(string itemId)
        {
            return itemId != null && _balances.TryGetValue(itemId, out var v) ? v : 0;
        }

        public bool Has(string itemId, long amount = 1)
        {
            return Get(itemId) >= amount;
        }

        /// <summary>All balances. (Toàn bộ số dư.)</summary>
        public IReadOnlyDictionary<string, long> All => _balances;

        /// <summary>True if a non-consumable product was delivered on this device/account. (Đã sở hữu sản phẩm vĩnh viễn.)</summary>
        public bool OwnsProduct(string productId)
        {
            return productId != null && _owned.Contains(productId);
        }

        /// <summary>Add (or remove with negative amount) items, e.g. daily reward. (Cộng/trừ vật phẩm.)</summary>
        public void Add(string itemId, long amount)
        {
            if (string.IsNullOrEmpty(itemId) || amount == 0) return;
            var value = Math.Max(0, Get(itemId) + amount);
            SetInternal(itemId, value, true);
        }

        /// <summary>Spend items if the player has enough. (Tiêu vật phẩm nếu đủ.)</summary>
        public bool TrySpend(string itemId, long amount)
        {
            if (amount <= 0) return true;
            if (!Has(itemId, amount)) return false;
            SetInternal(itemId, Get(itemId) - amount, true);
            return true;
        }

        public void Set(string itemId, long amount)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            SetInternal(itemId, Math.Max(0, amount), true);
        }

        /// <summary>
        /// Debug only: wipes balances, owned products and the transaction ledger on this device.
        /// (Chỉ để debug: xoá số dư, sản phẩm sở hữu và sổ giao dịch trên máy.)
        /// </summary>
        public void ResetLocalData()
        {
            var keys = new List<string>(_balances.Keys);
            _balances.Clear();
            _owned.Clear();
            _ledger.Clear();
            Persist();
            foreach (var k in keys) SafeInvokeItemChanged(k, 0);
        }

        // ------------------------------------------------------------------ purchase delivery

        internal static string LedgerKey(ProductDefinition product, string transactionId)
        {
            return product.type == ProductType.NonConsumable
                ? TransactionLedger.ForProduct(product.id)
                : TransactionLedger.ForTransaction(transactionId);
        }

        internal bool IsDelivered(ProductDefinition product, string transactionId)
        {
            return _ledger.Contains(LedgerKey(product, transactionId));
        }

        /// <summary>Delivers a validated purchase exactly once. (Trao giao dịch đã xác minh đúng một lần.)</summary>
        internal IReadOnlyList<Reward> Deliver(ProductDefinition product, string transactionId, PurchaseSource source)
        {
            var key = LedgerKey(product, transactionId);
            if (_ledger.Contains(key)) return new Reward[0];

            var granted = new List<Reward>();
            if (product.type == ProductType.NonConsumable) _owned.Add(product.id);

            if (product.rewards != null)
            {
                foreach (var r in product.rewards)
                {
                    if (r == null || string.IsNullOrEmpty(r.itemId) || r.amount <= 0) continue;
                    granted.Add(new Reward(r.itemId, r.amount));
                }
            }

            var handler = RewardHandler;
            if (handler == null)
            {
                foreach (var r in granted) _balances[r.itemId] = Get(r.itemId) + r.amount;
            }

            // Ledger + balances are written together and flushed by a single Save(), so a crash can neither
            // lose the reward nor deliver it twice. (Ghi sổ và số dư cùng lúc rồi Save một lần.)
            _ledger.Add(key, false);
            Persist();

            foreach (var r in granted)
            {
                var grant = new RewardGrant(r.itemId, r.amount, product, transactionId, source);
                if (handler != null)
                {
                    try
                    {
                        handler.Grant(grant);
                    }
                    catch (Exception e)
                    {
                        IAPLog.Exception(e, "IRewardHandler.Grant");
                    }
                }
                else
                {
                    SafeInvokeItemChanged(r.itemId, Get(r.itemId));
                }

                try
                {
                    RewardGranted?.Invoke(grant);
                }
                catch (Exception e)
                {
                    IAPLog.Exception(e, "RewardGranted");
                }
            }

            IAPLog.Info("Delivered " + product.id + " (" + source + ")" + (granted.Count > 0 ? ": " + string.Join(", ", granted) : string.Empty));
            return granted;
        }

        // ------------------------------------------------------------------ persistence

        private void SetInternal(string itemId, long value, bool notify)
        {
            _balances[itemId] = value;
            Persist();
            if (notify) SafeInvokeItemChanged(itemId, value);
        }

        private void SafeInvokeItemChanged(string itemId, long value)
        {
            try
            {
                ItemChanged?.Invoke(itemId, value);
            }
            catch (Exception e)
            {
                IAPLog.Exception(e, "ItemChanged");
            }
        }

        private void Load()
        {
            var json = _storage.GetString(StorageKeys.Inventory);
            var data = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Data>(json);
            if (data == null) return;
            foreach (var e in data.items)
            {
                if (!string.IsNullOrEmpty(e.id)) _balances[e.id] = e.amount;
            }

            foreach (var p in data.ownedProducts) _owned.Add(p);
        }

        private void Persist()
        {
            var data = new Data();
            foreach (var kv in _balances) data.items.Add(new Entry { id = kv.Key, amount = kv.Value });
            data.ownedProducts.AddRange(_owned);
            _storage.SetString(StorageKeys.Inventory, JsonUtility.ToJson(data));
            _storage.Save();
        }
    }
}
