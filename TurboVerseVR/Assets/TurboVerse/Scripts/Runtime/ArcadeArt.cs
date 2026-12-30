using System.Collections.Generic;
using UnityEngine;

namespace TurboVerse
{
    public static class ArcadeArt
    {
        public static readonly Color Cyan = ColorFrom("#33E8FF");
        public static readonly Color Magenta = ColorFrom("#FF3DB4");
        public static readonly Color Gold = ColorFrom("#FFD348");
        public static readonly Color White = ColorFrom("#F5FCFF");
        public static readonly Color Navy = ColorFrom("#07122B");

        public static Color ColorFrom(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var color) ? color : Color.white;
        }

        public static string WorldName(WorldKind world) => world==WorldKind.Neon?"NEON":"TERRA";
        public static Color WorldColor(WorldKind world) => world == WorldKind.SciFi ? Cyan : Gold;

        public static Material Material(Color color, bool glow = false, bool transparent = false)
        {
            // Keep the shader in Resources: the player creates all road materials after scene load.
            var material = new Material(Resources.Load<Shader>("ArcadeSurface"));
            material.enableInstancing=true;
            material.color = color;
            material.SetFloat("_Lit", glow || transparent ? 0 : 1);
            if (transparent)
            {
                material.SetFloat("_ZWrite", 0);
                material.SetFloat("_Cull", 0);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = 3000;
            }
            return material;
        }

        public static GameObject Shape(Transform parent, string name, PrimitiveType type, Material material, Vector3 position, Vector3 scale)
        {
            var shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            Remove(shape.GetComponent<Collider>());
            shape.GetComponent<MeshRenderer>().sharedMaterial = material;
            return shape;
        }

        public static Mesh BoxMesh(Vector3 size)
        {
            var mesh = new Mesh { name = "Arcade box" };
            var x = size.x * 0.5f; var y = size.y * 0.5f; var z = size.z * 0.5f;
            mesh.vertices = new[]
            {
                new Vector3(-x,-y,-z), new Vector3(x,-y,-z), new Vector3(x,y,-z), new Vector3(-x,y,-z),
                new Vector3(-x,-y,z), new Vector3(x,-y,z), new Vector3(x,y,z), new Vector3(-x,y,z)
            };
            mesh.triangles = new[] {0,2,1,0,3,2,4,5,6,4,6,7,0,4,7,0,7,3,1,2,6,1,6,5,3,7,6,3,6,2,0,1,5,0,5,4};
            mesh.RecalculateNormals();
            return mesh;
        }

        public static Mesh WedgeMesh(float width, float height, float depth)
        {
            var mesh = new Mesh { name = "Arcade wedge" };
            var x = width * 0.5f; var z = depth * 0.5f;
            mesh.vertices = new[] {new Vector3(-x,0,-z),new Vector3(x,0,-z),new Vector3(x,0,z),new Vector3(-x,0,z),new Vector3(0,height,0)};
            mesh.triangles = new[] {0,1,4,1,2,4,2,3,4,3,0,4,0,3,2,0,2,1};
            mesh.RecalculateNormals();
            return mesh;
        }

        public static Mesh MountainMesh()
        {
            const int sides=12;
            var mesh=new Mesh{name="Arcade mountain"};
            var vertices=new Vector3[sides*3+1];
            var triangles=new int[sides*15];
            vertices[vertices.Length-1]=new Vector3(0.08f,1,0);
            for(var ring=0;ring<3;ring++)
            for(var side=0;side<sides;side++)
            {
                var angle=side*Mathf.PI*2/sides;
                var variation=1+Mathf.Sin(side*3.7f+ring*1.3f)*0.15f;
                var radius=(ring==0?0.6f:ring==1?0.34f:0.14f)*variation;
                var height=ring==0?0:ring==1?0.38f+Mathf.Sin(side*2.1f)*0.08f:0.72f+Mathf.Sin(side*1.7f)*0.06f;
                vertices[ring*sides+side]=new Vector3(Mathf.Cos(angle)*radius,height,Mathf.Sin(angle)*radius);
            }
            var at=0;
            for(var ring=0;ring<2;ring++)
            for(var side=0;side<sides;side++)
            {
                var next=(side+1)%sides;var a=ring*sides+side;var b=ring*sides+next;var c=(ring+1)*sides+side;var d=(ring+1)*sides+next;
                triangles[at++]=a;triangles[at++]=b;triangles[at++]=c;triangles[at++]=b;triangles[at++]=d;triangles[at++]=c;
            }
            for(var side=0;side<sides;side++)
            {
                triangles[at++]=2*sides+side;triangles[at++]=2*sides+(side+1)%sides;triangles[at++]=vertices.Length-1;
            }
            mesh.vertices=vertices;mesh.triangles=triangles;mesh.RecalculateNormals();return mesh;
        }

        public static Mesh RingMesh(float outer, float inner, int segments = 48)
        {
            var mesh = new Mesh { name = "Arcade ring" };
            var vertices = new Vector3[segments * 2];
            var triangles = new int[segments * 6];
            for (var index = 0; index < segments; index++)
            {
                var angle = index * Mathf.PI * 2 / segments;
                var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                vertices[index * 2] = direction * outer;
                vertices[index * 2 + 1] = direction * inner;
                var next = (index + 1) % segments * 2;
                var at = index * 6;
                triangles[at] = index * 2; triangles[at + 1] = next; triangles[at + 2] = index * 2 + 1;
                triangles[at + 3] = next; triangles[at + 4] = next + 1; triangles[at + 5] = index * 2 + 1;
            }
            mesh.vertices = vertices; mesh.triangles = triangles; mesh.RecalculateNormals();
            return mesh;
        }

        public static Mesh RoundedPanel(bool frame=false)
        {
            const int corners=8;
            var mesh=new Mesh{name=frame?"Rounded banner frame":"Rounded banner"};
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            const float radius=.11f,inner=.085f;
            void Add(float x,float y)
            {
                vertices.Add(new Vector3(x,y,0));uv.Add(new Vector2(x+.5f,y+.5f));
            }
            if(!frame)Add(0,0);
            for(var corner=0;corner<4;corner++)
            {
                var cx=corner==0||corner==3?.5f-radius:-.5f+radius;
                var cy=corner<2?.5f-radius:-.5f+radius;
                for(var i=0;i<=corners;i++)
                {
                    var angle=(corner*90+i*90f/corners)*Mathf.Deg2Rad;
                    Add(cx+Mathf.Cos(angle)*radius,cy+Mathf.Sin(angle)*radius);
                    if(frame)Add(cx+Mathf.Cos(angle)*inner,cy+Mathf.Sin(angle)*inner);
                }
            }
            var count=frame?vertices.Count/2:vertices.Count-1;
            for(var i=0;i<count;i++)
            {
                var next=(i+1)%count;
                if(frame)
                {
                    var a=i*2;var b=next*2;
                    triangles.AddRange(new[]{a,a+1,b,b,a+1,b+1});
                }
                else triangles.AddRange(new[]{0,next+1,i+1});
            }
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            return mesh;
        }

        public static void Combine(Transform parent, string name, Material material, List<CombineInstance> instances)
        {
            if (instances.Count == 0) return;
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var mesh = new Mesh { name = name };
            mesh.CombineMeshes(instances.ToArray(), true, true);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        public static void Add(List<CombineInstance> instances, Mesh mesh, Vector3 position, Vector3 scale, Quaternion rotation = default)
        {
            if (rotation.x == 0 && rotation.y == 0 && rotation.z == 0 && rotation.w == 0) rotation = Quaternion.identity;
            instances.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(position, rotation, scale) });
        }

        public static Texture2D RoadTexture(WorldKind world)
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var stripe = ColorFrom("#E9F4ED");
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var grain = (Mathf.PerlinNoise(x * 0.71f, y * 0.71f) * 0.6f + Mathf.PerlinNoise(x * 0.17f, y * 0.17f) * 0.4f);
                var tire = Mathf.Abs(x % 32 - 16);
                var color = ColorFrom("#879198") * (.92f + grain * .08f - (tire >= 6 && tire <= 9 ? .035f : 0));
                if (world == WorldKind.SciFi)
                {
                    color = ColorFrom("#7C8DA5") * (.9f + grain * .1f);
                    if (x % 32 == 0 && y < 35) color = Color.Lerp(Color.white,Cyan,.3f);
                }
                if (x < 2 || x >= size-2) color = world == WorldKind.SciFi ? Cyan : stripe;
                else if (x % 32 == 0 && y < 35) color = stripe;
                color.a = 1;
                texture.SetPixel(x, y, color);
            }

            texture.Apply(true);
            return texture;
        }

        public static void Remove(Object value)
        {
            if (Application.isPlaying) Object.Destroy(value);
            else Object.DestroyImmediate(value);
        }

        public static Sprite Sprite(string name, int size, System.Func<int,int,Color> pixel)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++) texture.SetPixel(x, y, pixel(x, y));
            texture.Apply();
            return UnityEngine.Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
        }
    }
}
