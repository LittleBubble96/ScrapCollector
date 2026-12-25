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
        // layers 保留初始排布，旧存档没有下沉记录。
        public int[] currentLayers;
        public bool[] collected;
        // 容器紧跟普通物件存放，沿用同一组位置和拾取标记。旧局首次打开时补生成一次。
        public int[] containerTypes;
        public bool containersRolled;
        // 每件物品原桶内的 X、Y、旋转、缩放。槽内物件移回时也需要这些数据。
        public float[] poses;

        // 容器占用棋盘末尾的连续位置。旧存档可能尚未生成容器。
        internal IEnumerable<int> PickedBoxIds()
        {
            if (containerTypes == null || elements == null || collected == null ||
                collected.Length != elements.Length || containerTypes.Length > elements.Length)
                yield break;

            int first = elements.Length - containerTypes.Length;
            for (int i = 0; i < containerTypes.Length; i++)
                if (collected[first + i] && containerTypes[i] > 0)
                    yield return containerTypes[i];
        }
    }

    [Serializable]
    public sealed class BoxReceipt
    {
        public int type;
        public int[] ids, previous, converted;
        public bool extraDraw;
    }

    // 按本地自然日结算。签到周期跨日保留，任务和领取记录每天独立。
    [Serializable]
    public sealed class DailyProgress
    {
        public long day, lastSign;
        public int orderRefreshes;
        public int[] adUses = Array.Empty<int>();
        public int Remaining(AdPlacement ad)
        {
            if(!ad.Enabled || string.IsNullOrWhiteSpace(ad.AdId))return 0;
            if(ad.DailyLimit<0)return int.MaxValue;
            return Math.Max(0,ad.DailyLimit-(ad.Id<adUses.Length?adUses[ad.Id]:0));
        }
        public void Record(AdPlacement ad)
        {
            if(adUses.Length<=ad.Id)Array.Resize(ref adUses,ad.Id+1);
            adUses[ad.Id]++;
        }
        public int nextSign, orders, matches, recycled, opened, claimed;
        public static readonly int[] Goals = { 1, 30, 100, 1, 3 };
        public const int FinalReward = 5;
        public bool CanSign => lastSign < day;
        public bool ResetIfNeeded(DateTime now)
        {
            if (now.Date.Ticks <= day) return false;
            day = now.Date.Ticks;
            adUses = Array.Empty<int>();
            orderRefreshes = 0;
            orders = matches = recycled = opened = claimed = 0;
            return true;
        }
        public int Progress(int i) => Math.Min(Goals[i], i switch
        {
            1 => matches, 2 => recycled, 3 => opened, _ => orders
        });
        public int Completed
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Goals.Length; i++)
                    if (Progress(i) == Goals[i]) count++;
                return count;
            }
        }
        public bool Taken(int i) => (claimed & (1 << i)) != 0;
        public bool Ready(int i) => !Taken(i) && (i == FinalReward
            ? Completed == Goals.Length : Progress(i) == Goals[i]);
        public bool HasReward
        {
            get
            {
                for (int i=0; i<=FinalReward; i++) if (Ready(i)) return true;
                return false;
            }
        }
    }

    [Serializable]
    public sealed class CollectionData
    {
        public DailyProgress daily = new DailyProgress();
        // 配置 ID 是稳定的存档键，零号保留。
        public int[] counts = Array.Empty<int>();
        public int activeOrder, wins, goldDry, redDry, bonusCoins;
        public bool pendingSummary, unreadBoxes, bonusCoinsClaimed;
        // boxes 是永久库存，末尾新增的部分才属于本单结算。
        public int lastBoxCount, lastOrder;
        // 候选与当前棋盘分开持久化，重新打开页面不重新抽取。
        public int[] orderOffers = Array.Empty<int>();
        public int unseenOrderId;
        public const int OfferCount = 4;
        static readonly Random OrderRandom = new Random();

        public bool EnsureOffers(Tables tables)
        {
            var valid = new List<int>(OfferCount);
            if (orderOffers != null)
            {
                foreach (int id in orderOffers)
                {
                    var order = tables.TbOrder.GetOrDefault(id);
                    if (order == null || id == activeOrder || valid.Contains(id) || order.Weight <= 0 ||
                        order.Tier < 1 || order.Tier > 4 || valid.Count >= OfferCount) continue;
                    if (valid.Count(v => tables.TbOrder.Get(v).Tier == order.Tier) < 2) valid.Add(id);
                }
            }
            if (valid.Count == OfferCount && !valid.Any(id => tables.TbOrder.Get(id).Tier == 1))
                valid.RemoveAt(OfferCount-1);
            if (valid.Count == OfferCount && valid.SequenceEqual(orderOffers)) return false;
            var filled = FillOffers(tables, valid, Array.Empty<int>());
            orderOffers = filled ?? valid.ToArray();
            return true;
        }

        public int[] RollRefresh(Tables tables) => FillOffers(tables, new List<int>(), orderOffers);

        // 仅在新订单启动成功后调用，续局和原单重试不换单。
        public void ReplaceAccepted(Tables tables, int accepted)
        {
            if (orderOffers == null || !orderOffers.Contains(accepted)) return;
            var kept = orderOffers.Where(id => id != accepted).ToList();
            orderOffers = FillOffers(tables, kept, new[] { accepted }) ?? kept.ToArray();
            unseenOrderId = orderOffers.FirstOrDefault(id => !kept.Contains(id));
        }

        static int WeightedIndex(int[] weights)
        {
            int total = weights.Sum();
            if (total <= 0) return -1;
            int ticket = OrderRandom.Next(total);
            for (int i = 0; i < weights.Length; i++)
                if ((ticket -= weights[i]) < 0) return i;
            return -1;
        }

        int[] FillOffers(Tables tables, List<int> existing, int[] exclude)
        {
            var result = new List<int>(existing);
            var weights = tables.TbRule.Get(1).OrderWeights;
            if (weights.Count != 4) return null;
            var pool = tables.TbOrder.DataList.Where(o => o.Tier >= 1 && o.Tier <= 4 &&
                o.Weight > 0 && o.Id != activeOrder && !exclude.Contains(o.Id) && !result.Contains(o.Id)).ToList();
            var counts = new int[4];
            foreach (int id in result) counts[tables.TbOrder.Get(id).Tier-1]++;
            while (result.Count < OfferCount)
            {
                // 先保留一个简单订单，再按剩余可用难度的权重抽取。
                int tier = counts[0] == 0 ? 1 : 1 + WeightedIndex(weights.Select((w,i) =>
                    counts[i] < 2 && pool.Any(o => o.Tier == i+1) ? Math.Max(0,w) : 0).ToArray());
                var choices = pool.Where(o => o.Tier == tier).ToArray();
                int index = WeightedIndex(choices.Select(o => o.Weight).ToArray());
                if (index < 0) return null;
                var chosen = choices[index];
                result.Add(chosen.Id);
                counts[tier-1]++;
                pool.Remove(chosen);
            }
            return result.OrderBy(id => tables.TbOrder.Get(id).Tier).ToArray();
        }

        public bool warehouseInitialized;
        public OrderSnapshot board;
        public List<int> boxes = new List<int>();
        public BoxReceipt receipt;

        public void Initialize()
        {
            daily ??= new DailyProgress();
            counts ??= Array.Empty<int>();
            boxes ??= new List<int>();
            // 旧版库存只保存待开启的结算箱。迁移一次，避免下一单重复显示旧箱子。
            if (!warehouseInitialized)
            {
                if (pendingSummary) lastBoxCount = boxes.Count;
                unreadBoxes = boxes.Count > 0;
                warehouseInitialized = true;
            }
        }

        public int Count(int id) => id < counts.Length ? counts[id] : 0;
        public int Level(int id, Rule rule) => rule.Thresholds.Count(n => Count(id) >= n);
        public bool HasReceipt => receipt != null && receipt.type > 0;
        public bool HasRewards => pendingSummary || HasReceipt;

        public bool Complete(Tables tables, GamePropData wallet, IReadOnlyList<int> pickedBoxes)
        {
            if (activeOrder == 0) return false;
            var rule = tables.TbRule.Get(1);
            int before = boxes.Count;
            boxes.AddRange(pickedBoxes);
            var bonus = tables.TbMilestone.GetOrDefault(wins % rule.Cycle + 1);
            bonusCoins = bonus?.Coins ?? 0;
            bonusCoinsClaimed = false;
            if (bonus != null && bonus.Box > 0) boxes.Add(bonus.Box);
            lastBoxCount = boxes.Count - before;
            unreadBoxes |= lastBoxCount > 0;
            wallet.coinCount += bonusCoins;
            wins++;
            daily.ResetIfNeeded(DateTime.Now);
            daily.orders++;
            board = null;
            lastOrder = activeOrder;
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

        public void AppendDraw(Tables tables,GamePropData wallet,Random rng)
        {
            if(!HasReceipt || receipt.extraDraw)return;
            var result=receipt;
            var box=tables.TbBox.Get(result.type);
            var rule=tables.TbRule.Get(1);
            int grade=Roll(box,rule,false,rng);
            var pool=tables.TbCollectible.DataList.Where(o=>o.Quality==grade && (!o.Exclusive || box.Id!=1)).ToList();
            int Weight(Collectible item)=>Count(item.Id)>=rule.Thresholds.Last()?rule.FullWeight:100;
            int ticket=rng.Next(pool.Sum(Weight));
            int id=pool.First(o=>(ticket-=Weight(o))<0).Id;
            int n=result.ids.Length;
            Array.Resize(ref result.ids,n+1);
            Array.Resize(ref result.previous,n+1);
            Array.Resize(ref result.converted,n+1);
            result.ids[n]=id;
            GrantItems(tables,wallet,result,n);
            result.extraDraw=true;
        }

        void GrantItems(Tables tables,GamePropData wallet,BoxReceipt result,int first)
        {
            var rule=tables.TbRule.Get(1);
            int cap=rule.Thresholds.Last();
            int largest = result.ids.Max();
            if (counts.Length <= largest) Array.Resize(ref counts, largest + 1);
            for (int i = first; i < result.ids.Length; i++)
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
        }

        public BoxReceipt OpenBox(int idToOpen, Tables tables, GamePropData wallet, Random rng)
        {
            if (HasReceipt) return receipt;
            int index = boxes.IndexOf(idToOpen);
            if (index < 0 || pendingSummary) return null;
            var rule = tables.TbRule.Get(1);
            var box = tables.TbBox.Get(idToOpen);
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
            GrantItems(tables,wallet,result,0);
            if (box.Id != 1)
            {
                goldDry = grades[n-1] >= 3 ? 0 : goldDry + 1;
                redDry = grades[n-1] >= 4 ? 0 : redDry + 1;
            }
            boxes.RemoveAt(index);
            daily.ResetIfNeeded(DateTime.Now);
            daily.opened++;
            receipt = result;
            return receipt;
        }
    }
}
