using System.Collections.Generic;
using UnityEngine;

namespace GameMath
{
    public sealed class SupportBody
    {
        public OverlapShape Shape;
        public string Name;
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

    public sealed class ScrapSupport
    {
        private readonly SupportBody[] _items;
        private readonly Vector2[] _samples = new Vector2[64];
        private readonly int _bottom;
        private readonly int[] _heads, _next;

        private readonly HashSet<int> _changed = new HashSet<int>();
        private readonly (Rect area, float scale)[] _layers;

        public ScrapSupport(SupportBody[] items, (Rect area, float scale)[] layers)
        {
            _items = items;
            _layers = layers;
            _bottom = layers.Length - 1;
            _heads = new int[layers.Length];
            _next = new int[items.Length];
        }

        public Vector2 Clamp(SupportBody item, Vector2 point)
        {
            var area = _layers[item.Depth].area;
            float margin = item.Side * (item.Large ? .708f : .44f);
            var limit = Vector2.Max(Vector2.zero, area.size * .5f - Vector2.one * margin);
            return Vector2.Max(area.center - limit, Vector2.Min(point, area.center + limit));
        }

        public void Lower(SupportBody item)
        {
            float factor = _layers[item.Depth].scale;
            item.Depth++;
            item.Scale *= _layers[item.Depth].scale / factor;
        }

        // 只沿原支撑链传播；同一批移走的物件先一起标记，避免重复计算或重复播放。
        public void Release(IReadOnlyList<int> removed, List<int> moving, int ordinary,
            float stable, float drop, float min, float maxTurn, float maxShift)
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
            for (int i = ordinary - 1; i >= 0; i--)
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
                if (support >= stable) continue;
                // 下层小幅转动可能只改变一两个采样点，不放大为整条链的晃动。
                if (support >= drop && previous - support < .045f) continue;

                item.Wave = wave;
                item.Dropped = support < drop;
                string name = item.Name;
                bool rolling = name.StartsWith("can-") || name.StartsWith("glass-") || name == "pet";
                float weight = item.Large ? .5f : rolling ? 1f : .75f;
                var start = item.Position;
                item.PreviousPosition = start;
                float oldAngle = item.Angle;
                Vector2 direction = gap / lost - start;
                float amount = support >= min ? .15f : 1f;
                float turn = Mathf.Sign(direction.x) * maxTurn * weight * Random.Range(.35f, 1f);
                item.Rotate(oldAngle - turn * (amount < 1f ? .5f : 1f));
                Vector2 shift = Vector2.ClampMagnitude(direction * .25f, item.Side * maxShift * weight * amount);
                if (item.Dropped)
                {
                    // 不映射到区域中心。只在超出新层范围时，额外收回到最近的合法边界。
                    do
                    {
                        Lower(item);
                        item.Position = Clamp(item, start + shift);
                    } while (Measure(i) < drop);
                }
                else
                {
                    item.Position = Clamp(item, start + shift);
                    float after = Measure(i);
                    if (after < drop || after < support - .04f)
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

        // Only the current item can move during a placement search. Reuse the
        // depth lists across all trials, including trials on lower layers.
        public void PreparePlacement(int index)
        {
            for (int d = 0; d < _heads.Length; d++) _heads[d] = -1;
            for (int j = _items.Length - 1; j > index; j--)
            {
                var other = _items[j];
                if (!other.Active) continue;
                _next[j] = _heads[other.Depth];
                _heads[other.Depth] = j;
            }
        }

        public float PlacementCoverage(int index) => SampleCoverage(index, false, true);

        public float Crowding(int index, int ordinary)
        {
            var item = _items[index];
            float penalty = 0;
            for (int j = _heads[item.Depth]; (uint)j < (uint)ordinary; j = _next[j])
            {
                var other = _items[j];
                float spacing = .39f * (item.Side + other.Side);
                penalty += Mathf.Max(0, 1f - (item.Position - other.Position).sqrMagnitude / (spacing * spacing));
            }
            return penalty;
        }

        // Stable layouts only. Insert from back to front to preserve the original j > i order.
        public void MeasureAll(int ordinary)
        {
            for (int d = 0; d < _heads.Length; d++) _heads[d] = -1;
            for (int i = _items.Length - 1; i >= 0; i--)
            {
                var item = _items[i];
                if (!item.Active) continue;
                if (i < ordinary)
                {
                    item.Supports.Clear();
                    item.Coverage = SampleCoverage(i, true, true);
                }
                _next[i] = _heads[item.Depth];
                _heads[item.Depth] = i;
            }
        }

        // 对支撑轮廓取并集，重叠的采样点只计一次。偏在一侧的支撑适当降权。
        public float Measure(int index, bool cache = false)
        {
            var item = _items[index];
            if (cache) item.Supports.Clear();
            float coverage = SampleCoverage(index, cache);
            if (cache) item.Coverage = coverage;
            return coverage;
        }

        private float SampleCoverage(int index, bool cache, bool grouped = false)
        {
            var item = _items[index];
            if (item.Depth == _bottom) return 1f;
            int count = item.Shape.Samples.Length;
            if (count == 0) return 0f;
            // 无相邻支撑物时直接返回，不必先变换全部采样点。
            bool prepared = false;
            Vector2 center = Vector2.zero;
            ulong mask = 0;
            int hits = 0;
            Vector2 contact = Vector2.zero;
            for (int j = grouped ? _heads[item.Depth + 1] : index + 1;
                 (uint)j < (uint)_items.Length; j = grouped ? _next[j] : j + 1)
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

    }
}
