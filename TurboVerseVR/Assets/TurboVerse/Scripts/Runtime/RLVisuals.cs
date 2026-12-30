using UnityEngine;

namespace TurboVerse
{
    internal static class RLVisuals
    {
        private static RLAssetLibrary library;
        public static RLAssetLibrary Library => library!=null?library:library=Resources.Load<RLAssetLibrary>("RL_AssetLibrary");
        public static bool Night(TrackDefinition theme) => theme.Lighting=="night"||theme.Lighting=="dusk";
        public static void Detail(Material material,Texture2D detail,float amount=1)
        {
            if(material==null||detail==null)return;
            material.SetTexture("_DetailMap",detail);
            material.SetFloat("_DetailBlend",amount);
        }
        public static void Ground(Material material,TrackDefinition theme)
        {
            var data=Library;
            if(data==null)return;
            Detail(material,theme.Terrain=="gravel"||theme.Terrain=="sand"?data.Gravel:theme.Terrain=="snow"?data.Rock:data.Grass,.85f);
            material.SetFloat("_DetailGray",1);
            material.SetFloat("_DetailGain",3.2f);
            material.color=Color.Lerp(theme.Ground,Color.white,.22f);
            material.SetFloat("_Lit",0);
            material.SetFloat("_Gloss",.04f);
        }
        public static void Road(Material material,WorldKind world)
        {
            var data=Library;
            if(data==null)return;
            Detail(material,world==WorldKind.Real?data.Asphalt:data.Deck,world==WorldKind.Real?.75f:.62f);
            material.SetFloat("_DetailGray",0);
            material.SetFloat("_Lit",0);
            material.SetFloat("_Gloss",.14f);
            material.SetFloat("_DetailGain",1.45f);
            material.SetTexture("_EmissionMap",world==WorldKind.SciFi?data.DeckEmission:null);
            material.SetColor("_EmissionColor",world==WorldKind.SciFi?new Color(.18f,.82f,1):Color.black);
        }
        public static void Lighting(TrackDefinition theme,WorldKind world)
        {
            var night=Night(theme);
            var sci=world==WorldKind.SciFi;
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.Linear;
            RenderSettings.fogStartDistance=sci?95:75;
            RenderSettings.fogEndDistance=sci?340:300;
            RenderSettings.fogColor=sci?(night?ArcadeArt.ColorFrom("#07122D"):ArcadeArt.ColorFrom("#10234A")):theme.Fog;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=sci?(night?ArcadeArt.ColorFrom("#697BB4"):ArcadeArt.ColorFrom("#89A3E6")):
                night?Color.Lerp(theme.Light,ArcadeArt.ColorFrom("#334A79"),.72f):Color.Lerp(theme.Light,Color.white,.18f);
            RenderSettings.ambientIntensity=night?.65f:1.1f;
            Shader.SetGlobalColor("_RLKeyColor",sci?(night?new Color(.55f,.7f,1):new Color(.72f,.88f,1)):
                night?new Color(.58f,.72f,1):new Color(1,.91f,.77f));
        }
    }
}
