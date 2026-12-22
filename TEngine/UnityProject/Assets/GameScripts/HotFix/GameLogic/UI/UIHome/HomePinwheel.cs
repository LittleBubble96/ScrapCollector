using UnityEngine;
using UnityEngine.UI;

namespace GameLogic
{
    // 按四张原图的轮轴与叶片下沿划分网格。杆与底座静止，叶片共用原图和材质。
    internal sealed class HomePinwheel : BaseMeshEffect
    {
        static readonly Vector2[][] Cuts =
        {
            new[]{new Vector2(0,79),new Vector2(39,79),new Vector2(44,91),new Vector2(55,100),new Vector2(69,107),new Vector2(113,100)},
            new[]{new Vector2(0,106),new Vector2(40,106),new Vector2(55,79),new Vector2(84,101),new Vector2(115,101)},
            new[]{new Vector2(0,105),new Vector2(28,105),new Vector2(60,68),new Vector2(76,87),new Vector2(111,97)},
            new[]{new Vector2(0,72),new Vector2(30,72),new Vector2(34,67),new Vector2(50,81),new Vector2(87,87)}
        };
        static readonly Vector2[] Hubs = {new(56,50),new(57,52),new(63,54),new(46,42)};
        [SerializeField] int variant;
        [SerializeField] float speed;
        public void Init(int index,float turns)
        {
            variant=index;
            speed=turns;
            graphic.SetVerticesDirty();
        }

        void Update()
        {
            if(graphic.enabled && speed!=0) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount!=4) return;
            var a=UIVertex.simpleVert;
            var b=a;
            mesh.PopulateUIVertex(ref a,0);
            mesh.PopulateUIVertex(ref b,2);
            mesh.Clear();
            var cut=Cuts[variant];
            var hub=Hubs[variant];
            float width=cut[cut.Length-1].x;
            float height=variant switch {1=>133,3=>121,_=>140};
            float angle=-Time.unscaledTime*speed*2*Mathf.PI;
            float c=Mathf.Cos(angle),s=Mathf.Sin(angle);
            void Vertex(float x,float y,bool spin)
            {
                var uv=new Vector2(x/width,1-y/height);
                var v=a;
                v.uv0=new Vector2(Mathf.Lerp(a.uv0.x,b.uv0.x,uv.x),Mathf.Lerp(a.uv0.y,b.uv0.y,uv.y));
                if(spin)
                {
                    float dx=x-hub.x,dy=y-hub.y;
                    x=hub.x+dx*c-dy*s;
                    y=hub.y+dx*s+dy*c;
                }
                v.position=new Vector3(Mathf.LerpUnclamped(a.position.x,b.position.x,x/width),
                    Mathf.LerpUnclamped(a.position.y,b.position.y,1-y/height),0);
                mesh.AddVert(v);
            }
            for(int pass=0;pass<2;pass++)
            {
                bool spin=pass==1;
                int start=mesh.currentVertCount;
                for(int i=0;i<cut.Length;i++)
                {
                    var pt=cut[i];
                    Vertex(pt.x,spin?pt.y:height,spin);
                    Vertex(pt.x,spin?0:pt.y,spin);
                    if(i==0)continue;
                    int j=start+2*i;
                    mesh.AddTriangle(j-2,j-1,j+1);
                    mesh.AddTriangle(j+1,j,j-2);
                }
            }
        }
    }
}
