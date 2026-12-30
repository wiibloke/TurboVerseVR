using System.Collections.Generic;
using UnityEngine;

namespace TurboVerse
{
    // Bake the coloured parts of a car or roadside cluster into one mesh, not one draw per part.
    internal sealed class ArcadeMesh
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> indices = new List<int>();
        private readonly List<Vector2> panelUV = new List<Vector2>();

        public static MeshRenderer Attach(Transform parent, string name, Mesh mesh, Material material)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        public Mesh Bake(string name, Mesh mesh = null, bool textureTerrain = false)
        {
            if (mesh == null) mesh = new Mesh { name = name };
            else mesh.Clear();
            mesh.SetVertices(vertices);
            if(textureTerrain)
                mesh.SetUVs(0,vertices.ConvertAll(p=>new Vector2(p.x+p.z,p.y+.5f*p.z)));
            else if(panelUV.Count==vertices.Count)mesh.SetUVs(0,panelUV);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private void Triangle(int a, int b, int c)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
        }

        public void Panel(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color)
            =>Panel(a,b,c,d,color,Vector2.zero,Vector2.right,Vector2.one,Vector2.up);

        public void Panel(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color,Vector2 ua,Vector2 ub,Vector2 uc,Vector2 ud)
        {
            var start=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            for(var i=0;i<4;i++)colors.Add(color);
            panelUV.Add(ua);panelUV.Add(ub);panelUV.Add(uc);panelUV.Add(ud);
            Triangle(start,start+2,start+1);Triangle(start,start+3,start+2);
        }

        public void Streak(Vector3 tail,Vector3 head,Vector3 halfWidth,Color color)
        {
            Panel(tail-halfWidth,head-halfWidth,head+halfWidth,tail+halfWidth,color);
            color.a=0;
            colors[colors.Count-1]=colors[colors.Count-4]=color;
        }

        private void Stitch(int first, int sides, int rows, Color color)
        {
            Color32 tint = color;
            for (var i = first; i < vertices.Count; i++) colors.Add(tint);
            for (var row = 0; row < rows-1; row++)
            for (var i = 0; i < sides; i++)
            {
                var a = first + row*sides + i;
                var b = first + row*sides + (i+1)%sides;
                Triangle(a,b,a+sides);
                Triangle(b,b+sides,a+sides);
            }
            var last = first + (rows-1)*sides;
            for (var i = 1; i < sides-1; i++)
            {
                Triangle(first,first+i+1,first+i);
                Triangle(last,last+i,last+i+1);
            }
        }

        public void Round(Color color, Vector3 center, Vector3 size, int sides,
            params (float height,float radius)[] rings)
        {
            var first = vertices.Count;
            foreach (var ring in rings)
            for (var i = 0; i < sides; i++)
            {
                var angle = i * (-2*Mathf.PI/sides);
                vertices.Add(center + new Vector3(Mathf.Cos(angle)*size.x*ring.radius,
                    size.y*ring.height,Mathf.Sin(angle)*size.z*ring.radius));
            }
            Stitch(first,sides,rings.Length,color);
        }

        public void Oval(Color color, Vector3 center, Vector3 radii)
        {
            Round(color,center,radii,9,(-1,.13f),(-.64f,.77f),(0,1),(.64f,.77f),(1,.13f));
        }

        public void Mountain(Color color,Vector3 center,Vector3 size,float seed)
        {
            var first=vertices.Count;
            var rings=new[]{(height:0f,radius:1f),(height:.28f,radius:.75f),(height:.65f,radius:.42f),(height:.9f,radius:.17f),(height:1f,radius:.04f)};
            foreach(var ring in rings)
            for(var i=0;i<18;i++)
            {
                var angle=i*Mathf.PI/9;
                var irregular=1+.11f*Mathf.Sin(angle*3+seed)+.07f*Mathf.Cos(angle*5-seed);
                var height=ring.height+(ring.height>0&&ring.height<1?Mathf.Sin(angle*3+seed)*.055f:0);
                vertices.Add(center+new Vector3(Mathf.Cos(angle)*size.x*ring.radius*irregular,size.y*height,Mathf.Sin(angle)*size.z*ring.radius*irregular));
            }
            Stitch(first,18,rings.Length,color);
        }

        public void Box(Color color, Vector3 center, Vector3 size, float roll = 0)
        {
            var first = vertices.Count;
            var rotation = Quaternion.Euler(roll,0,0);
            for (var z = -1; z <= 1; z += 2)
            {
                vertices.Add(center + rotation * new Vector3(-size.x,-size.y,z*size.z)*.5f);
                vertices.Add(center + rotation * new Vector3(size.x,-size.y,z*size.z)*.5f);
                vertices.Add(center + rotation * new Vector3(size.x,size.y,z*size.z)*.5f);
                vertices.Add(center + rotation * new Vector3(-size.x,size.y,z*size.z)*.5f);
            }
            Stitch(first,4,2,color);
        }

        public void Disc(Color color, Vector3 center, float radius, float width)
        {
            const int sides = 20;
            var first = vertices.Count;
            for (var side = -1; side <= 1; side += 2)
            for (var i = 0; i < sides; i++)
            {
                var angle = i * (2*Mathf.PI/sides);
                vertices.Add(center + new Vector3(side*width*.5f,Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius));
            }
            Stitch(first,sides,2,color);
        }

        // Ring in the local XY plane; start/end angles are measured from 12 o'clock.
        public void Torus(Color color,Vector3 center,float radius,float tube,float start=0,float end=Mathf.PI*2)
        {
            const int sides=8;
            var closed=end-start>=Mathf.PI*2-.001f;
            var segments=closed?48:Mathf.Max(3,Mathf.CeilToInt((end-start)/(Mathf.PI*2)*48));
            var first=vertices.Count;
            for(var j=0;j<=segments;j++)
            {
                var a=Mathf.Lerp(start,end,j/(float)segments);
                var outward=new Vector3(Mathf.Sin(a),Mathf.Cos(a),0);
                for(var k=0;k<sides;k++)
                {
                    var b=k*Mathf.PI*2/sides;
                    vertices.Add(center+outward*(radius+Mathf.Cos(b)*tube)+Vector3.forward*(Mathf.Sin(b)*tube));
                }
            }
            Stitch(first,sides,segments+1,color);
        }

        public void Yoke(Color color)
        {
            const int segments=40,sides=10;
            var start=vertices.Count;
            for(int j=0;j<=segments;j++)
            {
                var a=Mathf.Lerp(-.42f,Mathf.PI+.42f,j/(float)segments);
                for(int k=0;k<sides;k++)
                {
                    var b=k*Mathf.PI*2/sides;
                    var r=.034f*Mathf.Cos(b);
                    vertices.Add(new Vector3(Mathf.Cos(a)*(.35f+r),-Mathf.Sin(a)*(.196f+r),Mathf.Sin(b)*.04f));
                }
            }
            Stitch(start,sides,segments+1,color);
        }

        // Original classic car cross-sections, ordered rear to nose for Unity's +Z.
        public void Loft(Color color, params (float z,float width,float bottom,float top)[] sections)
            => LoftAt(0,color,sections);

        public void LoftAt(float lateral,Color color,params (float z,float width,float bottom,float top)[] sections)
        {
            var first = vertices.Count;
            foreach (var s in sections)
            {
                var bevel = Mathf.Min(.16f,(s.top-s.bottom)*.35f);
                void Point(float x,float y) => vertices.Add(new Vector3(lateral+x*s.width,y,s.z));
                Point(-.78f,s.bottom); Point(.78f,s.bottom);
                Point(.94f,s.bottom+bevel*.35f); Point(1,s.bottom+bevel);
                Point(1,s.top-bevel); Point(.94f,s.top-bevel*.35f);
                Point(.78f,s.top); Point(-.78f,s.top);
                Point(-.94f,s.top-bevel*.35f); Point(-1,s.top-bevel);
                Point(-1,s.bottom+bevel); Point(-.94f,s.bottom+bevel*.35f);
            }
            Stitch(first,12,sections.Length,color);
        }
    }
}
