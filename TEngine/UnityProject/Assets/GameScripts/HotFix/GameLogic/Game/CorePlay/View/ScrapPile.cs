using Body = GameMath.SupportBody;
using System.Collections.Generic;
using UnityEngine;

namespace GameLogic.GamePlay.CorePlay.View
{
    // 只计算 Content 局部坐标，不操作节点。数组顺序与点击、绘制顺序一致。
    internal sealed class ScrapPile
    {
        private readonly Body[] _items;
        private readonly int _ordinary;
        private readonly GameViewRoot _settings;
        private readonly GameMath.ScrapSupport _support;
        public Body this[int index] => _items[index];

        public ScrapPile(Body[] items, int ordinary, (Rect area, float scale)[] layers, GameViewRoot settings)
        {
            _items = items;
            _support = new GameMath.ScrapSupport(items, layers);
            _ordinary = ordinary;
            _settings = settings;
        }

        internal float Measure(int index, bool cache = false) => _support.Measure(index, cache);
        internal void MeasureAll() => _support.MeasureAll(_ordinary);

        public void PlaceShuffled(int index, Vector2 point, float angle)
        {
            var item = _items[index];
            item.Rotate(angle);
            item.Position = _support.Clamp(item, point);
            if (Measure(index, true) < _settings.MinSupport) Arrange(index);
        }

        // 原始随机格为首选，优先在同层寻找落脚点，避免直接改变订单分布。
        public void Arrange(int index)
        {
            var item = _items[index];
            _support.PreparePlacement(index);
            Vector2 start = item.Position;
            while (true)
            {
                var origin = _support.Clamp(item, start);
                var best = origin;
                float bestScore = float.NegativeInfinity;
                void Try(Vector2 p)
                {
                    item.Position = _support.Clamp(item, p);
                    // 支撑率有上限，距离惩罚已无法胜过最佳候选时跳过精测。
                    float distance = (item.Position - origin).magnitude / item.Side;
                    if (_settings.StableSupport - distance * .22f <= bestScore) return;
                    float support = _support.PlacementCoverage(index);
                    if (support < _settings.MinSupport) return;
                    float score = Mathf.Min(support, _settings.StableSupport) - _support.Crowding(index, _ordinary) * .6f - distance * .22f;
                    if (score <= bestScore) return;
                    best = item.Position;
                    bestScore = score;
                }
                Try(origin);
                if (bestScore < _settings.MinSupport)
                {
                    for (int n = 0; n < 5; n++) Try(origin + Random.insideUnitCircle * item.Side * .75f);
                    // 局部偏移仍不足时，尝试靠近下一层实际存在的支撑物。
                    if (bestScore == float.NegativeInfinity)
                    {
                        for (int j = index + 1; j < _items.Length; j++)
                        {
                            var other = _items[j];
                            if (!other.Active || other.Depth != item.Depth + 1) continue;
                            Try(Vector2.Lerp(origin, other.Position, .72f));
                            Try(other.Position);
                        }
                    }
                }
                if (bestScore > float.NegativeInfinity)
                {
                    item.Position = best;
                    Measure(index, true);
                    return;
                }
                _support.Lower(item);
            }
        }

        public void Release(IReadOnlyList<int> removed, List<int> moving) =>
            _support.Release(removed, moving, _ordinary, _settings.StableSupport, _settings.DropSupport,
                _settings.MinSupport, _settings.MaxTurn, _settings.MaxShift);
    }
}
