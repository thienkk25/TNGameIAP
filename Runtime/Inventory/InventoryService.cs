using System;
using System.Collections.Generic;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>A reward delivered to the player. (Phần thưởng đã trao cho người chơi.)</summary>
    public sealed class RewardGrant
    {
        public RewardType Type { get; }
        public string ItemId { get; }
        public long Amount { get; }

        /// <summary>Timed rewards: time added. (Thời gian được cộng thêm, cho phần thưởng Timed.)</summary>
        public TimeSpan Duration { get; }

        /// <summary>Custom rewards: the Data text from the config. (Dữ liệu Data trong config, cho phần thưởng Custom.)</summary>
        public string Data { get; }

        public ProductDefinition Product { get; }
        public string ProductId { get; }
        public string TransactionId { get; }
        public PurchaseSource Source { get; }

        /// <summary>Granted by your server; the client did not add it locally. (Server đã trao; client không tự cộng.)</summary>
        public bool GrantedByServer { get; }

        public RewardGrant(string itemId, long amount, ProductDefinition product, string transactionId, PurchaseSource source,
            bool grantedByServer = false)
            : this(Reward.Item(itemId, amount), product, product?.id, transactionId, source, grantedByServer)
        {
        }

        public RewardGrant(Reward reward, ProductDefinition product, string productId, string transactionId, PurchaseSource source,
            bool grantedByServer = false)
        {
            Type = reward.type;
            ItemId = reward.itemId;
            Amount = reward.amount;
            Duration = reward.Duration;
            Data = reward.data;
            Product = product;
            ProductId = productId ?? product?.id;
            TransactionId = transactionId;
            Source = source;
            GrantedByServer = grantedByServer;
        }

        public override string ToString()
        {
            switch (Type)
            {
                case RewardType.Unlock: return "unlock " + ItemId;
                case RewardType.Timed: return ItemId + " +" + Reward.FormatDuration(Duration);
                case RewardType.Custom: return "custom " + ItemId + (string.IsNullOrEmpty(Data) ? string.Empty : " (" + Data + ")");
                default: return ItemId + " x" + Amount;
            }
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
        private sealed class PendingCustom
        {
            public string itemId;
            public string data;
            public string productId;
            public string transactionId;
            public PurchaseSource source;
        }

        [Serializable]
        private sealed class Data
        {
            public List<Entry> items = new List<Entry>();
            public List<string> ownedProducts = new List<string>();
            public List<Entry> timed = new List<Entry>();          // id -> expiration ticks (UTC)
            public List<PendingCustom> pendingCustom = new List<PendingCustom>();
        }

        private readonly IIAPStorage _storage;
        private readonly TransactionLedger _ledger;
        private readonly Func<DateTime> _clock;
        private readonly Dictionary<string, long> _balances = new Dictionary<string, long>();
        private readonly HashSet<string> _owned = new HashSet<string>();
        private readonly Dictionary<string, long> _timed = new Dictionary<string, long>();
        private readonly List<PendingCustom> _pendingCustom = new List<PendingCustom>();
        private Action<RewardGrant> _customHandler;

        /// <summary>(itemId, newBalance) whenever a balance changes. (Khi số dư thay đổi.)</summary>
        public event Action<string, long> ItemChanged;

        /// <summary>Every reward delivered from a purchase/restore. (Mỗi phần thưởng được trao.)</summary>
        public event Action<RewardGrant> RewardGranted;

        /// <summary>Optional bridge to your own economy. (Cầu nối tới hệ thống kinh tế của bạn.)</summary>
        public IRewardHandler RewardHandler { get; set; }

        /// <summary>
        /// Receives Custom rewards. Rewards delivered while no handler is set are kept (also across restarts) and
        /// handed over as soon as one is set, so none is lost.
        /// (Nhận phần thưởng Custom. Phần thưởng đến khi chưa có handler được giữ lại, kể cả khi tắt game, và giao ngay khi đặt handler.)
        /// </summary>
        public Action<RewardGrant> CustomRewardHandler
        {
            get => _customHandler;
            set
            {
                _customHandler = value;
                FlushPendingCustom();
            }
        }

        /// <summary>Custom rewards waiting for a handler. (Phần thưởng Custom đang chờ handler.)</summary>
        public int PendingCustomRewards => _pendingCustom.Count;

        /// <summary>
        /// Set by the manager once ready (storage loaded), so queued rewards are not handed over too early.
        /// (Manager bật khi sẵn sàng, để phần thưởng đang chờ không bị giao quá sớm.)
        /// </summary>
        internal bool CustomFlushEnabled { get; set; } = true;

        /// <summary>Finds a product by id for queued rewards. (Tìm sản phẩm theo id cho phần thưởng đang chờ.)</summary>
        internal Func<string, ProductDefinition> ProductLookup { get; set; }

        internal InventoryService(IIAPStorage storage, Func<DateTime> clock = null)
        {
            _storage = storage;
            _clock = clock ?? (() => DateTime.UtcNow);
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

        /// <summary>Timed reward still active, e.g. "xp_x2". (Phần thưởng có thời hạn còn hiệu lực.)</summary>
        public bool HasTimed(string itemId)
        {
            return GetTimeLeft(itemId) > TimeSpan.Zero;
        }

        /// <summary>Time left of a timed reward, zero when expired or never bought. (Thời gian còn lại, 0 nếu hết hạn.)</summary>
        public TimeSpan GetTimeLeft(string itemId)
        {
            if (itemId == null || !_timed.TryGetValue(itemId, out var ticks)) return TimeSpan.Zero;
            var left = new DateTime(ticks, DateTimeKind.Utc) - _clock();
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }

        /// <summary>Expiration of a timed reward (UTC), null if never bought. (Ngày hết hạn, null nếu chưa từng mua.)</summary>
        public DateTime? GetExpiration(string itemId)
        {
            return itemId != null && _timed.TryGetValue(itemId, out var ticks) ? new DateTime(ticks, DateTimeKind.Utc) : (DateTime?)null;
        }

        /// <summary>
        /// Adds time to a timed reward, e.g. a reward from a daily quest. Starts from now if expired.
        /// (Cộng thêm thời gian, ví dụ thưởng nhiệm vụ. Tính từ bây giờ nếu đã hết hạn.)
        /// </summary>
        public void AddTime(string itemId, TimeSpan duration)
        {
            if (string.IsNullOrEmpty(itemId) || duration <= TimeSpan.Zero) return;
            ExtendNoSave(itemId, duration);
            Persist();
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
            _timed.Clear();
            _pendingCustom.Clear();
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
                    if (r != null && r.IsValid) granted.Add(r.Clone());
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
            else
            {
                foreach (var r in granted)
                {
                    if (r.type == RewardType.Custom)
                    {
                        // Saved with the ledger, handed to your code after the save. (Lưu cùng sổ giao dịch, giao cho code của bạn sau khi lưu.)
                        _pendingCustom.Add(new PendingCustom
                            { itemId = r.itemId, data = r.data, productId = product.id, transactionId = transactionId, source = source });
                        continue;
                    }

                    if (handler != null) continue; // your economy applies it (hệ thống kinh tế của bạn xử lý)

                    switch (r.type)
                    {
                        case RewardType.Item:
                            _balances[r.itemId] = Get(r.itemId) + r.amount;
                            break;
                        case RewardType.Unlock:
                            if (Get(r.itemId) >= 1) continue;
                            _balances[r.itemId] = 1;
                            break;
                        case RewardType.Timed:
                            ExtendNoSave(r.itemId, r.Duration);
                            continue; // not a balance (không phải số dư)
                    }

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
                var grant = new RewardGrant(r, product, product.id, transactionId, source, byServer);
                if (handler != null && r.type != RewardType.Custom)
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

            FlushPendingCustom();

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
            _timed.Clear();
            _pendingCustom.Clear();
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

        private void ExtendNoSave(string itemId, TimeSpan duration)
        {
            var now = _clock().Ticks;
            var from = _timed.TryGetValue(itemId, out var current) && current > now ? current : now;
            _timed[itemId] = from + duration.Ticks;
        }

        internal void FlushPendingCustom()
        {
            if (!CustomFlushEnabled || _customHandler == null || _pendingCustom.Count == 0) return;

            var queued = _pendingCustom.ToArray();
            _pendingCustom.Clear();
            Persist();
            foreach (var p in queued)
            {
                var product = ProductLookup?.Invoke(p.productId);
                var grant = new RewardGrant(Reward.Custom(p.itemId, p.data), product, p.productId, p.transactionId, p.source);
                try
                {
                    _customHandler(grant);
                }
                catch (Exception e)
                {
                    IAPLog.Exception(e, "CustomRewardHandler (" + grant + ")");
                }
            }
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
            if (data.timed != null)
            {
                foreach (var e in data.timed)
                {
                    if (!string.IsNullOrEmpty(e.id)) _timed[e.id] = e.amount;
                }
            }

            if (data.pendingCustom != null) _pendingCustom.AddRange(data.pendingCustom);
        }

        private void Persist()
        {
            var data = new Data();
            foreach (var kv in _balances) data.items.Add(new Entry { id = kv.Key, amount = kv.Value });
            data.ownedProducts.AddRange(_owned);
            foreach (var kv in _timed) data.timed.Add(new Entry { id = kv.Key, amount = kv.Value });
            data.pendingCustom.AddRange(_pendingCustom);
            _storage.SetString(StorageKeys.Inventory, JsonUtility.ToJson(data));
            _storage.Save();
        }
    }
}
