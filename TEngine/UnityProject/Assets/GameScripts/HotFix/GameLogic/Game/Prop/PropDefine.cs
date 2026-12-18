using System;
using System.Collections.Generic;
using GameLogic.Data;
using TEngine;

namespace GameLogic
{
    internal static class EnergySystem
    {
        internal static GameConfig.gallery.Rule Rules => ConfigSystem.Instance.Tables.TbRule.Get(1);
        internal static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        internal static GamePropData Wallet => GameManager.Instance.CacheManager.CacheData.gamePropData;

        // 按截止时间批量补发，余下的秒数继续计入下一点。满体力不积攒时间。
        internal static bool Recover(GamePropData wallet, long now, int max, int initial, int interval)
        {
            long before = wallet.nextEnergyAt;
            if (before == -1) wallet.spentEnergy = max - initial;
            if (wallet.spentEnergy <= 0) wallet.nextEnergyAt = 0;
            else if (before <= 0) wallet.nextEnergyAt = now + interval;
            else if (now >= before)
            {
                int points = (int)Math.Min(wallet.spentEnergy, 1 + (now - before) / interval);
                wallet.spentEnergy -= points;
                wallet.nextEnergyAt = wallet.spentEnergy == 0 ? 0 : before + (long)points * interval;
            }
            return before != wallet.nextEnergyAt;
        }

        internal static void Sync()
        {
            var r = Rules;
            if (Recover(Wallet, Now, r.EnergyMax, r.EnergyInit, r.EnergyRecoverTime)) Publish();
        }

        internal static void Publish()
        {
            GameManager.Instance.CacheManager.Save();
            GameEvent.Send(EventDefine.Event_EnergyChanged);
        }

        // 两项同时写入，避免单独扣金币后中断导致体力未到账。
        internal static bool TryBuy()
        {
            var rule = Rules;
            int cost = rule.EnergyCoinCost;
            int before = Wallet.coinCount;
            if (cost <= 0 || before < cost || rule.EnergyCoinReward <= 0) return false;
            if (!Change(rule.EnergyCoinReward, publish: false)) return false;
            Wallet.coinCount -= cost;
            Publish();
            BiMgr.ResourceChanged("coin", before, Wallet.coinCount, "buy_energy");
            GameEvent.Send(EventDefine.Event_PropCountChanged, PropType.Coin, Wallet.coinCount);
            return true;
        }

        internal static bool Change(int delta, bool publish = true)
        {
            Sync();
            var data = Wallet;
            long balance = (long)Rules.EnergyMax - data.spentEnergy + delta;
            if (balance < 0 || balance > int.MaxValue) return false;
            data.spentEnergy = Rules.EnergyMax - (int)balance;
            if (data.spentEnergy <= 0) data.nextEnergyAt = 0;
            else if (data.nextEnergyAt == 0) data.nextEnergyAt = Now + Rules.EnergyRecoverTime;
            if (publish) Publish();
            return true;
        }
    }

    public enum PropType
    {
        None,
        Coin,
        Tip,  //答案提示
        Reset, //重置答案
        Next, //直接完成当前关卡
    }

    /// <summary>
    /// 道具管理器 —— 直接访问 GameCacheData.gamePropData 字段，数量修改后立即存档。
    /// </summary>
    public static class PropDefine
    {
        public static int MaxEnergy => EnergySystem.Rules.EnergyMax;
        public static int Energy => MaxEnergy - EnergySystem.Wallet.spentEnergy;
        public static bool ChangeEnergy(int delta) => EnergySystem.Change(delta);

        /// <summary>获取道具数据（懒加载）</summary>
        private static GamePropData Data
        {
            get
            {
                var cache = GameManager.Instance?.CacheManager?.CacheData;
                if (cache != null && cache.gamePropData == null)
                {
                    cache.gamePropData = new GamePropData { tipCount = 2, coinCount = 0, resetCount = 1, nextCount = 1 };
                }
                return cache?.gamePropData;
            }
        }

        /// <summary>提示道具数量</summary>
        public static int TipCount
        {
            get => Data?.tipCount ?? 0;
            private set
            {
                var d = Data;
                if (d != null) d.tipCount = value;
                Save();
            }
        }

        /// <summary>金币数量</summary>
        public static int CoinCount
        {
            get => Data?.coinCount ?? 0;
            private set
            {
                var d = Data;
                if (d != null) d.coinCount = value;
                Save();
            }
        }

        /// <summary>提示道具是否可用（数量 > 0）</summary>
        public static bool IsTipAvailable => TipCount > 0;

        /// <summary>使用提示道具（数量减1），返回是否成功</summary>
        public static bool UseTip(string source = "tip")
        {
            int before = TipCount;
            if (TipCount <= 0) return false;
            TipCount--;
            BiMgr.ResourceChanged("tip", before, TipCount, source);
            GameEvent.Send(EventDefine.Event_PropCountChanged, PropType.Tip, TipCount);
            return true;
        }

        /// <summary>增加提示道具</summary>
        public static void AddTip(int count, string source = "unknown")
        {
            int before = TipCount;
            TipCount += count;
            BiMgr.ResourceChanged("tip", before, TipCount, source);
            GameEvent.Send(EventDefine.Event_PropCountChanged, PropType.Tip, TipCount);
        }

        /// <summary>增加金币</summary>
        public static void AddCoin(int count, string source = "unknown")
        {
            int before = CoinCount;
            CoinCount += count;
            BiMgr.ResourceChanged("coin", before, CoinCount, source);
            GameEvent.Send(EventDefine.Event_PropCountChanged, PropType.Coin, CoinCount);
        }

        /// <summary>使用金币，返回是否成功</summary>
        public static bool UseCoin(int count, string source = "unknown")
        {
            int before = CoinCount;
            if (CoinCount < count) return false;
            CoinCount -= count;
            BiMgr.ResourceChanged("coin", before, CoinCount, source);
            GameEvent.Send(EventDefine.Event_PropCountChanged, PropType.Coin, CoinCount);
            return true;
        }

        /// <summary>
        /// 数量不足时，按指定金币消耗量扣金币以替代使用道具（当场扣金币直接使用）。
        /// 由 Widget 在「道具数量为 0 且金币足够」分支调用。
        /// </summary>
        /// <param name="coinCost">该道具的单次金币消耗量（见 GameDefine.PropXxxCoinCost）</param>
        /// <returns>是否扣款成功</returns>
        public static bool UsePropByCoin(int coinCost, string source = "prop")
        {
            return UseCoin(coinCost, source);
        }

        /// <summary>指定道具数量是否大于 0（统一查询入口）</summary>
        public static bool IsPropAvailable(PropType propType)
        {
            return propType switch
            {
                PropType.Tip => TipCount > 0,
                PropType.Reset => ResetCount > 0,
                PropType.Next => NextCount > 0,
                _ => false,
            };
        }

        /// <summary>查询指定道具当前数量</summary>
        public static int GetPropCount(PropType propType)
        {
            return propType switch
            {
                PropType.Tip => TipCount,
                PropType.Reset => ResetCount,
                PropType.Next => NextCount,
                _ => 0,
            };
        }

        /// <summary>重置道具数量</summary>
        public static int ResetCount
        {
            get => Data?.resetCount ?? 0;
            private set
            {
                var d = Data;
                if (d != null) d.resetCount = value;
                Save();
            }
        }

        /// <summary>重置道具是否可用（数量 > 0）</summary>
        public static bool IsResetAvailable => ResetCount > 0;

        /// <summary>使用重置道具（数量减1），返回是否成功</summary>
        public static bool UseReset(string source = "reset")
        {
            int before = ResetCount;
            if (ResetCount <= 0) return false;
            ResetCount--;
            BiMgr.ResourceChanged("reset", before, ResetCount, source);
            GameEvent.Send(EventDefine.Event_PropCountChanged, PropType.Reset, ResetCount);
            return true;
        }

        /// <summary>增加重置道具</summary>
        public static void AddReset(int count, string source = "unknown")
        {
            int before = ResetCount;
            ResetCount += count;
            BiMgr.ResourceChanged("reset", before, ResetCount, source);
            GameEvent.Send(EventDefine.Event_PropCountChanged, PropType.Reset, ResetCount);
        }

        /// <summary>下一关道具数量</summary>
        public static int NextCount
        {
            get => Data?.nextCount ?? 0;
            private set
            {
                var d = Data;
                if (d != null) d.nextCount = value;
                Save();
            }
        }

        /// <summary>使用下一关道具（数量减1），返回是否成功</summary>
        public static bool UseNext(string source = "next")
        {
            int before = NextCount;
            if (NextCount <= 0) return false;
            NextCount--;
            BiMgr.ResourceChanged("next", before, NextCount, source);
            GameEvent.Send(EventDefine.Event_PropCountChanged, PropType.Next, NextCount);
            return true;
        }

        /// <summary>增加下一关道具</summary>
        public static void AddNext(int count, string source = "unknown")
        {
            int before = NextCount;
            NextCount += count;
            BiMgr.ResourceChanged("next", before, NextCount, source);
            GameEvent.Send(EventDefine.Event_PropCountChanged, PropType.Next, NextCount);
        }

        /// <summary>设置初始道具数量（首次使用或重置时调用）</summary>
        public static void InitPropCounts(int tipCount, int coinCount, int resetCount)
        {
            InitPropCounts(tipCount, coinCount, resetCount, NextCount);
        }

        /// <summary>设置全部道具数量（GM 等批量修改场景使用）</summary>
        public static void InitPropCounts(int tipCount, int coinCount, int resetCount, int nextCount)
        {
            SetPropCounts(tipCount, coinCount, resetCount, nextCount, "set_counts", true);
        }

        internal static void AddLevelRewards(Dictionary<int, int> rewards, string source)
        {
            if (rewards == null || rewards.Count == 0)
            {
                Save();
                return;
            }

            int Count(int id) => rewards.TryGetValue(id, out int count) ? count : 0;
            SetPropCounts(TipCount + Count(ItemId.TipProp), CoinCount + Count(ItemId.Coin),
                ResetCount + Count(ItemId.ResetProp), NextCount + Count(ItemId.NextProp), source, false);
        }

        private static void SetPropCounts(int tipCount, int coinCount, int resetCount, int nextCount,
            string source, bool notifyUnchanged)
        {
            var d = Data;
            if (d == null) return;
            int oldTip = d.tipCount, oldCoin = d.coinCount, oldReset = d.resetCount, oldNext = d.nextCount;
            d.tipCount = tipCount;
            d.coinCount = coinCount;
            d.resetCount = resetCount;
            d.nextCount = nextCount;
            Save();
            Notify("tip", PropType.Tip, oldTip, tipCount);
            Notify("coin", PropType.Coin, oldCoin, coinCount);
            Notify("reset", PropType.Reset, oldReset, resetCount);
            Notify("next", PropType.Next, oldNext, nextCount);

            void Notify(string resource, PropType type, int before, int after)
            {
                if (!notifyUnchanged && before == after) return;
                BiMgr.ResourceChanged(resource, before, after, source);
                GameEvent.Send(EventDefine.Event_PropCountChanged, type, after);
            }
        }

        /// <summary>立即持久化存档</summary>
        private static void Save()
        {
            GameManager.Instance?.CacheManager?.Save();
        }
    }
    
    /// <summary>
    /// 道具ID常量（与 Item 表 Id 对应）
    /// </summary>
    public static class ItemId
    {
        public const int Coin = 10000;
        public const int TipProp = 10001;
        public const int ResetProp = 10002;
        public const int NextProp = 10003;
    }
}
