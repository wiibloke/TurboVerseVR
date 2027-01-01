using UnityEngine;

namespace TurboVerse
{
    // The cabin authored in Tools/Blender/turboverse_cockpit.py. Its origin is the driver's eye, and the
    // mounts below mirror WHEEL_AT, CENTRE_SCREEN and SIDE_SCREEN in that script.
    internal static class CockpitInterior
    {
        private static readonly Vector3 WheelAt=new Vector3(0,-.31f,.58f),CentreScreen=new Vector3(0,-.268f,.812f),SideScreen=new Vector3(.400f,-.318f,.766f);
        private const float WheelPitch=22,CentrePitch=18,SidePitch=20,SideYaw=22,ScreenInset=.011f;

        public static Transform Build(Transform shell)
        {
            var asset=Resources.Load<GameObject>("Cockpit/RL_CockpitGT");
            if(!asset)throw new System.InvalidOperationException("Missing Resources/Cockpit/RL_CockpitGT.fbx; regenerate it with Tools/Blender/turboverse_cockpit.py.");
            var theme=shell.gameObject.AddComponent<CockpitTheme>();
            theme.Build();
            Part(asset,"Cockpit_body","Cockpit body",shell,theme.Material);
            var column=new GameObject("Steering column").transform;
            column.SetParent(shell,false);
            column.localPosition=WheelAt;column.localRotation=Quaternion.Euler(WheelPitch,0,0);
            return Part(asset,"Steering_wheel","Steering wheel",column,theme.Material);
        }

        /// <summary>Places a display in the middle (0), left (-1) or right (1) recess of the dashboard.</summary>
        public static void Mount(Transform display,int side)
        {
            display.localRotation=side==0?Quaternion.Euler(CentrePitch,0,0):Quaternion.Euler(SidePitch,side*SideYaw,0);
            display.localPosition=(side==0?CentreScreen:new Vector3(side*SideScreen.x,SideScreen.y,SideScreen.z))+display.localRotation*Vector3.forward*ScreenInset;
        }

        private static Transform Part(GameObject asset,string source,string name,Transform parent,Material material)
        {
            var filter=System.Array.Find(asset.GetComponentsInChildren<MeshFilter>(true),f=>f.name==source);
            if(!filter)throw new System.InvalidOperationException("RL_CockpitGT has no mesh "+source);
            return ArcadeMesh.Attach(parent,name,filter.sharedMesh,material).transform;
        }
    }

    internal sealed class CockpitTheme : MonoBehaviour
    {
        public Material Material {get;private set;}
        private static Texture2D surface;
        private WorldKind shown=(WorldKind)(-1);

        public void Build()
        {
            Material=new Material(Resources.Load<Shader>("Cockpit/RL_Cockpit")){name="Cockpit",enableInstancing=true};
            if(!surface)surface=Surface();
            Material.SetTexture("_Surface",surface);
            Apply(WorldKind.Real);
        }

        public void Apply(WorldKind world)
        {
            if(shown==world)return;
            shown=world;
            var sci=world==WorldKind.SciFi;
            void Tint(string key,string real,string neon)=>Material.SetColor(key,ArcadeArt.ColorFrom(sci?neon:real));
            Tint("_Leather","#4B4E54","#30364A");
            Tint("_Suede","#3A3C41","#252A3A");
            Tint("_Carbon","#43474E","#2C3550");
            Tint("_Metal","#CDD2D9","#8FA6CC");
            Tint("_Gunmetal","#737983","#4A5A80");
            Tint("_Paint","#0A4BF2","#0A3BC8");
            Tint("_Stripe","#F4F7FF","#33E8FF");
            Tint("_Neon","#1FB9DC","#5CF4FF");
            Tint("_Amber","#FFC21A","#FFD65A");
            Tint("_Sky","#A9BEDD","#6A55C8");
            Tint("_Horizon","#F2F5FA","#C77BFF");
            Tint("_Sun","#FFF1DC","#BFD4FF");
            Material.SetFloat("_NeonPower",sci?1.35f:.8f);
            Material.SetFloat("_Spill",sci?1.5f:.45f);
        }

        // Tiling masks: R leather grain, G 2x2 carbon twill, B brushed metal.
        private static Texture2D Surface()
        {
            const int size=128;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true,true){name="Cockpit surfaces",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4};
            var random=new System.Random(38);
            var cells=new Vector2[170];
            for(var i=0;i<cells.Length;i++)cells[i]=new Vector2((float)random.NextDouble(),(float)random.NextDouble())*size;
            var brushed=new float[size];
            for(var i=0;i<size;i++)brushed[i]=(float)random.NextDouble();
            var pixels=new Color[size*size];
            for(var y=0;y<size;y++)for(var x=0;x<size;x++)
            {
                float near=1e9f,next=1e9f;
                foreach(var cell in cells)
                {
                    var dx=Mathf.Abs(x-cell.x);var dy=Mathf.Abs(y-cell.y);
                    dx=Mathf.Min(dx,size-dx);dy=Mathf.Min(dy,size-dy);
                    var d=dx*dx+dy*dy;
                    if(d<near){next=near;near=d;}else if(d<next)next=d;
                }
                var grain=Mathf.SmoothStep(0,1,(Mathf.Sqrt(next)-Mathf.Sqrt(near))/2.6f);
                int u=x/16,w=y/16;
                var warp=((u+w)&3)<2;
                var across=((warp?x:y)&15)/15f;
                var twill=(warp?.62f:.26f)+.34f*Mathf.Sin(across*Mathf.PI);
                pixels[y*size+x]=new Color(grain,twill,brushed[y]*.7f+(float)random.NextDouble()*.3f,1);
            }
            texture.SetPixels(pixels);texture.Apply(true,true);return texture;
        }

        private void OnDestroy(){if(Application.isPlaying)Destroy(Material);else DestroyImmediate(Material);}
    }
}
