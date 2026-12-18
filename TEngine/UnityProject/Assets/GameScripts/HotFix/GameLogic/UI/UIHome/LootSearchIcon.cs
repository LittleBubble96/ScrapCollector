using UnityEngine;
using UnityEngine.UI;

namespace GameLogic
{
    /// <summary>空心镜圈和圆角镜柄共用 UI 默认材质，无需额外贴图。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class LootSearchIcon : MaskableGraphic
    {
        public LootSearchIcon() => useLegacyMeshGeneration = false;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var cream = new Color32(255, 239, 210, 255);
            Vector2 center = new Vector2(-7, 7);
            const int segments = 48;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * (2 * Mathf.PI / segments);
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(center + direction * 26, cream, Vector2.zero);
                mesh.AddVert(center + direction * 19, cream, Vector2.zero);
                if (i == 0) continue;
                int start = i * 2 - 2;
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start + 1, start + 3, start + 2);
            }

            Vector2 end = new Vector2(28, -28);
            Vector2 edge = new Vector2(3.5f, 3.5f);
            Vector2 handle = new Vector2(9, -9);
            int index = mesh.currentVertCount;
            mesh.AddVert(handle - edge, cream, Vector2.zero);
            mesh.AddVert(handle + edge, cream, Vector2.zero);
            mesh.AddVert(end + edge, cream, Vector2.zero);
            mesh.AddVert(end - edge, cream, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
            int tip = mesh.currentVertCount;
            mesh.AddVert(end, cream, Vector2.zero);
            for (int i = 0; i <= 12; i++)
            {
                float angle = Mathf.PI * (.25f - i / 12f);
                mesh.AddVert(end + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * edge.magnitude, cream, Vector2.zero);
                if (i > 0) mesh.AddTriangle(tip, tip + i, tip + i + 1);
            }
        }
    }
}
