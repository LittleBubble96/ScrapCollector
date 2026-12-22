using UnityEngine;
using UnityEngine.UI;

namespace GameLogic
{
    // 共享一个白色 UI 材质，弧边与阴影直接生成顶点。
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ShopAwning : MaskableGraphic
    {
        public ShopAwning() => useLegacyMeshGeneration=false;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect=rectTransform.rect;
            const int count=11, segments=14;
            float width=rect.width/count;
            for(int pass=0;pass<2;pass++)
            for(int i=0;i<count;i++)
            {
                Color baseColor=i%2==0 ? new Color32(131,199,155,255) : new Color32(255,238,205,255);
                float center=rect.xMin+width*(i+.5f);
                int first=mesh.currentVertCount;
                for(int j=0;j<=segments;j++)
                {
                    float angle=Mathf.PI*j/segments;
                    float x=-Mathf.Cos(angle);
                    float edge=rect.yMin+width*.48f*(1-Mathf.Sin(angle))+7;
                    float offset=pass==0?-6:0;
                    void V(float px,float y,float shade)
                    {
                        Color tint=pass==0 ? new Color(0.33f,.17f,.03f,.12f) : baseColor*new Color(shade,shade,shade,1);
                        mesh.AddVert(new Vector3(px,y+offset,0),tint,Vector2.zero);
                    }
                    float px=center+x*width*.5f;
                    V(px,edge,.79f);
                    V(px,edge+6,.95f);
                    V(px,rect.yMin+width*.62f,1.03f);
                    V(rect.center.x+(px-rect.center.x)*.962f,rect.yMax,.94f);
                    if(j==0)continue;
                    for(int k=first+(j-1)*4;k<first+(j-1)*4+3;k++)
                    {
                        mesh.AddTriangle(k,k+1,k+5);
                        mesh.AddTriangle(k+5,k+4,k);
                    }
                }
            }
        }
    }
}
