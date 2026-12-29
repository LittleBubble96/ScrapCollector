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

        public ScrapSupport(SupportBody[] items, int layers)
        {
            _items = items;
            _bottom = layers - 1;
            _heads = new int[layers];
            _next = new int[items.Length];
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
