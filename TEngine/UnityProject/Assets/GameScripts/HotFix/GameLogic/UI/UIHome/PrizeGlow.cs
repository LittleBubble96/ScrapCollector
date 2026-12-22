using UnityEngine;
using UnityEngine.UI;

namespace GameLogic
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class PrizeGlow : MaskableGraphic
    {
        public PrizeGlow() => useLegacyMeshGeneration = false;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var radius = rectTransform.rect.size * .5f;
            var center = new Color32(255, 255, 225, 255);
            var edge = new Color32(255, 250, 182, 0);
            mesh.AddVert(Vector3.zero, center, Vector2.zero);
            const int count = 96;
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2 * Mathf.PI / count;
                var v = new Vector3(radius.x * Mathf.Cos(angle), radius.y * Mathf.Sin(angle));
                mesh.AddVert(v, edge, Vector2.zero);
                mesh.AddTriangle(0, i+1, (i+1)%count+1);
            }
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI / 8;
                int start = mesh.currentVertCount;
                mesh.AddVert(Vector3.zero, center, Vector2.zero);
                for (int side = -1; side <= 1; side += 2)
                {
                    float a = angle + .085f * side;
                    var v = new Vector3(radius.x * Mathf.Cos(a), radius.y * Mathf.Sin(a));
                    mesh.AddVert(v * .76f, new Color32(255,255,201,160), Vector2.zero);
                    mesh.AddVert(v, edge, Vector2.zero);
                }
                mesh.AddTriangle(start,start+1,start+3);
                mesh.AddTriangle(start+1,start+2,start+3);
                mesh.AddTriangle(start+3,start+2,start+4);
            }
        }
    }
}
