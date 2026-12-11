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

        public ScrapSpriteShape(Sprite sprite)
        {
            Sprite = sprite;
            _vertices = sprite.vertices;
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
