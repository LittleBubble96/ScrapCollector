using GameLogic.Data;
using GameConfig;
using Luban;
using System.Text.Json;

static void Check(bool condition, string reason)
{
    if (!condition) throw new Exception(reason);
}
var tables = new Tables(name => new ByteBuf(File.ReadAllBytes(Path.Combine(args[0], name+".bytes"))), null);
var rule = tables.TbRule.Get(1);
var bag = new CollectionData {counts=new int[31]};
bag.counts[1]=5;
var wallet = new GamePropData();
var random = new Random(178);
var unique = new HashSet<int>();
var found = new HashSet<int>();
var all = tables.TbCollectible.DataList;
Check(all.Count == 45 && bag.OrderCoins(100)==100, "initial state");
// Force all drops to be red and take the last eligible ticket, including the ad draw.
var forced = new CollectionData { boxes = { 3 } };
var red = new RedRandom();
var receipt = forced.OpenBox(3, tables, wallet, red);
forced.AppendDraw(tables, wallet, red);
Check(receipt.ids.SequenceEqual(new[] {50,49,48,47,46,45}), "same box and extra draw must exclude unique items");
for (int trial = 0; trial < 10000; ++trial)
{
    int box = trial%3+1;
    bag.boxes.Add(box);
    var r = bag.OpenBox(box, tables, wallet, random);
    Check(bag.OpenBox(box, tables, wallet, random) == r,"receipt");
    bag.AppendDraw(tables,wallet,random);
    int n = r.ids.Length;
    bag.AppendDraw(tables,wallet,random);
    Check(n == r.ids.Length && r.extraDraw,"extra draw only once");
    for(int i=0;i<n;i++)
    {
        int id=r.ids[i];
        var relic = Relic.Find(id);
        if(relic==null) continue;
        Check(relic.Boxes.Contains(box.ToString()),"box eligibility");
        Check(bag.Count(id)==1 && bag.Level(id,rule)==1,"single level");
        if(relic.Unique) Check(unique.Add(id),"unique repeated");
        Check(found.Add(id) ? r.converted[i]==0 : r.converted[i]>0,"duplicate conversion");
    }
    bag.receipt=null;
}
Check(unique.Count==7 && found.Count==15 && bag.counts[1]==5,"coverage and legacy inventory");
var opts=new JsonSerializerOptions {IncludeFields=true};
bag=JsonSerializer.Deserialize<CollectionData>(JsonSerializer.Serialize(bag,opts),opts);
bag.Initialize();
Check(bag.BoxChance(1,25)==25000 && bag.BoxChance(2,5)==5150 &&
      bag.BoxChance(3,2)==2080 && bag.BoxChance(4,20)==20600, "relative box chances");
Check(bag.Bonus(RelicBonus.Exchange)==70 && bag.Bonus(RelicBonus.Order)==55 &&
    bag.Bonus(RelicBonus.Safe)==30 && bag.Bonus(RelicBonus.LargeSafe)==40 && bag.Bonus(RelicBonus.Wood)==30, "bonus totals after reload");
bag.activeOrder=1;bag.wins=14;wallet.coinCount=0;
Check(bag.Complete(tables,wallet,Array.Empty<int>()) && wallet.coinCount==211 && bag.bonusCoins==211,"milestone");
Check(all.Sum(i=>bag.Level(i.Id,rule))==105,"maximum album rank");
Console.WriteLine("PASS 10,000 boxes + 10,000 extra draws, unique, duplicate, save, bonuses and rank");

namespace GameLogic.Data { public class GamePropData { public int coinCount; } }

sealed class RedRandom : Random
{
    public override int Next(int minValue, int maxValue) => maxValue - 1;
    public override int Next(int maxValue) => maxValue == 10000 ? 0 : maxValue - 1;
}
