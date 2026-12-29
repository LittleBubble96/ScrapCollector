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

    // PieceView shares these fields with the AOT search, including poses
    // updated while a previous pickup is still animating.
    public class BouncePiece
    {
        public SupportBody Body;
        public Transform Transform;
        public Sprite BounceSprite;
        public Matrix4x4 LandingPose, RestInverse, LocalPose, InversePose;
        public Rect RestBounds, CellBounds;
    }

    public sealed class BounceSearch
    {
        private readonly HashSet<int> _neighbors = new HashSet<int>();
        private readonly List<int> _uncovered = new List<int>();
        private readonly List<ScrapOcclusion.RestCover> _covers = new List<ScrapOcclusion.RestCover>(32);
        private readonly List<(int index, float area, bool exposed)> _results =
            new List<(int, float, bool)>();
        private readonly List<int>[] _cells;
        private readonly int _ordinary;
        public readonly BouncePiece[] Pieces;

        public BounceSearch(int count, int ordinary, List<int>[] cells)
        {
            Pieces = new BouncePiece[count];
            _ordinary = ordinary;
            _cells = cells;
        }

        private void Gather(Rect rect, Vector2 scale)
        {
            _neighbors.Clear();
            int right = ScrapOcclusion.Cell(rect.xMax, scale.x);
            int top = ScrapOcclusion.Cell(rect.yMax, scale.y);
            int left = ScrapOcclusion.Cell(rect.xMin, scale.x);
            for (int y = ScrapOcclusion.Cell(rect.yMin, scale.y); y <= top; y++)
            for (int x = left; x <= right; x++)
            {
                var cell = _cells[y * ScrapOcclusion.GridSize + x];
                if (cell == null) continue;
                foreach (int i in cell) _neighbors.Add(i);
            }
        }

        public int IndexAt(int rank) => _results[rank].index;
        public bool ExposedAt(int rank) => _results[rank].exposed;

        public int Find(int removed, Vector2 scale, HashSet<int> moved)
        {
            _results.Clear();
            var taken = Pieces[removed];
            Gather(taken.CellBounds, scale);
            _uncovered.Clear();
            foreach (int i in _neighbors)
                if (i > removed && i < _ordinary && Pieces[i].Body.Active &&
                    taken.CellBounds.Overlaps(Pieces[i].CellBounds)) _uncovered.Add(i);

            foreach (int i in _uncovered)
            {
                var piece = Pieces[i];
                var shape = piece.Body.Shape;
                ulong mask = ScrapOcclusion.BounceMask(shape, taken.Body.Shape,
                    taken.InversePose * piece.LocalPose);
                if (mask == 0) continue;
                _covers.Clear();
                Gather(piece.RestBounds, scale);
                // The grid still indexes moving pieces at their old positions.
                foreach (int j in moved) _neighbors.Add(j);
                foreach (int j in _neighbors)
                {
                    var above = Pieces[j];
                    if (j < i && above.Body.Active && piece.RestBounds.Overlaps(above.RestBounds))
                        _covers.Add(new ScrapOcclusion.RestCover(above.Body.Shape, above.RestBounds, above.RestInverse));
                }
                var pose = moved.Contains(i) ? piece.LandingPose : piece.LocalPose;
                int revealed = ScrapOcclusion.CountRevealed(shape, pose, mask, _covers, out bool exposed);
                if (revealed < 2 || revealed < shape.Samples.Length * .10f) continue;
                Vector2 size = piece.BounceSprite.bounds.size * piece.Transform.localScale.x;
                _results.Add((i, revealed * size.x * size.y, exposed));
            }
            _results.Sort((a, b) => b.area.CompareTo(a.area));
            return Mathf.Min(2, _results.Count);
        }
    }

    public static class ScrapOcclusion
    {
        public readonly struct RestCover
        {
            private readonly OverlapShape _shape;
            private readonly Rect _bounds;
            private readonly Matrix4x4 _inverse;

            public RestCover(OverlapShape shape, Rect bounds, Matrix4x4 inverse)
            {
                _shape = shape;
                _bounds = bounds;
                _inverse = inverse;
            }

            internal bool Covers(Vector2 point) =>
                _bounds.Contains(point) && _shape.Contains(_inverse.MultiplyPoint3x4(point));
        }

        // The mask has at most 8x8 samples. Reject impossible bounces before
        // gathering neighbours, then test visibility at the landing pose.
        public static ulong BounceMask(OverlapShape piece, OverlapShape taken, Matrix4x4 toTaken)
        {
            ulong mask = 0;
            int hits = 0;
            var samples = piece.Samples;
            for (int k = 0; k < samples.Length; k++)
            {
                if (!taken.Contains(toTaken.MultiplyPoint3x4(samples[k]))) continue;
                mask |= 1UL << k;
                hits++;
            }
            return hits < 2 || hits < samples.Length * .10f ? 0 : mask;
        }

        public static int CountRevealed(OverlapShape piece, Matrix4x4 pose, ulong mask,
            List<RestCover> covers, out bool exposed)
        {
            exposed = true;
            int revealed = 0;
            for (int k = 0; k < piece.Samples.Length; k++)
            {
                bool inside = (mask & (1UL << k)) != 0;
                if (!inside && !exposed) continue;
                Vector2 point = pose.MultiplyPoint3x4(piece.Samples[k]);
                bool covered = false;
                foreach (var cover in covers)
                {
                    if (!cover.Covers(point)) continue;
                    covered = true;
                    break;
                }
                if (covered) exposed = false;
                else if (inside) revealed++;
            }
            return revealed;
        }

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
