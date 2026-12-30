#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using System.IO;

namespace RaceLegends.URP
{
    public class RaceLegendsLightingProfile : ScriptableObject
    {
        public string profileName;
        public Color ambient = Color.gray;
        public Color sunColor = Color.white;
        [Min(0f)] public float sunIntensity = 1f;
        public Vector3 sunEuler = new Vector3(35f, -28f, 0f);
        public AmbientMode ambientMode = AmbientMode.Flat;
        [Min(0f)] public float ambientIntensity = 1f;
        public Color fogColor = new Color(.5f,.55f,.6f);
        [Min(0f)] public float fogDensity = .002f;
        public bool fog = false;

        [ContextMenu("Apply To Open Scene")]
        public void Apply()
        {
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientLight = ambient;
            RenderSettings.ambientSkyColor = ambient;
            RenderSettings.ambientEquatorColor = ambient * .75f;
            RenderSettings.ambientGroundColor = ambient * .45f;
            RenderSettings.ambientIntensity = ambientIntensity;
            RenderSettings.fog = fog;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = fogDensity;
            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                var go = new GameObject("RL_Key_Directional_Light");
                Undo.RegisterCreatedObjectUndo(go, "Create Race Legends key light");
                sun = go.AddComponent<Light>();
                sun.type = LightType.Directional;
                RenderSettings.sun = sun;
            }
            sun.transform.rotation = Quaternion.Euler(sunEuler);
            sun.color = sunColor;
            sun.intensity = sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .75f;
            EditorUtility.SetDirty(sun);
            EditorUtility.SetDirty(this);
            Debug.Log("Applied Race Legends lighting profile: " + profileName);
        }
    }

    public static class RaceLegendsURPBuilder
    {
        const string Root = "Assets/RaceLegends";
        const string Mats = Root + "/Materials";
        const string Lights = Root + "/Lighting";
        const string Prefabs = Root + "/Prefabs";
        const string RealTex = Root + "/Textures/Real/";
        const string SciTex = Root + "/Textures/SciFi/";

        [MenuItem("Race Legends/URP 6.3/Build Materials, Lighting & Starter Prefabs")]
        public static void BuildAll()
        {
            EnsureFolders();
            AssetDatabase.Refresh();
            ConfigureTextureImports();
            BuildMaterials();
            BuildLightingProfiles();
            BuildPrefabs();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("Race Legends URP", "URP material library, four lighting profiles and starter environment prefabs created under Assets/RaceLegends. Review the Quest setup guide before applying post-processing.", "OK");
        }

        public static void BuildHeadless()
        {
            EnsureFolders();
            AssetDatabase.Refresh();
            ConfigureTextureImports();
            BuildMaterials();
            BuildLightingProfiles();
            BuildPrefabs();
            AssetDatabase.SaveAssets();
        }

        static void EnsureFolders()
        {
            foreach (var p in new[] { Mats, Lights, Prefabs })
                if (!AssetDatabase.IsValidFolder(p)) AssetDatabase.CreateFolder(Path.GetDirectoryName(p).Replace("\\", "/"), Path.GetFileName(p));
        }

        static void ConfigureTextureImports()
        {
            SetTexture(RealTex + "RL_Asphalt_Normal.png", true);
            SetTexture(RealTex + "RL_Gravel_Normal.png", true);
            SetTexture(RealTex + "RL_Grass_Normal.png", true);
            SetTexture(RealTex + "RL_Rock_Normal.png", true);
            SetTexture(SciTex + "RL_SciFiDeck_Normal.png", true);
            SetTexture(SciTex + "RL_SciFiIsland_Normal.png", true);
            SetTexture(SciTex + "RL_SciFiDeck_Emission.png", false);
        }
        static void SetTexture(string path, bool normal)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            var android = ti.GetPlatformTextureSettings("Android");
            android.name = "Android"; android.overridden = true; android.maxTextureSize = 512;
            android.format = TextureImporterFormat.ASTC_6x6; android.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SetPlatformTextureSettings(android);
            ti.SaveAndReimport();
        }

        static Texture2D Tex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        static Material Make(string name, string folder, string texName, Color tint, float metallic, float smooth, float normalScale, bool emission)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) { Debug.LogError("URP/Lit shader not found. Confirm URP is installed and active."); return null; }
            var m = new Material(shader) { name = name };
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_BumpScale", normalScale);
            var stem = folder + texName;
            m.SetTexture("_BaseMap", Tex(stem + "_Albedo.png"));
            m.SetTexture("_BumpMap", Tex(stem + "_Normal.png"));
            m.EnableKeyword("_NORMALMAP");
            if (emission)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.white * 1.15f);
                var em = Tex(SciTex + "RL_SciFiDeck_Emission.png");
                if (em != null) m.SetTexture("_EmissionMap", em);
            }
            var path = Mats + "/" + name + ".mat";
            var old = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (old != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void BuildMaterials()
        {
            Make("RL_Real_Asphalt", RealTex, "RL_Asphalt", new Color(.92f,.95f,.97f), .05f,.48f,.55f,false);
            Make("RL_Real_Gravel", RealTex, "RL_Gravel", Color.white, 0f,.28f,.7f,false);
            Make("RL_Real_Grass", RealTex, "RL_Grass", Color.white, 0f,.22f,.8f,false);
            Make("RL_Real_Rock", RealTex, "RL_Rock", Color.white, .02f,.3f,.8f,false);
            Make("RL_SciFi_TrackDeck", SciTex, "RL_SciFiDeck", new Color(.9f,.96f,1f), .42f,.72f,.5f,true);
            Make("RL_SciFi_FloatingIsland", SciTex, "RL_SciFiIsland", Color.white, .28f,.52f,.7f,false);
            Simple("RL_Real_LanePaint", new Color(.92f,.92f,.84f), 0f,.45f,Color.black);
            Simple("RL_Real_Guardrail", new Color(.34f,.39f,.42f), .72f,.78f,Color.black);
            Simple("RL_SciFi_CyanGlow", new Color(.02f,.45f,.8f), .2f,.6f,new Color(.02f,.65f,1f)*2.2f);
            Simple("RL_SciFi_MagentaGlow", new Color(.42f,.08f,.72f), .15f,.58f,new Color(.65f,.05f,1f)*1.7f);
            Simple("RL_SciFi_WhiteGlow", new Color(.6f,.85f,1f), .1f,.5f,new Color(.3f,.75f,1f)*1.3f);
        }
        static void Simple(string name, Color color, float metal, float smooth, Color emission)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit"); if (shader == null) return;
            var m = new Material(shader) { name = name };
            m.SetColor("_BaseColor", color); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            if (emission.maxColorComponent > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission); }
            var path = Mats + "/" + name + ".mat"; if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
        }

        static void BuildLightingProfiles()
        {
            Profile("RL_Real_Day_GoldenHour", new Color(.48f,.58f,.7f), new Color(1f,.72f,.46f), 1.25f, 1.0f, new Vector3(18f,-35f,0), false, .001f);
            Profile("RL_Real_Night", new Color(.035f,.055f,.1f), new Color(.34f,.46f,.72f), .32f, .42f, new Vector3(28f,-25f,0), true, .0015f);
            Profile("RL_SciFi_Day", new Color(.16f,.28f,.46f), new Color(.42f,.72f,1f), .95f, .8f, new Vector3(48f,-30f,0), false, .0005f);
            Profile("RL_SciFi_Night", new Color(.012f,.02f,.075f), new Color(.16f,.28f,.58f), .24f, .32f, new Vector3(35f,-20f,0), true, .001f);
        }
        static void Profile(string name, Color ambient, Color sun, float intensity, float ambientIntensity, Vector3 euler, bool fog, float fogDensity)
        {
            var p = ScriptableObject.CreateInstance<RaceLegendsLightingProfile>();
            p.profileName=name; p.ambient=ambient; p.sunColor=sun; p.sunIntensity=intensity; p.ambientIntensity=ambientIntensity; p.sunEuler=euler;
            p.ambientMode=AmbientMode.Flat; p.fog=fog; p.fogColor=ambient; p.fogDensity=fogDensity;
            var path=Lights+"/"+name+".asset"; if (AssetDatabase.LoadAssetAtPath<RaceLegendsLightingProfile>(path)!=null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(p,path);
        }

        static void BuildPrefabs()
        {
            var pineMat=AssetDatabase.LoadAssetAtPath<Material>(Mats+"/RL_Real_Grass.mat");
            var rockMat=AssetDatabase.LoadAssetAtPath<Material>(Mats+"/RL_Real_Rock.mat");
            var islandMat=AssetDatabase.LoadAssetAtPath<Material>(Mats+"/RL_SciFi_FloatingIsland.mat");
            var cyan=AssetDatabase.LoadAssetAtPath<Material>(Mats+"/RL_SciFi_CyanGlow.mat");
            var magenta=AssetDatabase.LoadAssetAtPath<Material>(Mats+"/RL_SciFi_MagentaGlow.mat");
            SavePrefab("RL_Prop_Real_Pine_01", MakePine(pineMat, rockMat));
            SavePrefab("RL_Prop_Real_RockCluster_01", MakeRockCluster(rockMat));
            SavePrefab("RL_Prop_SciFi_CyanPylon_01", MakePylon(cyan));
            SavePrefab("RL_Prop_SciFi_Crystal_01", MakeCrystal(magenta));
            SavePrefab("RL_Prop_SciFi_FloatingIsland_01", MakeIsland(islandMat, cyan));
        }
        static GameObject RootObject(string name) { var g=new GameObject(name); return g; }
        static GameObject Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        { var g=GameObject.CreatePrimitive(type); g.name=name; g.transform.SetParent(parent,false); g.transform.localPosition=pos; g.transform.localScale=scale; if(mat)g.GetComponent<Renderer>().sharedMaterial=mat; var c=g.GetComponent<Collider>(); if(c)Object.DestroyImmediate(c); return g; }
        static GameObject MakePine(Material foliage, Material trunk)
        { var r=RootObject("RL_Prop_Real_Pine_01"); Part(r.transform,PrimitiveType.Cylinder,"Trunk",new Vector3(0,.75f,0),new Vector3(.28f,1.5f,.28f),trunk); ConePart(r.transform,"Lower canopy",new Vector3(0,1.8f,0),.75f,2.0f,foliage); ConePart(r.transform,"Upper canopy",new Vector3(0,2.55f,0),.52f,1.6f,foliage); return r; }
        static GameObject ConePart(Transform parent, string name, Vector3 pos, float radius, float height, Material mat)
        {
            int sides=9; var vertices=new Vector3[sides+1]; var triangles=new int[sides*6];
            for(int i=0;i<sides;i++){float a=(Mathf.PI*2*i)/sides; vertices[i]=new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);}
            vertices[sides]=new Vector3(0,height,0);
            for(int i=0;i<sides;i++){int n=(i+1)%sides; int t=i*6; triangles[t]=i; triangles[t+1]=n; triangles[t+2]=sides; triangles[t+3]=0; triangles[t+4]=n; triangles[t+5]=i;}
            var mesh=new Mesh(); mesh.name=name+"_Mesh"; mesh.vertices=vertices; mesh.triangles=triangles; mesh.RecalculateNormals();
            var meshPath=Prefabs+"/"+name+"_Mesh.asset";
            if(AssetDatabase.LoadAssetAtPath<Mesh>(meshPath)!=null) AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh,meshPath);
            var go=new GameObject(name); go.transform.SetParent(parent,false); go.transform.localPosition=pos; go.AddComponent<MeshFilter>().sharedMesh=mesh; go.AddComponent<MeshRenderer>().sharedMaterial=mat; return go;
        }
        static GameObject MakeRockCluster(Material mat)
        { var r=RootObject("RL_Prop_Real_RockCluster_01"); Part(r.transform,PrimitiveType.Sphere,"Main rock",Vector3.zero,new Vector3(1.5f,.85f,1.15f),mat); Part(r.transform,PrimitiveType.Sphere,"Small rock L",new Vector3(-.72f,-.12f,.25f),new Vector3(.7f,.48f,.65f),mat); Part(r.transform,PrimitiveType.Sphere,"Small rock R",new Vector3(.78f,-.18f,-.2f),new Vector3(.58f,.4f,.52f),mat); return r; }
        static GameObject MakePylon(Material mat)
        { var r=RootObject("RL_Prop_SciFi_CyanPylon_01"); Part(r.transform,PrimitiveType.Cylinder,"Pylon body",new Vector3(0,1.5f,0),new Vector3(.38f,3f,.38f),mat); Part(r.transform,PrimitiveType.Cylinder,"Top ring",new Vector3(0,2.75f,0),new Vector3(.58f,.12f,.58f),mat); Part(r.transform,PrimitiveType.Cylinder,"Base ring",new Vector3(0,.22f,0),new Vector3(.65f,.16f,.65f),mat); return r; }
        static GameObject MakeCrystal(Material mat)
        { var r=RootObject("RL_Prop_SciFi_Crystal_01"); var g=Part(r.transform,PrimitiveType.Cube,"Crystal shard",Vector3.zero,new Vector3(.8f,2.5f,.8f),mat); g.transform.localRotation=Quaternion.Euler(0,0,18); return r; }
        static GameObject MakeIsland(Material rock, Material glow)
        { var r=RootObject("RL_Prop_SciFi_FloatingIsland_01"); Part(r.transform,PrimitiveType.Cylinder,"Island top",new Vector3(0,.2f,0),new Vector3(4f,.35f,3.2f),glow); Part(r.transform,PrimitiveType.Cylinder,"Tapered underside",new Vector3(0,-.75f,0),new Vector3(2.8f,1.7f,2.2f),rock); Part(r.transform,PrimitiveType.Cube,"Edge light",new Vector3(0,.05f,1.62f),new Vector3(3.4f,.08f,.08f),glow); return r; }
        static void SavePrefab(string name, GameObject go)
        { var path=Prefabs+"/"+name+".prefab"; PrefabUtility.SaveAsPrefabAsset(go,path); Object.DestroyImmediate(go); }
    }
}
#endif
