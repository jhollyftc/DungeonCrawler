using UnityEngine;

namespace DungeonGen
{
    internal sealed class RecallJewel : MonoBehaviour
    {
        Mesh stone;
        Material face;
        Light glow;
        Vector3 origin;

        internal static RecallJewel Form(Vector3 point, Color? jewelColor=null)
        {
            var gem = new GameObject("Recall gem").AddComponent<RecallJewel>();
            gem.origin = gem.transform.position = point;
            gem.stone = new Mesh { name = "Double cut crystal" };
            var vertices = new System.Collections.Generic.List<Vector3>();
            var colors = new System.Collections.Generic.List<Color>();
            var indices = new System.Collections.Generic.List<int>();
            void Facet(Vector3 a, Vector3 b, Vector3 c, Color color)
            {
                int n = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                colors.Add(color); colors.Add(color); colors.Add(color);
                indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            }
            Vector3 Edge(int i,float height) => Quaternion.Euler(0,45*i,0)*new Vector3(0,height,.115f);
            for (int i=0;i<8;i++)
            {
                var a=Edge(i,.017f); var b=Edge(i+1,.017f);
                var c=Edge(i,-.017f); var d=Edge(i+1,-.017f);
                var hue = Color.Lerp(new Color(.015f,.31f,.33f),new Color(.32f,.89f,.78f),((i*5)%8)/7f);
                if(jewelColor.HasValue) hue=jewelColor.Value*(.63f+.37f*((i*5)%8)/7f);
                var gold = new Color(.59f,.39f,.16f) * (.64f+.19f*(i%3));
                for (int side=-1;side<=1;side+=2)
                {
                    var pole = Vector3.up*(side*.19f);
                    var l = side>0 ? a:c; var r = side>0 ? b:d;
                    var mid = (l+r)*.35f+pole*.42f;
                    var tint = side>0 ? hue : hue*.76f;
                    Facet(l,r,mid,tint*1.12f);
                    Facet(l,mid,pole,tint*.68f);
                    Facet(mid,r,pole,tint);
                    Facet(l,r,r*1.055f,gold*1.42f);
                    Facet(l,r*1.055f,l*1.055f,gold*1.42f);
                    var prong = Vector3.Lerp(l,pole,i%2==0 ? .34f : .17f)*1.035f;
                    Facet(l*1.055f,Vector3.Lerp(l,r,.16f)*1.055f,prong,gold);
                    Facet(r*1.055f,Vector3.Lerp(r,l,.16f)*1.055f,
                        Vector3.Lerp(r,pole,i%2==1 ? .34f : .17f)*1.035f,gold*1.4f);
                }
                var boss=(a+b+c+d)*.313f;
                Facet(c*1.055f,d*1.055f,boss,gold*.5f);
                Facet(b*1.055f,a*1.055f,boss,gold*1.25f);
                Facet(c*1.055f,a*1.055f,boss,gold);
                Facet(b*1.055f,d*1.055f,boss,gold*.76f);
            }
            gem.stone.SetVertices(vertices);
            gem.stone.SetColors(colors);
            gem.stone.SetTriangles(indices,0);
            gem.stone.RecalculateNormals();
            gem.face = new Material(Resources.Load<Shader>("RecallCrystal"));
            gem.gameObject.AddComponent<MeshFilter>().sharedMesh = gem.stone;
            gem.gameObject.AddComponent<MeshRenderer>().sharedMaterial = gem.face;
            gem.glow = gem.gameObject.AddComponent<Light>();
            gem.glow.color = new Color(.15f,1,.76f);
            gem.glow.range = 2.4f;
            return gem;
        }

        internal void Reveal(float t, Vector3 goal)
        {
            float take = Mathf.SmoothStep(0,1,(t-2.12f)/.88f);
            float size = Mathf.SmoothStep(0,1,t/.68f)*(1-take);
            transform.position = Vector3.Lerp(origin+Vector3.up*(.42f*size+.04f*Mathf.Sin(t*5)),goal,take);
            transform.localScale = Vector3.one*size;
            transform.rotation = Quaternion.Euler(8,t*108,12);
            glow.intensity = size*2.6f;
        }

        void OnDestroy() { Destroy(stone); Destroy(face); }
    }
}
