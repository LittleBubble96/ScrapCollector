using System;
using System.Collections.Generic;
using System.Linq;
using GameConfig;
using GameConfig.gallery;

namespace GameLogic.Data
{
    [Serializable]
    public sealed class OrderSnapshot
    {
        public int[] elements, layers, slots;
        public bool[] collected;
        // 每件物品原桶内的 X、Y、旋转、缩放。槽内物件移回时也需要这些数据。
        public float[] poses;
    }

    [Serializable]
    public sealed class BoxReceipt
    {
        public int type;
        public int[] ids, previous, converted;
    }

    [Serializable]
    public sealed class CollectionData
    {
        // 配置 ID 是稳定的存档键，零号保留。
        public int[] counts = Array.Empty<int>();
        public int activeOrder, wins, goldDry, redDry, bonusCoins;
        public bool pendingSummary;
        public OrderSnapshot board;
        public List<int> boxes = new List<int>();
        public BoxReceipt receipt;

        public void Initialize()
        {
            counts ??= Array.Empty<int>();
            boxes ??= new List<int>();
        }

        public int Count(int id) => id < counts.Length ? counts[id] : 0;
        public int Level(int id, Rule rule) => rule.Thresholds.Count(n => Count(id) >= n);
        public bool HasReceipt => receipt != null && receipt.type > 0;
        public bool HasRewards => pendingSummary || boxes.Count > 0 || HasReceipt;

        public bool Complete(Tables tables, GamePropData wallet, Random rng)
        {
            if (activeOrder == 0) return false;
            var order = tables.TbOrder.Get(activeOrder);
            var rule = tables.TbRule.Get(1);
            if (rng.Next(100) < order.Parcel) boxes.Add(1);
            if (rng.Next(100) < order.Safe) boxes.Add(2);
            var bonus = tables.TbMilestone.GetOrDefault(wins % rule.Cycle + 1);
            bonusCoins = bonus?.Coins ?? 0;
            if (bonus != null && bonus.Box > 0) boxes.Add(bonus.Box);
            wallet.coinCount += bonusCoins;
            wins++;
            board = null;
            activeOrder = 0;
            pendingSummary = true;
            return true;
        }

        // 万分比，增益只改变第一抽。红色优先，金色保底仍有机会出红。
        private int Roll(Box box, Rule rule, bool first, Random rng)
        {
            var p = box.Rates;
            int red = p[4], gold = p[3];
            if (first && box.Id != 1)
            {
                red = redDry + 1 >= rule.RedLimit ? 10000 :
                    red + Math.Max(0, redDry + 1 - rule.RedStart) * rule.RedStep;
                gold = goldDry + 1 >= rule.GoldLimit ? 10000 :
                    gold + Math.Max(0, goldDry + 1 - rule.GoldStart) * rule.GoldStep;
            }
            int roll = rng.Next(10000);
            if (roll < red) return 4;
            if (roll < red + gold) return 3;
            int low = rng.Next(p[0] + p[1] + p[2]);
            return low < p[0] ? 0 : low < p[0]+p[1] ? 1 : 2;
        }

        public BoxReceipt OpenNext(Tables tables, GamePropData wallet, Random rng)
        {
            if (HasReceipt) return receipt;
            if (boxes.Count == 0) return null;
            var rule = tables.TbRule.Get(1);
            var box = tables.TbBox.Get(boxes[0]);
            int n = rng.Next(box.Minimum, box.Maximum + 1);
            var grades = new int[n];
            for (int i = 0; i < n; i++) grades[i] = Roll(box, rule, i == 0, rng);
            if (box.Id == 3 && grades.Max() < 2) grades[n - 1] = 2;
            Array.Sort(grades);
            int cap = rule.Thresholds.Last();
            var result = new BoxReceipt {type=box.Id, ids=new int[n], previous=new int[n], converted=new int[n]};
            int Weight(Collectible item) => Count(item.Id) >= cap ? rule.FullWeight : 100;
            // 同一箱的抽取权重统一使用开箱前的库存。
            for (int i = 0; i < n; i++)
            {
                var pool = tables.TbCollectible.DataList.Where(o =>
                    o.Quality == grades[i] && (!o.Exclusive || box.Id != 1)).ToList();
                int ticket = rng.Next(pool.Sum(Weight));
                result.ids[i] = pool.First(o => (ticket -= Weight(o)) < 0).Id;
            }
            int largest = result.ids.Max();
            if (counts.Length <= largest) Array.Resize(ref counts, largest + 1);
            for (int i = 0; i < n; i++)
            {
                int id = result.ids[i];
                result.previous[i] = counts[id];
                if (counts[id] < cap) counts[id]++;
                else
                {
                    int value = tables.TbCollectible.Get(id).Price;
                    result.converted[i] = Math.Max(1, (value * rule.Exchange + 50) / 100);
                    wallet.coinCount += result.converted[i];
                }
            }
            if (box.Id != 1)
            {
                goldDry = grades[n-1] >= 3 ? 0 : goldDry + 1;
                redDry = grades[n-1] >= 4 ? 0 : redDry + 1;
            }
            boxes.RemoveAt(0);
            receipt = result;
            return receipt;
        }
    }
}
