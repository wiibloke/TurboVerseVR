using UnityEngine;
using UnityEngine.UI;

namespace TurboVerse
{
    internal sealed class ArcadeCelebration
    {
        private readonly RectTransform root;
        private readonly Sprite square;
        private readonly Particle[] particles=new Particle[95];
        private readonly System.Random random=new System.Random(19);
        private float age=-1,duration;
        private int kind,burst;
        private struct Particle
        {
            public Image Image;public Vector2 Position,Velocity;public float Age,Life,Spin;
        }
        public ArcadeCelebration(RectTransform parent)
        {
            root=Rect("Result celebration",parent);
            root.localScale=Vector3.one*ArcadeHud.MenuScale;root.localPosition=new Vector2(0,ArcadeHud.MenuY);
            square=ArcadeArt.Sprite("Celebration particle",8,(x,y)=>Color.white);
            for(var i=0;i<particles.Length;i++)
            {
                var image=Rect("Celebration particle "+i,root).gameObject.AddComponent<Image>();
                image.sprite=square;image.raycastTarget=false;image.gameObject.SetActive(false);
                particles[i].Image=image;
            }
        }
        public void Start(int value,QualityPreset quality)
        {
            if(value!=2&&quality==QualityPreset.Medium)return;
            age=0;kind=value;burst=0;duration=value==1?5:value==2?1.2f:2;
            root.gameObject.SetActive(true);
            for(var i=0;i<particles.Length;i++)particles[i].Image.gameObject.SetActive(false);
            if(value==2)Explosion();else Confetti();
        }
        public void Tick(float dt)
        {
            if(age<0)return;
            age+=Mathf.Max(0,dt);
            while(kind==1&&age>burst*.72f&&burst<5){Firework(burst);burst++;}
            for(var i=0;i<particles.Length;i++)
            {
                var p=particles[i];if(!p.Image.gameObject.activeSelf)continue;
                p.Age+=dt;
                if(p.Age>=p.Life){p.Image.gameObject.SetActive(false);particles[i]=p;continue;}
                p.Position+=p.Velocity*dt;
                if(kind!=2)p.Velocity.y-=dt*42;
                var rect=p.Image.rectTransform;rect.anchoredPosition=p.Position;rect.localRotation=Quaternion.Euler(0,0,p.Age*p.Spin);
                var c=p.Image.color;c.a=Mathf.Clamp01((p.Life-p.Age)*2);p.Image.color=c;particles[i]=p;
            }
            if(age>=duration){age=-1;root.gameObject.SetActive(false);}
        }
        private float Random(float min,float max)=>(float)random.NextDouble()*(max-min)+min;
        private void Spawn(int i,Vector2 position,Vector2 velocity,float life,Color color,float size)
        {
            var p=particles[i];p.Position=position;p.Velocity=velocity;p.Age=0;p.Life=life;p.Spin=Random(-160,160);
            p.Image.color=color;p.Image.rectTransform.sizeDelta=new Vector2(size,kind==0?size*.55f:size);
            p.Image.gameObject.SetActive(true);particles[i]=p;
        }
        private void Confetti()
        {
            var colors=new[]{ArcadeArt.Gold,ArcadeArt.Cyan,ArcadeArt.Magenta,ArcadeArt.White};
            for(var i=0;i<50;i++)Spawn(i,new Vector2(Random(-530,530),Random(240,420)),new Vector2(Random(-45,45),Random(-100,-35)),Random(1.5f,duration),colors[i%colors.Length],Random(5,11));
        }
        private void Firework(int index)
        {
            var centres=new[]{new Vector2(-285,160),new Vector2(270,200),new Vector2(0,230),new Vector2(-180,260),new Vector2(210,110)};
            var colors=new[]{ArcadeArt.Gold,ArcadeArt.Cyan,ArcadeArt.Magenta,ArcadeArt.White,ArcadeArt.Gold};
            var centre=centres[index];
            for(var i=0;i<9;i++)
            {
                var angle=i*Mathf.PI*2/9;
                Spawn(50+index*9+i,centre,new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*Random(110,160),1.25f,colors[index],8);
            }
        }
        private void Explosion()
        {
            for(var i=0;i<particles.Length;i++)
            {
                var angle=Random(0,Mathf.PI*2);
                var speed=Random(65,230);
                Spawn(i,new Vector2(0,-75),new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*speed,Random(.6f,1.15f),i%2==0?ArcadeArt.Gold:ColorFrom("#FF653E"),Random(7,15));
            }
        }
        private static Color ColorFrom(string value)=>ArcadeArt.ColorFrom(value);
        private static RectTransform Rect(string name,RectTransform parent)
        {
            var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);
            var rect=go.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.sizeDelta=new Vector2(10,10);return rect;
        }
    }
}
