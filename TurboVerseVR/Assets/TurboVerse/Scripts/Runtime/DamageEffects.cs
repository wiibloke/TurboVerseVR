using UnityEngine;

namespace TurboVerse
{
    // Bonnet smoke and flames: soft camera-facing discs in one mesh, so they cost one draw call.
    // They stay low and out to the sides so the road ahead stays clear from the driver's seat.
    internal sealed class DamageEffects
    {
        private const int SmokePuffs=16,FlamePuffs=10,Sides=8,Count=SmokePuffs+FlamePuffs;
        private const int Points=1+Sides*2,Indices=Sides*9;
        private const float Core=.55f;
        private readonly Mesh mesh=new Mesh{name="Damage smoke"};
        private readonly Vector3[] vertices=new Vector3[Count*Points];
        private readonly Color[] colors=new Color[Count*Points];
        private readonly Transform root;

        public DamageEffects(Transform car)
        {
            var material=ArcadeArt.Material(Color.white,true,true);
            material.SetFloat("_Fog",0);
            root=ArcadeMesh.Attach(car,"Damage smoke",mesh,material).transform;
            mesh.MarkDynamic();
            // A solid core inside a fading rim reads clearly against the sky and road.
            var triangles=new int[Count*Indices];
            var t=0;
            for(var i=0;i<Count;i++)
                for(var s=0;s<Sides;s++)
                {
                    var centre=i*Points;
                    var a=centre+1+s;var b=centre+1+(s+1)%Sides;var c=a+Sides;var d=b+Sides;
                    foreach(var index in new[]{centre,b,a,a,b,d,a,d,c})triangles[t++]=index;
                }
            mesh.vertices=vertices;mesh.colors=colors;mesh.triangles=triangles;
            mesh.bounds=new Bounds(new Vector3(0,1.4f,1.4f),new Vector3(5,3,3));
            root.gameObject.SetActive(false);
        }

        public void Hide()=>root.gameObject.SetActive(false);

        public void Render(int tier,float time,Transform view)
        {
            root.gameObject.SetActive(tier>0);
            if(tier<=0)return;
            var right=root.InverseTransformDirection(view.right);
            var up=root.InverseTransformDirection(view.up);
            var smoke=tier==1?8:tier==2?13:SmokePuffs;
            var shade=tier==1?.8f:tier==2?.42f:.13f;
            for(var i=0;i<Count;i++)
            {
                var side=i%2==0?-1:1;
                Vector3 position;float radius;Color color;
                if(i<SmokePuffs)
                {
                    var life=Mathf.Repeat(time*.9f+i*.618f,1);
                    position=new Vector3(side*(.62f+life*.6f),1+life*.75f,1.6f-life*.5f);
                    radius=i<smoke?(.12f+life*.25f)*(1+(tier-1)*.22f):0;
                    color=new Color(shade,shade,shade*1.08f,(1-life)*(.55f+tier*.15f));
                }
                else
                {
                    var life=Mathf.Repeat(time*2.4f+i*.618f,1);
                    position=new Vector3(side*(.58f+.1f*Mathf.Sin(i*2.1f+time*11)),1+life*.35f,1.55f-life*.12f);
                    radius=tier>=3?.18f*(1-life*.65f):0;
                    color=Color.Lerp(new Color(1,.86f,.22f,1),new Color(1,.18f,.02f,0),life);
                }
                var centre=i*Points;
                vertices[centre]=position;colors[centre]=color;
                var rim=color;rim.a=0;
                for(var s=0;s<Sides;s++)
                {
                    var angle=s*Mathf.PI*2/Sides;
                    var spoke=(right*Mathf.Cos(angle)+up*Mathf.Sin(angle))*radius;
                    vertices[centre+1+s]=position+spoke*Core;colors[centre+1+s]=color;
                    vertices[centre+1+Sides+s]=position+spoke;colors[centre+1+Sides+s]=rim;
                }
            }
            mesh.vertices=vertices;mesh.colors=colors;
        }
    }
}
