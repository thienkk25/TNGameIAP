using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace TNGame.IAP.Tests
{
    /// <summary>Item, Unlock, Timed and Custom rewards. (Bốn loại phần thưởng.)</summary>
    public sealed class RewardTypesTests
    {
        private IAPConfig _config;
        private MemoryStorage _storage;
        private IAPManager _manager;
        private DateTime _now;

        [SetUp]
        public void SetUp()
        {
            IAPLog.Level = IAPLogLevel.None;
            _now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            _config = IAPConfig.Create()
                .WithStoreMode(StoreMode.Mock)
                .WithLogLevel(IAPLogLevel.None)
                .WithMock(MockOutcome.Success, 0f)
                .AddConsumable("starter_pack",
                    Reward.Item("gem", 100),
                    Reward.Unlock("skin_dragon"),
                    Reward.Timed("xp_x2", TimeSpan.FromHours(24)),
                    Reward.Custom("hero", "hero_02"));
            _storage = new MemoryStorage();
            CreateManager();
        }

        [TearDown]
        public void TearDown()
        {
            _manager.Dispose();
            UnityEngine.Object.DestroyImmediate(_config);
        }

        private void CreateManager()
        {
            var store = new MockStoreProvider { Clock = () => _now };
            _manager = new IAPManager(_config, store, _storage, new ImmediateScheduler(), () => _now);
            var ok = false;
            _manager.Initialize((success, _) => ok = success);
            Assert.IsTrue(ok);
        }

        private PurchaseResult Buy(string id)
        {
            PurchaseResult result = null;
            _manager.Purchase.Buy(id, r => result = r);
            return result;
        }

        [Test]
        public void Item_Stacks_Unlock_DoesNot()
        {
            Buy("starter_pack");
            Buy("starter_pack");
            Assert.AreEqual(200, _manager.Inventory.Get("gem"));
            Assert.AreEqual(1, _manager.Inventory.Get("skin_dragon"), "unlock never stacks");
        }

        [Test]
        public void Timed_IsActive_ExtendsAndExpires()
        {
            Buy("starter_pack");
            Assert.IsTrue(_manager.Inventory.HasTimed("xp_x2"));
            Assert.AreEqual(TimeSpan.FromHours(24), _manager.Inventory.GetTimeLeft("xp_x2"));

            _now = _now.AddHours(10);
            Buy("starter_pack");
            Assert.AreEqual(TimeSpan.FromHours(38), _manager.Inventory.GetTimeLeft("xp_x2"), "buying again adds time");

            _now = _now.AddHours(39);
            Assert.IsFalse(_manager.Inventory.HasTimed("xp_x2"));
            Assert.AreEqual(TimeSpan.Zero, _manager.Inventory.GetTimeLeft("xp_x2"));

            _manager.Inventory.AddTime("xp_x2", TimeSpan.FromHours(1));
            Assert.AreEqual(TimeSpan.FromHours(1), _manager.Inventory.GetTimeLeft("xp_x2"), "expired: starts again from now");
        }

        [Test]
        public void Timed_PersistsAcrossSessions()
        {
            Buy("starter_pack");
            _manager.Dispose();
            CreateManager();
            Assert.IsTrue(_manager.Inventory.HasTimed("xp_x2"));
            Assert.AreEqual(1, _manager.Inventory.Get("skin_dragon"));
        }

        [Test]
        public void Custom_GoesToHandler_WithData()
        {
            var received = new List<RewardGrant>();
            _manager.Inventory.CustomRewardHandler = received.Add;

            var result = Buy("starter_pack");
            Assert.AreEqual(4, result.GrantedRewards.Count);
            Assert.AreEqual(1, received.Count);
            Assert.AreEqual(RewardType.Custom, received[0].Type);
            Assert.AreEqual("hero", received[0].ItemId);
            Assert.AreEqual("hero_02", received[0].Data);
            Assert.AreEqual("starter_pack", received[0].ProductId);
            Assert.AreEqual(0, _manager.Inventory.Get("hero"), "custom rewards do not touch balances");
        }

        [Test]
        public void Custom_IsKept_UntilAHandlerIsSet_EvenAfterRestart()
        {
            Buy("starter_pack");
            Assert.AreEqual(1, _manager.Inventory.PendingCustomRewards);
            _manager.Dispose();

            CreateManager();
            Assert.AreEqual(1, _manager.Inventory.PendingCustomRewards, "queue survives a restart");

            var received = new List<RewardGrant>();
            _manager.Inventory.CustomRewardHandler = received.Add;
            Assert.AreEqual(1, received.Count);
            Assert.AreEqual("hero_02", received[0].Data);
            Assert.AreEqual(0, _manager.Inventory.PendingCustomRewards);

            _manager.Dispose();
            CreateManager();
            _manager.Inventory.CustomRewardHandler = received.Add;
            Assert.AreEqual(1, received.Count, "handed over only once");
        }

        [Test]
        public void RewardHandler_GetsItemUnlockTimed_ButNotCustom()
        {
            var economy = new CollectingHandler();
            var custom = new List<RewardGrant>();
            _manager.Inventory.RewardHandler = economy;
            _manager.Inventory.CustomRewardHandler = custom.Add;

            Buy("starter_pack");
            CollectionAssert.AreEquivalent(new[] { RewardType.Item, RewardType.Unlock, RewardType.Timed }, economy.Types);
            Assert.AreEqual(1, custom.Count);
            Assert.AreEqual(0, _manager.Inventory.Get("gem"), "your economy applies it, not the built-in inventory");
            Assert.IsFalse(_manager.Inventory.HasTimed("xp_x2"));
        }

        [Test]
        public void OldAssets_WithoutType_AreItems()
        {
            var reward = UnityEngine.JsonUtility.FromJson<Reward>("{\"itemId\":\"gem\",\"amount\":5}");
            Assert.AreEqual(RewardType.Item, reward.type);
            Assert.AreEqual("gem x5", reward.ToString());
        }

        [Test]
        public void Validate_ChecksEachType()
        {
            var config = IAPConfig.Create()
                .AddConsumable("a", new Reward { type = RewardType.Timed, itemId = "boost", durationMinutes = 0 })
                .AddConsumable("b", new Reward { type = RewardType.Unlock, itemId = "skin", amount = 0 })
                .AddNonConsumable("c")
                .AddVipLifetime("vip_lifetime");
            var problems = config.Validate();
            UnityEngine.Object.DestroyImmediate(config);

            Assert.IsTrue(problems.Exists(p => p.Contains("duration")));
            Assert.IsFalse(problems.Exists(p => p.Contains("\"b\"")), "unlock needs no amount");
            Assert.IsTrue(problems.Exists(p => p.Contains("\"c\" gives nothing")));
            Assert.IsFalse(problems.Exists(p => p.Contains("vip_lifetime")), "a VIP lifetime product needs no reward");
        }

        private sealed class CollectingHandler : IRewardHandler
        {
            public readonly List<RewardType> Types = new List<RewardType>();
            public void Grant(RewardGrant grant) => Types.Add(grant.Type);
        }
    }
}
