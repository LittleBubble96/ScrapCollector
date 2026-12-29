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
        public readonly GameMath.OverlapShape Overlap;
        public readonly Sprite Sprite;
        public readonly Sprite Shadow;
        public readonly float Side;
        public readonly Vector2[] Samples;
        public readonly string Name;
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
            Name = sprite.name;
            var bounds = new Bounds(_min + size * .5f, size);
            _scale = new Vector2(mask.Size / size.x, mask.Size / size.y);
            Side = Mathf.Max(size.x, size.y);
            int count = 0;
            for (ulong bits = mask.Samples; bits != 0; bits &= bits - 1) count++;
            Samples = new Vector2[count];
            int next = 0;
            for (int i = 0; i < 64; i++)
                if ((mask.Samples & (1UL << i)) != 0)
                    Samples[next++] = _min + Vector2.Scale(size, new Vector2(i % 8 + .5f, i / 8 + .5f)) / 8;
            Overlap = new GameMath.OverlapShape(Samples, _min, _scale, mask.Size, mask.Bits, mask.Edge, bounds, Side);
        }

        public Rect ProjectBounds(Matrix4x4 pose) => Overlap.ProjectBounds(pose);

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

    }
}
