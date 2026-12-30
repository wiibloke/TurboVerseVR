using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using TurboVerse;

namespace RaceLegends.URP
{
    public static class RLIntegration
    {
        private const string Root="Assets/RaceLegends";
        public static void Build()
        {
            RaceLegendsURPBuilder.BuildHeadless();
            foreach(var folder in new[]{"Materials/Real","Materials/SciFi","Lighting/Real","Lighting/SciFi","Prefabs/Real","Prefabs/SciFi","Resources","Scenes/Upgraded","Documentation"})
                Folder(folder);
            foreach(var name in new[]{"RL_Asphalt","RL_Grass","RL_Gravel","RL_Rock","RL_SciFiDeck","RL_SciFiIsland"})
            {
                var folder=name.StartsWith("RL_SciFi")?"SciFi":"Real";
                var path=Root+"/Textures/"+folder+"/"+name+"_Mask.png";
                var importer=AssetImporter.GetAtPath(path) as TextureImporter;
                if(importer!=null){importer.sRGBTexture=false;importer.SaveAndReimport();}
            }
            CopyMaterial("RL_Real_Asphalt","Real");CopyMaterial("RL_Real_Grass","Real");CopyMaterial("RL_Real_Gravel","Real");CopyMaterial("RL_Real_Rock","Real");
            CopyMaterial("RL_SciFi_TrackDeck","SciFi");CopyMaterial("RL_SciFi_FloatingIsland","SciFi");
            CopyLighting("RL_Real_Day_GoldenHour","Real");CopyLighting("RL_Real_Night","Real");CopyLighting("RL_SciFi_Day","SciFi");CopyLighting("RL_SciFi_Night","SciFi");
            var data=AssetDatabase.LoadAssetAtPath<RLAssetLibrary>(Root+"/Resources/RL_AssetLibrary.asset");
            if(data==null)
            {
                var path=Root+"/Resources/RL_AssetLibrary.asset";
                if(AssetDatabase.LoadAssetAtPath<Object>(path)!=null)AssetDatabase.DeleteAsset(path);
                data=ScriptableObject.CreateInstance<RLAssetLibrary>();AssetDatabase.CreateAsset(data,path);
            }
            data.Asphalt=Tex("Real/RL_Asphalt_Albedo");data.Grass=Tex("Real/RL_Grass_Albedo");data.Gravel=Tex("Real/RL_Gravel_Albedo");data.Rock=Tex("Real/RL_Rock_Albedo");
            data.Deck=Tex("SciFi/RL_SciFiDeck_Albedo");data.DeckEmission=Tex("SciFi/RL_SciFiDeck_Emission");data.Island=Tex("SciFi/RL_SciFiIsland_Albedo");
            data.AsphaltNormal=Tex("Real/RL_Asphalt_Normal");data.GrassNormal=Tex("Real/RL_Grass_Normal");data.DeckNormal=Tex("SciFi/RL_SciFiDeck_Normal");
            data.RealAsphalt=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Real/RL_Real_Asphalt.mat");
            data.RealGrass=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Real/RL_Real_Grass.mat");
            data.RealGravel=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Real/RL_Real_Gravel.mat");
            data.RealRock=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Real/RL_Real_Rock.mat");
            data.SciFiDeck=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/SciFi/RL_SciFi_TrackDeck.mat");
            data.SciFiIsland=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/SciFi/RL_SciFi_FloatingIsland.mat");
            data.Pine=Prefab("Real","RL_Real_Pine_Premium",Pine);
            data.RockCluster=Prefab("Real","RL_Real_RockCluster_Premium",Rock);
            data.Pylon=Prefab("SciFi","RL_SciFi_Pylon_Premium",Pylon);
            data.Crystal=Prefab("SciFi","RL_SciFi_Crystal_Premium",Crystal);
            data.Tower=Prefab("SciFi","RL_SciFi_Tower_Premium",Tower);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log("Race Legends: imported textures, URP materials, lighting profiles and runtime prefabs.");
        }

        private static void Folder(string path)
        {
            var parts=path.Split('/');var current=Root;
            foreach(var part in parts){var next=current+"/"+part;if(!AssetDatabase.IsValidFolder(next))AssetDatabase.CreateFolder(current,part);current=next;}
        }
        private static Texture2D Tex(string name)=>AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Textures/"+name+".png");
        private static void CopyMaterial(string name,string world)
        {
            var source=Root+"/Materials/"+name+".mat";var target=Root+"/Materials/"+world+"/"+name+".mat";
            if(AssetDatabase.LoadAssetAtPath<Material>(target)==null)AssetDatabase.CopyAsset(source,target);
        }
        private static void CopyLighting(string name,string world)
        {
            var source=Root+"/Lighting/"+name+".asset";var target=Root+"/Lighting/"+world+"/"+name+".asset";
            if(AssetDatabase.LoadAssetAtPath<ScriptableObject>(target)==null)AssetDatabase.CopyAsset(source,target);
        }
        private sealed class Parts
        {
            public readonly List<CombineInstance> Meshes=new List<CombineInstance>();
            public readonly List<Color> Colors=new List<Color>();
            public void Add(PrimitiveType type,Vector3 at,Vector3 scale,Color color,Quaternion rotation=default)
            {
                var go=GameObject.CreatePrimitive(type);
                var mesh=Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
                var matrix=Matrix4x4.TRS(at,rotation==default?Quaternion.identity:rotation,scale);
                Meshes.Add(new CombineInstance{mesh=mesh,transform=matrix});Colors.Add(color);
                Object.DestroyImmediate(go);
            }
        }
        private static GameObject Prefab(string world,string name,System.Action<Parts> build)
        {
            var parts=new Parts();build(parts);
            var mesh=new Mesh{name=name};
            mesh.CombineMeshes(parts.Meshes.ToArray(),true,true);
            var colors=new Color[mesh.vertexCount];var index=0;
            for(var i=0;i<parts.Meshes.Count;i++)
            {
                var source=parts.Meshes[i].mesh;
                for(var v=0;v<source.vertexCount;v++)colors[index++]=parts.Colors[i];
                Object.DestroyImmediate(source);
            }
            mesh.colors=colors;mesh.RecalculateNormals();mesh.RecalculateBounds();
            var path=Root+"/Prefabs/"+world+"/"+name+"_Mesh.asset";
            var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(old!=null)AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh,path);
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var material=ArcadeArt.Material(Color.white,world=="SciFi");material.SetFloat("_Rim",world=="SciFi"?.3f:.12f);
            if(world=="SciFi")material.SetFloat("_Gloss",.35f);
            var materialPath=Root+"/Materials/"+world+"/"+name+".mat";
            var existing=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(existing!=null)AssetDatabase.DeleteAsset(materialPath);
            AssetDatabase.CreateAsset(material,materialPath);
            go.GetComponent<MeshRenderer>().sharedMaterial=material;go.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var prefabPath=Root+"/Prefabs/"+world+"/"+name+".prefab";
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,prefabPath);Object.DestroyImmediate(go);
            return prefab;
        }
        private static void Pine(Parts p)
        {
            var leaves=ArcadeArt.ColorFrom("#355C4A");var dark=ArcadeArt.ColorFrom("#183F34");var bark=ArcadeArt.ColorFrom("#664D3C");
            p.Add(PrimitiveType.Cylinder,new Vector3(0,1.3f,0),new Vector3(.32f,2.6f,.32f),bark);
            for(var i=0;i<5;i++)
            {
                var y=1.5f+i*.62f;var size=2.1f-i*.32f;
                p.Add(PrimitiveType.Sphere,new Vector3(0,y,0),new Vector3(size,.42f+i*.06f,size),i%2==0?leaves:dark);
                for(var j=0;j<4;j++)
                {
                    var angle=j*Mathf.PI*.5f+i*.4f;
                    p.Add(PrimitiveType.Sphere,new Vector3(Mathf.Cos(angle)*size*.45f,y-.08f,Mathf.Sin(angle)*size*.45f),new Vector3(size*.55f,.3f,size*.55f),j%2==0?leaves:dark);
                }
            }
        }
        private static void Rock(Parts p)
        {
            var stone=ArcadeArt.ColorFrom("#77888A");var shade=ArcadeArt.ColorFrom("#4D646E");
            p.Add(PrimitiveType.Sphere,new Vector3(0,.6f,0),new Vector3(3,1.4f,2.4f),stone);
            p.Add(PrimitiveType.Sphere,new Vector3(-1.2f,.3f,.8f),new Vector3(1.6f,.85f,1.3f),shade);
            p.Add(PrimitiveType.Sphere,new Vector3(1.2f,.23f,-.4f),new Vector3(1.4f,.7f,1.1f),shade);
        }
        private static void Pylon(Parts p)
        {
            var dark=ArcadeArt.ColorFrom("#203F60");var cyan=ArcadeArt.ColorFrom("#6CF2FF");
            p.Add(PrimitiveType.Cylinder,new Vector3(0,2.8f,0),new Vector3(.7f,5.6f,.7f),dark);
            p.Add(PrimitiveType.Cylinder,new Vector3(0,5.6f,0),new Vector3(1.2f,.18f,1.2f),cyan);
            p.Add(PrimitiveType.Cylinder,new Vector3(0,.3f,0),new Vector3(1.4f,.3f,1.4f),cyan);
            for(var i=0;i<4;i++)p.Add(PrimitiveType.Cube,new Vector3(0,1+i, .36f),new Vector3(.18f,.35f,.08f),cyan);
        }
        private static void Crystal(Parts p)
        {
            var purple=ArcadeArt.ColorFrom("#B96CFF");var pink=ArcadeArt.ColorFrom("#FF51C7");
            for(var i=-1;i<=1;i++)p.Add(PrimitiveType.Cube,new Vector3(i*.7f,1.7f+Mathf.Abs(i)*-.35f,0),new Vector3(.6f,3.4f-Mathf.Abs(i)*.7f,.6f),i==0?purple:pink,Quaternion.Euler(0,45,i*14));
        }
        private static void Tower(Parts p)
        {
            var dark=ArcadeArt.ColorFrom("#27446B");var cyan=ArcadeArt.ColorFrom("#6CF2FF");var purple=ArcadeArt.ColorFrom("#8A65DD");
            p.Add(PrimitiveType.Cube,new Vector3(0,6,0),new Vector3(4,12,3),dark);
            p.Add(PrimitiveType.Cube,new Vector3(0,12.2f,0),new Vector3(5,.35f,4),cyan);
            for(var i=0;i<8;i++)
            {
                p.Add(PrimitiveType.Cube,new Vector3(0,1.4f+i*1.3f,1.54f),new Vector3(3.4f,.13f,.08f),i%3==0?purple:cyan);
                p.Add(PrimitiveType.Cube,new Vector3(-2.03f,1.4f+i*1.3f,0),new Vector3(.08f,.13f,2.6f),cyan);
            }
            p.Add(PrimitiveType.Cylinder,new Vector3(1.4f,13.8f,0),new Vector3(.18f,3,.18f),cyan);
        }
    }
}
