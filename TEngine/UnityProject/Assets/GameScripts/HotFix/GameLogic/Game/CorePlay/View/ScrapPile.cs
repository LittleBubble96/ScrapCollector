using System.Collections.Generic;
using UnityEngine;

namespace GameLogic.GamePlay.CorePlay.View
{
    // 只计算 Content 局部坐标，不操作节点。数组顺序与点击、绘制顺序一致。
    internal sealed class ScrapPile
    {
        internal sealed class Body
        {
            public ScrapSpriteShape Shape;
            public bool Large, Active;
            public int Depth;
            public Vector2 Position;
            public float Scale, Angle;
            public float Side => Shape.Side * Scale;
            public readonly List<int> Supports = new List<int>();
            public float Coverage;
            public Vector2 PreviousPosition;
            public int Wave;
            public bool Dropped;
            private Vector2 _axis;

            public void Rotate(float angle)
            {
                Angle = angle;
                _axis = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            }

            public Vector2 Axis => _axis;
        }

        private readonly Body[] _items;
        private readonly (Rect area, float scale)[] _layers;
        private readonly int _ordinary;
        private readonly GameViewRoot _settings;
        private readonly Vector2[] _samples = new Vector2[64];
        private readonly HashSet<int> _changed = new HashSet<int>();
        public Body this[int index] => _items[index];

        public ScrapPile(Body[] items, int ordinary, (Rect area, float scale)[] layers, GameViewRoot settings)
        {
            _items = items;
            _layers = layers;
            _ordinary = ordinary;
            _settings = settings;
        }

        // 对支撑轮廓取并集，重叠的采样点只计一次。偏在一侧的支撑适当降权。
        internal float Measure(int index, bool cache = false)
        {
            var item = _items[index];
            if (cache) item.Supports.Clear();
            float coverage = SampleCoverage(index, cache);
            if (cache) item.Coverage = coverage;
            return coverage;
        }

        private float SampleCoverage(int index, bool cache)
        {
            var item = _items[index];
            if (item.Depth == _layers.Length - 1) return 1f;
            int count = item.Shape.Samples.Length;
            if (count == 0) return 0f;
            // 无相邻支撑物时直接返回，不必先变换全部采样点。
            bool prepared = false;
            Vector2 center = Vector2.zero;
            ulong mask = 0;
            int hits = 0;
            Vector2 contact = Vector2.zero;
            for (int j = index + 1; j < _items.Length; j++)
            {
                var other = _items[j];
                if (!other.Active || other.Depth != item.Depth + 1) continue;
                float reach = (item.Side + other.Side) * .71f;
                if ((item.Position - other.Position).sqrMagnitude > reach * reach) continue;
                if (!prepared)
                {
                    var axis = item.Axis * item.Scale;
                    for (int k = 0; k < count; k++)
                    {
                        var p = item.Shape.Samples[k];
                        var sample = new Vector2(item.Position.x + (axis.x * p.x - axis.y * p.y),
                            item.Position.y + (axis.y * p.x + axis.x * p.y));
                        _samples[k] = sample;
                        center.x += sample.x;
                        center.y += sample.y;
                    }
                    prepared = true;
                }
                bool touching = false;
                var projection = other.Shape.ProjectSupport(other.Position, other.Axis, other.Scale);
                for (int k = 0; k < count; k++)
                {
                    ulong bit = 1UL << k;
                    if ((mask & bit) != 0 && (!cache || touching)) continue;
                    if (!projection.Contains(_samples[k])) continue;
                    touching = true;
                    if ((mask & bit) != 0) continue;
                    mask |= bit;
                    contact.x += _samples[k].x;
                    contact.y += _samples[k].y;
                    hits++;
                }
                if (cache && touching) item.Supports.Add(j);
                if (!cache && hits == count) return 1f;
            }
            if (hits == 0) return 0f;
            float eccentricity = (contact / hits - center / count).magnitude / item.Side;
            return hits / (float)count * (1f - Mathf.Min(.45f, eccentricity));
        }

        private float Crowding(int index)
        {
            var item = _items[index];
            float penalty = 0;
            for (int j = index + 1; j < _ordinary; j++)
            {
                var other = _items[j];
                if (!other.Active || item.Depth != other.Depth) continue;
                float spacing = .39f * (item.Side + other.Side);
                penalty += Mathf.Max(0, 1f - (item.Position - other.Position).sqrMagnitude / (spacing * spacing));
            }
            return penalty;
        }

        private Vector2 Clamp(Body item, Vector2 point)
        {
            var area = _layers[item.Depth].area;
            float margin = item.Side * (item.Large ? .708f : .44f);
            var limit = Vector2.Max(Vector2.zero, area.size * .5f - Vector2.one * margin);
            return Vector2.Max(area.center - limit, Vector2.Min(point, area.center + limit));
        }

        private void Lower(Body item)
        {
            float factor = _layers[item.Depth].scale;
            item.Depth++;
            item.Scale *= _layers[item.Depth].scale / factor;
        }

        public void PlaceShuffled(int index, Vector2 point, float angle)
        {
            var item = _items[index];
            item.Rotate(angle);
            item.Position = Clamp(item, point);
            if (Measure(index, true) < _settings.MinSupport) Arrange(index);
        }

        // 原始随机格为首选，优先在同层寻找落脚点，避免直接改变订单分布。
        public void Arrange(int index)
        {
            var item = _items[index];
            Vector2 start = item.Position;
            while (true)
            {
                var origin = Clamp(item, start);
                var best = origin;
                float bestScore = float.NegativeInfinity;
                void Try(Vector2 p)
                {
                    item.Position = Clamp(item, p);
                    // 支撑率有上限，距离惩罚已无法胜过最佳候选时跳过精测。
                    float distance = (item.Position - origin).magnitude / item.Side;
                    if (_settings.StableSupport - distance * .22f <= bestScore) return;
                    float support = Measure(index);
                    if (support < _settings.MinSupport) return;
                    float score = Mathf.Min(support, _settings.StableSupport) - Crowding(index) * .6f - distance * .22f;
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
                Lower(item);
            }
        }

        // 只沿原支撑链传播；同一批移走的物件先一起标记，避免重复计算或重复播放。
        public void Release(IReadOnlyList<int> removed, List<int> moving)
        {
            moving.Clear();
            _changed.Clear();
            foreach (int index in removed)
            {
                _items[index].Active = false;
                _items[index].PreviousPosition = _items[index].Position;
                _items[index].Wave = -1;
                _changed.Add(index);
            }
            for (int i = _ordinary - 1; i >= 0; i--)
            {
                var item = _items[i];
                if (!item.Active) continue;
                int wave = -1;
                Vector2 gap = Vector2.zero;
                int lost = 0;
                foreach (int j in item.Supports)
                {
                    if (!_changed.Contains(j)) continue;
                    wave = Mathf.Max(wave, _items[j].Wave + 1);
                    gap += _items[j].PreviousPosition;
                    lost++;
                }
                if (lost == 0) continue;
                float previous = item.Coverage;
                float support = Measure(i, true);
                if (support >= _settings.StableSupport) continue;
                // 下层小幅转动可能只改变一两个采样点，不放大为整条链的晃动。
                if (support >= _settings.DropSupport && previous - support < .045f) continue;

                item.Wave = wave;
                item.Dropped = support < _settings.DropSupport;
                string name = item.Shape.Sprite.name;
                bool rolling = name.StartsWith("can-") || name.StartsWith("glass-") || name == "pet";
                float weight = item.Large ? .5f : rolling ? 1f : .75f;
                var start = item.Position;
                item.PreviousPosition = start;
                float oldAngle = item.Angle;
                Vector2 direction = gap / lost - start;
                float amount = support >= _settings.MinSupport ? .15f : 1f;
                float turn = Mathf.Sign(direction.x) * _settings.MaxTurn * weight * Random.Range(.35f, 1f);
                item.Rotate(oldAngle - turn * (amount < 1f ? .5f : 1f));
                Vector2 shift = Vector2.ClampMagnitude(direction * .25f, item.Side * _settings.MaxShift * weight * amount);
                if (item.Dropped)
                {
                    // 不映射到区域中心。只在超出新层范围时，额外收回到最近的合法边界。
                    do
                    {
                        Lower(item);
                        item.Position = Clamp(item, start + shift);
                    } while (Measure(i) < _settings.DropSupport);
                }
                else
                {
                    item.Position = Clamp(item, start + shift);
                    float after = Measure(i);
                    if (after < _settings.DropSupport || after < support - .04f)
                    {
                        item.Position = start;
                        item.Rotate(oldAngle);
                        continue;
                    }
                }
                Measure(i, true);
                moving.Add(i);
                _changed.Add(i);
            }
        }
    }
}
