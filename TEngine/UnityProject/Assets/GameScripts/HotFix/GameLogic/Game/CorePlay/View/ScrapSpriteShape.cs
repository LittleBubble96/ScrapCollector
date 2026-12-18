using System.Collections.Generic;
using UnityEngine;

namespace GameLogic.GamePlay.CorePlay.View
{
    /// <summary>缓存 Unity 导入的精灵网格，点击按轮廓命中，遮挡按轮廓上的采样点估算。</summary>
    internal sealed class ScrapSpriteShape
    {
        private readonly Vector2[] _vertices;
        private readonly ushort[] _triangles;
        private readonly Bounds _bounds;

        public readonly Sprite Sprite;
        public readonly float Side;
        public readonly Vector2[] Samples;
        // 排布时会反复检测候选位置。缓存精灵轮廓的小网格，点击仍使用三角形精确判断。
        private const int MaskSize = 16;
        private readonly bool[] _supportMask = new bool[MaskSize * MaskSize];
        private readonly Vector2 _maskScale;
        private readonly Vector2 _min;

        public ScrapSpriteShape(Sprite sprite)
        {
            Sprite = sprite;
            _vertices = sprite.vertices;
            _projected = new Vector2[_vertices.Length];
            _triangles = sprite.triangles;
            _bounds = sprite.bounds;
            Side = Mathf.Max(_bounds.size.x, _bounds.size.y);

            const int sampleSize = 8;
            var samples = new List<Vector2>();
            for (int y = 0; y < sampleSize; y++)
            for (int x = 0; x < sampleSize; x++)
            {
                Vector2 point = (Vector2)_bounds.min + Vector2.Scale(_bounds.size,
                    new Vector2((x + 0.5f) / sampleSize, (y + 0.5f) / sampleSize));
                if (Contains(point)) samples.Add(point);
            }
            Samples = samples.ToArray();
            _min = _bounds.min;
            _maskScale = new Vector2(MaskSize / _bounds.size.x, MaskSize / _bounds.size.y);
            for (int y = 0; y < MaskSize; y++)
            for (int x = 0; x < MaskSize; x++)
                _supportMask[y * MaskSize + x] = Contains(_min +
                    new Vector2((x + .5f) / _maskScale.x, (y + .5f) / _maskScale.y));
        }

        public bool SupportsPoint(Vector2 point)
        {
            int x = Mathf.FloorToInt((point.x - _min.x) * _maskScale.x);
            int y = Mathf.FloorToInt((point.y - _min.y) * _maskScale.y);
            return (uint)x < MaskSize && (uint)y < MaskSize && _supportMask[y * MaskSize + x];
        }

        // 判断容器是否完全露出以播放提示。把上层网格投影到容器局部空间，逐对检测三角形，
        // 避免稀疏采样漏掉边角相交。仅在布局或邻居位置变化时计算。
        private readonly Vector2[] _projected;

        public bool Intersects(ScrapSpriteShape other, Matrix4x4 toOther)
        {
            for (int i = 0; i < _vertices.Length; i++)
                _projected[i] = toOther.MultiplyPoint3x4(_vertices[i]);

            for (int i = 0; i < _triangles.Length; i += 3)
            {
                Vector2 a = _projected[_triangles[i]];
                Vector2 b = _projected[_triangles[i+1]];
                Vector2 c = _projected[_triangles[i+2]];
                for (int j = 0; j < other._triangles.Length; j += 3)
                {
                    Vector2 d = other._vertices[other._triangles[j]];
                    Vector2 e = other._vertices[other._triangles[j+1]];
                    Vector2 f = other._vertices[other._triangles[j+2]];
                    if (!Separated(a,b,c,d,e,f) && !Separated(d,e,f,a,b,c)) return true;
                }
            }
            return false;
        }

        private static bool Separated(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector2 e, Vector2 f)
        {
            // 两个三角形只接触、没有面积重叠时，允许拾取。
            bool Outside(Vector2 start, Vector2 end, Vector2 inside)
            {
                Vector2 edge = end - start;
                float sign = Mathf.Sign(Cross(edge,inside-start));
                return sign * Cross(edge,d-start) <= 0 && sign * Cross(edge,e-start) <= 0 &&
                       sign * Cross(edge,f-start) <= 0;
            }
            return Outside(a,b,c) || Outside(b,c,a) || Outside(c,a,b);
        }

        public bool Contains(Vector2 point)
        {
            if (!_bounds.Contains(point)) return false;
            for (int i = 0; i < _triangles.Length; i += 3)
            {
                Vector2 a = _vertices[_triangles[i]];
                Vector2 b = _vertices[_triangles[i + 1]];
                Vector2 c = _vertices[_triangles[i + 2]];
                float ab = Cross(b - a, point - a);
                float bc = Cross(c - b, point - b);
                float ca = Cross(a - c, point - c);
                if ((ab >= 0f && bc >= 0f && ca >= 0f) || (ab <= 0f && bc <= 0f && ca <= 0f)) return true;
            }
            return false;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
