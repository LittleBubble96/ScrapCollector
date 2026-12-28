using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GameLogic.GamePlay.CorePlay.View
{
    internal sealed class ScrapMask
    {
        public readonly int Size;
        public readonly ulong Samples;
        public readonly byte[] Bits, Edge;

        private ScrapMask(BinaryReader reader)
        {
            Size = reader.ReadByte();
            if (Size != 64 && Size != 128) throw new InvalidDataException("ScrapMasks size");
            Samples = reader.ReadUInt64();
            Bits = reader.ReadBytes(Size * Size / 8);
            int count = reader.ReadUInt16();
            Edge = reader.ReadBytes(count);
            if (Samples == 0 || count == 0 || (count & 1) != 0 || Edge.Length != count)
                throw new InvalidDataException("ScrapMasks data");
        }

        public static Dictionary<string, ScrapMask> Read(byte[] data)
        {
            using var reader = new BinaryReader(new MemoryStream(data, false));
            if (reader.ReadInt32() != 0x314D4353) throw new InvalidDataException("ScrapMasks header");
            int count = reader.ReadInt32();
            var masks = new Dictionary<string, ScrapMask>();
            for (int i = 0; i < count; i++) masks.Add(reader.ReadString(), new ScrapMask(reader));
            return masks;
        }
    }

    internal sealed class ScrapSpriteShape
    {
        public readonly Sprite Sprite;
        public readonly Sprite Shadow;
        public readonly float Side;
        public readonly Vector2[] Samples;
        private readonly Bounds _bounds;
        private readonly Vector2 _min, _scale;
        private readonly ScrapMask _mask;

        public ScrapSpriteShape(Sprite sprite, ScrapMask mask, Sprite shadow = null)
        {
            Sprite = sprite;
            Shadow = shadow;
            _mask = mask;
            // 以原图坐标为准，独立于图集 UV、裁边和 Sprite 渲染网格。
            var size = sprite.rect.size / sprite.pixelsPerUnit;
            _min = -sprite.pivot / sprite.pixelsPerUnit;
            _bounds = new Bounds(_min + size * .5f, size);
            _scale = new Vector2(mask.Size / size.x, mask.Size / size.y);
            Side = Mathf.Max(size.x, size.y);
            int count = 0;
            for (ulong bits = mask.Samples; bits != 0; bits &= bits - 1) count++;
            Samples = new Vector2[count];
            int next = 0;
            for (int i = 0; i < 64; i++)
                if ((mask.Samples & (1UL << i)) != 0)
                    Samples[next++] = _min + Vector2.Scale(size, new Vector2(i % 8 + .5f, i / 8 + .5f)) / 8;
        }

        public Rect ProjectBounds(Matrix4x4 pose)
        {
            var center = pose.MultiplyPoint3x4(_bounds.center);
            var e = _bounds.extents;
            float x = Mathf.Abs(pose.m00) * e.x + Mathf.Abs(pose.m01) * e.y + .0001f;
            float y = Mathf.Abs(pose.m10) * e.x + Mathf.Abs(pose.m11) * e.y + .0001f;
            return Rect.MinMaxRect(center.x - x, center.y - y, center.x + x, center.y + y);
        }

        public bool Contains(Vector2 point)
        {
            int x = Mathf.FloorToInt((point.x - _min.x) * _scale.x);
            int y = Mathf.FloorToInt((point.y - _min.y) * _scale.y);
            return Hit(x, y);
        }

        private bool Hit(int x, int y)
        {
            int n = _mask.Size;
            return (uint)x < n && (uint)y < n &&
                   (_mask.Bits[(y * n + x) >> 3] & (1 << (x & 7))) != 0;
        }

        public bool CoversSample(Vector2 point) => Contains(point);

        // 将支撑物的平移、逆旋转、缩放和栅格映射合并，每对候选只计算一次。
        internal readonly struct SupportProjection
        {
            private readonly ScrapSpriteShape _shape;
            private readonly float _ax, _bx, _ay, _by, _tx, _ty;

            internal SupportProjection(ScrapSpriteShape shape, Vector2 pos, Vector2 axis, float scale)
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
        public bool Intersects(ScrapSpriteShape other, Matrix4x4 toOther, Matrix4x4 fromOther)
        {
            foreach (var p in Samples)
                if (other.Contains(toOther.MultiplyPoint3x4(p))) return true;
            return EdgeHits(other, toOther) || other.EdgeHits(this, fromOther);
        }

        private bool EdgeHits(ScrapSpriteShape other, Matrix4x4 m)
        {
            // 合并坐标变换，循环内只计算目标栅格位置。
            float sx = other._scale.x, sy = other._scale.y;
            float ax = sx * m.m00 / _scale.x, bx = sx * m.m01 / _scale.y;
            float ay = sy * m.m10 / _scale.x, by = sy * m.m11 / _scale.y;
            Vector2 offset = (Vector2)m.MultiplyPoint3x4(_min) - other._min;
            float tx = sx * offset.x + .5f * (ax + bx);
            float ty = sy * offset.y + .5f * (ay + by);
            var edge = _mask.Edge;
            for (int i = 0; i < edge.Length; i += 2)
            {
                int x = edge[i], y = edge[i + 1];
                if (other.Hit(Mathf.FloorToInt(ax*x + bx*y + tx), Mathf.FloorToInt(ay*x + by*y + ty)))
                    return true;
            }
            return false;
        }
    }
}
