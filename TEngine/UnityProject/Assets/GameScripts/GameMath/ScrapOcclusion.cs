using System.Collections.Generic;
using UnityEngine;

namespace GameMath
{
    // Shared per sprite. The caller owns the immutable mask and sample arrays.
    public sealed class OverlapShape
    {
        internal readonly Vector2[] Samples;
        private readonly Vector2 _min, _scale;
        private readonly int _size;
        private readonly byte[] _bits, _edge;

        private readonly Bounds _bounds;
        public readonly float Side;

        public OverlapShape(Vector2[] samples, Vector2 min, Vector2 scale, int size, byte[] bits, byte[] edge, Bounds bounds, float side)
        {
            Samples = samples;
            _min = min;
            _scale = scale;
            _size = size;
            _bits = bits;
            _edge = edge;
            _bounds = bounds;
            Side = side;
        }

        internal bool Contains(Vector2 point)
        {
            int x = Mathf.FloorToInt((point.x - _min.x) * _scale.x);
            int y = Mathf.FloorToInt((point.y - _min.y) * _scale.y);
            return Hit(x, y);
        }

        private bool Hit(int x, int y)
        {
            int n = _size;
            return (uint)x < n && (uint)y < n &&
                   (_bits[(y * n + x) >> 3] & (1 << (x & 7))) != 0;
        }

        public Rect ProjectBounds(Matrix4x4 pose)
        {
            var center = pose.MultiplyPoint3x4(_bounds.center);
            var e = _bounds.extents;
            float x = Mathf.Abs(pose.m00) * e.x + Mathf.Abs(pose.m01) * e.y + .0001f;
            float y = Mathf.Abs(pose.m10) * e.x + Mathf.Abs(pose.m11) * e.y + .0001f;
            return Rect.MinMaxRect(center.x - x, center.y - y, center.x + x, center.y + y);
        }

        // 将支撑物的平移、逆旋转、缩放和栅格映射合并，每对候选只计算一次。
        internal readonly struct SupportProjection
        {
            private readonly OverlapShape _shape;
            private readonly float _ax, _bx, _ay, _by, _tx, _ty;

            internal SupportProjection(OverlapShape shape, Vector2 pos, Vector2 axis, float scale)
            {
                _shape = shape;
                float x = shape._scale.x / scale, y = shape._scale.y / scale;
                _ax = axis.x * x;
                _bx = axis.y * x;
                _ay = -axis.y * y;
                _by = axis.x * y;
                _tx = -shape._min.x * shape._scale.x - pos.x * _ax - pos.y * _bx;
                _ty = -shape._min.y * shape._scale.y - pos.x * _ay - pos.y * _by;
            }

            public bool Contains(Vector2 p) => _shape.Hit(
                Mathf.FloorToInt(_ax * p.x + _bx * p.y + _tx),
                Mathf.FloorToInt(_ay * p.x + _by * p.y + _ty));
        }

        internal SupportProjection ProjectSupport(Vector2 pos, Vector2 axis, float scale) =>
            new SupportProjection(this, pos, axis, scale);

        // 容器先测内部采样，再双向投影细边界，处理旋转、缩放和完全包含。
        internal bool Intersects(OverlapShape other, Matrix4x4 toOther, Matrix4x4 fromOther)
        {
            foreach (var p in Samples)
                if (other.Contains(toOther.MultiplyPoint3x4(p))) return true;
            return EdgeHits(other, toOther) || other.EdgeHits(this, fromOther);
        }

        private bool EdgeHits(OverlapShape other, Matrix4x4 m)
        {
            // 合并坐标变换，循环内只计算目标栅格位置。
            float sx = other._scale.x, sy = other._scale.y;
            float ax = sx * m.m00 / _scale.x, bx = sx * m.m01 / _scale.y;
            float ay = sy * m.m10 / _scale.x, by = sy * m.m11 / _scale.y;
            Vector2 offset = (Vector2)m.MultiplyPoint3x4(_min) - other._min;
            float tx = sx * offset.x + .5f * (ax + bx);
            float ty = sy * offset.y + .5f * (ay + by);
            var edge = _edge;
            for (int i = 0; i < edge.Length; i += 2)
            {
                int x = edge[i], y = edge[i + 1];
                if (other.Hit(Mathf.FloorToInt(ax*x + bx*y + tx), Mathf.FloorToInt(ay*x + by*y + ty)))
                    return true;
            }
            return false;
        }
    }

    public struct OverlapBody
    {
        public OverlapShape Shape;
        public Matrix4x4 LocalPose, InversePose;
        public bool IsBox;
        public Rect CellBounds;
        public Vector3 Position, Scale;
        public Quaternion Rotation;
        internal int Seen;
    }

    public static class ScrapOcclusion
    {
        public const int GridSize = 8;

        public static int Cell(float value, float scale) =>
            Mathf.Clamp(Mathf.FloorToInt(value * scale + GridSize / 2), 0, GridSize - 1);

        // Empty shapes are collected. Keep the same grid for subsequent taps and moves.
        public static void Build(OverlapBody[] bodies, int count, Vector2 scale,
            List<int>[] cells, List<int> pairs)
        {
            pairs.Clear();
            foreach (var cell in cells) cell?.Clear();
            for (int i = 0; i < count; i++)
            {
                ref var body = ref bodies[i];
                if (body.Shape == null) continue;
                body.Seen = -1;
                body.LocalPose = Matrix4x4.TRS(body.Position, body.Rotation, body.Scale);
                body.InversePose = body.LocalPose.inverse;
                var rect = body.CellBounds = body.Shape.ProjectBounds(body.LocalPose);
                int right = Cell(rect.xMax, scale.x), top = Cell(rect.yMax, scale.y);
                int left = Cell(rect.xMin, scale.x);
                for (int y = Cell(rect.yMin, scale.y); y <= top; y++)
                for (int x = left; x <= right; x++)
                {
                    var cell = cells[y * GridSize + x] ??= new List<int>();
                    foreach (int j in cell)
                    {
                        ref var above = ref bodies[j];
                        if (above.Seen == i) continue;
                        above.Seen = i;
                        if (!above.CellBounds.Overlaps(rect) || !Touches(above, body)) continue;
                        pairs.Add(j);
                        pairs.Add(i);
                    }
                    cell.Add(i);
                }
            }
        }

        public static bool Touches(OverlapBody above, OverlapBody below)
        {
            if (below.IsBox)
                return above.Shape.Intersects(below.Shape,
                    below.InversePose * above.LocalPose, above.InversePose * below.LocalPose);
            return Overlaps(above, below) || Overlaps(below, above);
        }

        private static bool Overlaps(in OverlapBody source, in OverlapBody target)
        {
            var toTarget = target.InversePose * source.LocalPose;
            foreach (Vector2 sample in source.Shape.Samples)
                if (target.Shape.Contains(toTarget.MultiplyPoint3x4(sample))) return true;
            return false;
        }
    }
}
