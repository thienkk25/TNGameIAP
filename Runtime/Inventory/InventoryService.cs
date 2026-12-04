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

        /// <summary>Granted by your server; the client did not add it locally. (Server đã trao; client không tự cộng.)</summary>
        public bool GrantedByServer { get; }

        public RewardGrant(string itemId, long amount, ProductDefinition product, string transactionId, PurchaseSource source,
            bool grantedByServer = false)
        {
            GrantedByServer = grantedByServer;
            ItemId = itemId;
            Amount = amount;
            Product = product;
            TransactionId = transactionId;
            Source = source;
        }
    }

    /// <summary>
    /// Plug your own economy in: when set, purchased rewards go to this handler instead of the built-in balances.
    /// Not called for rewards granted by your server (server-authoritative mode).
    /// (Gắn hệ thống kinh tế riêng: khi đặt, thưởng mua được sẽ chuyển cho handler này thay vì kho có sẵn.
    /// Không được gọi khi server đã trao thưởng.)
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
        /// Overwrite local balances with authoritative values from your server (e.g. after login).
        /// Items not in the dictionary are left unchanged.
        /// (Ghi đè số dư local bằng số dư chuẩn từ server, ví dụ sau khi đăng nhập. Vật phẩm không có trong danh sách giữ nguyên.)
        /// </summary>
        public void ApplyServerBalances(IReadOnlyDictionary<string, long> balances)
        {
            if (balances == null || balances.Count == 0) return;
            var changed = ApplyBalancesNoNotify(balances);
            Persist();
            foreach (var id in changed) SafeInvokeItemChanged(id, Get(id));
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
        internal IReadOnlyList<Reward> Deliver(ProductDefinition product, string transactionId, PurchaseSource source, ValidationResult validation)
        {
            var key = LedgerKey(product, transactionId);
            if (_ledger.Contains(key)) return new Reward[0];

            var byServer = validation.GrantedByServer;
            var granted = new List<Reward>();
            var rewardList = byServer && validation.ServerRewards != null ? validation.ServerRewards : product.rewards;
            if (rewardList != null)
            {
                foreach (var r in rewardList)
                {
                    if (r == null || string.IsNullOrEmpty(r.itemId) || r.amount <= 0) continue;
                    granted.Add(new Reward(r.itemId, r.amount));
                }
            }

            if (product.type == ProductType.NonConsumable) _owned.Add(product.id);

            var handler = byServer ? null : RewardHandler;
            var changedItems = new List<string>();
            if (byServer)
            {
                // The server already granted: only mirror its balances. (Server đã trao: chỉ chép số dư.)
                if (validation.ServerBalances != null) changedItems.AddRange(ApplyBalancesNoNotify(validation.ServerBalances));
            }
            else if (handler == null)
            {
                foreach (var r in granted)
                {
                    _balances[r.itemId] = Get(r.itemId) + r.amount;
                    if (!changedItems.Contains(r.itemId)) changedItems.Add(r.itemId);
                }
            }

            // Ledger + balances are written together and flushed by a single Save(), so a crash can neither
            // lose the reward nor deliver it twice. (Ghi sổ và số dư cùng lúc rồi Save một lần.)
            _ledger.Add(key, false);
            Persist();

            foreach (var id in changedItems) SafeInvokeItemChanged(id, Get(id));

            foreach (var r in granted)
            {
                var grant = new RewardGrant(r.itemId, r.amount, product, transactionId, source, byServer);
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

                try
                {
                    RewardGranted?.Invoke(grant);
                }
                catch (Exception e)
                {
                    IAPLog.Exception(e, "RewardGranted");
                }
            }

            IAPLog.Info("Delivered " + product.id + " (" + source + (byServer ? ", granted by server" : string.Empty) + ")" +
                        (granted.Count > 0 ? ": " + string.Join(", ", granted) : string.Empty));
            return granted;
        }

        /// <summary>Reload everything from storage (after a cloud preload). (Tải lại từ lưu trữ, sau khi tải từ cloud.)</summary>
        internal void Reload()
        {
            var before = new Dictionary<string, long>(_balances);
            _balances.Clear();
            _owned.Clear();
            _ledger.Reload();
            Load();

            var ids = new HashSet<string>(before.Keys);
            ids.UnionWith(_balances.Keys);
            foreach (var id in ids)
            {
                before.TryGetValue(id, out var old);
                if (old != Get(id)) SafeInvokeItemChanged(id, Get(id));
            }
        }

        // ------------------------------------------------------------------ persistence

        private List<string> ApplyBalancesNoNotify(IReadOnlyDictionary<string, long> balances)
        {
            var changed = new List<string>();
            foreach (var kv in balances)
            {
                if (string.IsNullOrEmpty(kv.Key)) continue;
                var value = Math.Max(0, kv.Value);
                if (_balances.TryGetValue(kv.Key, out var current) && current == value) continue;
                _balances[kv.Key] = value;
                changed.Add(kv.Key);
            }

            return changed;
        }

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
