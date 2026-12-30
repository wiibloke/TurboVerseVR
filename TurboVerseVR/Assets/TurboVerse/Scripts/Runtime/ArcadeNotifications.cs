using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TurboVerse
{
    internal sealed class ArcadeNotifications
    {
        private sealed class Notice
        {
            public string Key,Title,Detail,Icon;public float Age;public Sprite Art;
        }
        private readonly List<Notice> items=new List<Notice>();
        private readonly Row[] rows=new Row[5];
        private Notice hazard;
        private readonly Dictionary<string,Sprite> icons=new Dictionary<string,Sprite>();
        private readonly Sprite plate;
        private readonly RectTransform root;
        private struct Row{public Image Plate,Icon;public Text Title,Detail;}
        public ArcadeNotifications(RectTransform parent,Font font)
        {
            root=Rect("Road notifications",parent,0,0,1280,720);root.localScale=Vector3.one*ArcadeHud.MenuScale;root.localPosition=new Vector2(0,ArcadeHud.MenuY);
            plate=ArcadeArt.Sprite("Notification plate",64,(x,y)=>x<2||x>61||y<2||y>61?ArcadeArt.Cyan:ArcadeArt.ColorFrom("#09182C"));
            for(var i=0;i<rows.Length;i++)
            {
                // Icon-only tiles stacked down the left of the view; the words stay hidden.
                var p=Graphic("Notice "+i,root,-400,150-i*58,52,52,plate,Color.white);
                var icon=Graphic("Notice icon "+i,p.rectTransform,0,0,34,34,null,ArcadeArt.Cyan);
                var title=Text("Notice title "+i,p.rectTransform,18,9,340,22,font,17,ArcadeArt.White);
                var detail=Text("Notice detail "+i,p.rectTransform,18,-11,340,17,font,12,ArcadeArt.Cyan);
                title.gameObject.SetActive(false);detail.gameObject.SetActive(false);
                rows[i]=new Row{Plate=p,Icon=icon,Title=title,Detail=detail};p.gameObject.SetActive(false);
            }
            foreach(var kind in new[]{"warning","pickup","mini","world","bonus","snow","cyclone"})
            {
                var key=kind;
                icons.Add(key,ArcadeArt.Sprite("Notice "+key,32,(x,y)=>{
                    var dx=Mathf.Abs(x-15.5f);var dy=Mathf.Abs(y-15.5f);
                    if(key=="warning")return y<5||y>27?Color.clear:dx<(y-4)*.65f?Color.white:Color.clear;
                    if(key=="snow")return dx<2||dy<2||Mathf.Abs(dx-dy)<2?Color.white:Color.clear;
                    if(key=="cyclone")return Mathf.Abs(Mathf.Sqrt(dx*dx+dy*dy)-10)<2?Color.white:Color.clear;
                    if(key=="world")return dx<3&&dy<12||dy<3&&dx<12?Color.white:Color.clear;
                    if(key=="mini")return dx<8&&dy<10||dy<3&&dx<14?Color.white:Color.clear;
                    if(key=="bonus")return dx<4&&dy<11||dy<4&&dx<11?Color.white:Color.clear;
                    return dx<8&&dy<8?Color.white:Color.clear;
                }));
            }
        }
        public void Push(string key,string title,string detail,string icon="pickup",Sprite art=null)
        {
            var found=items.Find(n=>n.Key==key);
            if(found!=null){found.Title=title;found.Detail=detail;found.Art=art;found.Age=.15f;return;}
            if(items.Count>=5)items.RemoveAt(0);
            items.Add(new Notice{Key=key,Title=title,Detail=detail,Icon=icon,Art=art,Age=.15f});
        }
        public void Hazard(string key,string title,string detail,string icon)
        {
            if(key==null){hazard=null;return;}
            if(hazard==null||hazard.Key!=key)hazard=new Notice{Key=key,Title=title,Detail=detail,Icon=icon};
            else {hazard.Title=title;hazard.Detail=detail;hazard.Icon=icon;}
        }
        public void Show(bool active)=>root.gameObject.SetActive(active);
        public void Tick(float dt)
        {
            for(var i=items.Count-1;i>=0;i--){items[i].Age+=dt;if(items[i].Age>=5)items.RemoveAt(i);}
            var index=0;
            if(hazard!=null)Draw(index++,hazard,1);
            for(var i=items.Count-1;i>=0&&index<rows.Length;i--)Draw(index++,items[i],Mathf.Min(1,Mathf.Min(items[i].Age/.15f,(5-items[i].Age)/.28f)));
            for(;index<rows.Length;index++)rows[index].Plate.gameObject.SetActive(false);
        }
        private void Draw(int index,Notice notice,float alpha)
        {
            var row=rows[index];row.Plate.gameObject.SetActive(true);row.Plate.color=new Color(1,1,1,alpha);
            row.Title.text=notice.Title;row.Detail.text=notice.Detail;
            row.Title.color=new Color(1,1,1,alpha);row.Detail.color=new Color(.3f,.85f,1,alpha);
            row.Icon.sprite=notice.Art!=null?notice.Art:icons.TryGetValue(notice.Icon,out var sprite)?sprite:icons["warning"];row.Icon.color=new Color(1,1,1,alpha);
        }
        private static RectTransform Rect(string name,RectTransform parent,float x,float y,float w,float h)
        {
            var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var rect=go.GetComponent<RectTransform>();
            rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(x,y);rect.sizeDelta=new Vector2(w,h);return rect;
        }
        private static Image Graphic(string name,RectTransform parent,float x,float y,float w,float h,Sprite sprite,Color color)
        {var rect=Rect(name,parent,x,y,w,h);var image=rect.gameObject.AddComponent<Image>();image.sprite=sprite;image.color=color;image.raycastTarget=false;return image;}
        private static Text Text(string name,RectTransform parent,float x,float y,float w,float h,Font font,int size,Color color)
        {var rect=Rect(name,parent,x,y,w,h);var text=rect.gameObject.AddComponent<Text>();text.font=font;text.fontSize=size;text.fontStyle=FontStyle.Bold;text.color=color;text.alignment=TextAnchor.MiddleLeft;text.raycastTarget=false;return text;}
    }
}
