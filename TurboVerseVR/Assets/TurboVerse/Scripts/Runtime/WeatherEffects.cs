using UnityEngine;

namespace TurboVerse
{
    internal sealed class WeatherEffects
    {
        private readonly Mesh mesh=new Mesh{name="Weather particles"};
        private readonly Material material=ArcadeArt.Material(Color.white,true,true);
        private const int Capacity=192;
        private readonly Vector3[] vertices=new Vector3[Capacity*4];
        private readonly Color[] colors=new Color[Capacity*4];
        private readonly Vector3[] seeds=new Vector3[Capacity];
        private readonly Transform root;
        private string kind=string.Empty;
        public WeatherEffects(Transform parent)
        {
            material.SetFloat("_Fog",0);
            root=ArcadeMesh.Attach(parent,"Weather particles",mesh,material).transform;
            mesh.MarkDynamic();
            var triangles=new int[Capacity*6];
            var random=new System.Random(41);
            for(var i=0;i<Capacity;i++)
            {
                seeds[i]=new Vector3((float)random.NextDouble()*36-18,(float)random.NextDouble()*14,(float)random.NextDouble()*75);
                var t=i*6;var v=i*4;triangles[t]=v;triangles[t+1]=v+1;triangles[t+2]=v+2;triangles[t+3]=v;triangles[t+4]=v+2;triangles[t+5]=v+3;
            }
            mesh.vertices=vertices;mesh.colors=colors;mesh.triangles=triangles;
            mesh.bounds=new Bounds(Vector3.forward*30,new Vector3(45,25,100));
            root.gameObject.SetActive(false);
        }
        public void Hide()=>root.gameObject.SetActive(false);
        public void Render(TrackDefinition theme,WorldKind world,float distance,float time)
        {
            var weather=TrackData.WeatherAt(theme.Id,distance);
            var next=weather.Contains("rain")||weather=="storm"?"rain":weather.Contains("snow")?"snow":weather.Contains("wind")||weather.Contains("dust")||weather.Contains("sandstorm")?"wind":string.Empty;
            root.gameObject.SetActive(next.Length>0);
            if(next.Length==0)return;
            if(kind!=next||colors[0].a==0)
            {
                kind=next;
                var color=world==WorldKind.Neon?(next=="rain"?ArcadeArt.Cyan:next=="snow"?ArcadeArt.White:ArcadeArt.Magenta):
                    next=="rain"?ArcadeArt.ColorFrom("#B6E8FF"):next=="snow"?ArcadeArt.White:ArcadeArt.ColorFrom("#D9A868");
                for(var i=0;i<colors.Length;i++){colors[i]=color;colors[i].a=next=="rain"?.5f:next=="snow"?.75f:.32f;}
                mesh.colors=colors;
            }
            var intensity=next=="wind"?(theme.Wind<.4f?.35f:1):theme.Clearing?.6f:1;
            var count=RLVisuals.Ultra?Capacity:120;
            for(var i=0;i<Capacity;i++)
            {
                var seed=seeds[i];var z=Mathf.Repeat(seed.z-time*(next=="rain"?28:next=="wind"?18:8),75);
                var x=seed.x+Mathf.Sin(time*.8f+i)*.6f;var y=Mathf.Repeat(seed.y-time*(next=="rain"?14:next=="snow"?3:1),14);
                var p=new Vector3(x,y,z);
                var a=next=="rain"?new Vector3(.035f,.9f,0):next=="snow"?new Vector3(.07f,.07f,0):new Vector3(.55f,.035f,0);
                var b=next=="rain"?new Vector3(.025f,0,0):next=="snow"?new Vector3(.07f,0,0):new Vector3(0,.025f,0);
                var v=i*4;vertices[v]=p-a-b;vertices[v+1]=p+a-b;vertices[v+2]=p+a+b;vertices[v+3]=p-a+b;
                if(i>=count*intensity)for(var n=0;n<4;n++)vertices[v+n]=Vector3.zero;
            }
            mesh.vertices=vertices;
        }
    }
}
