using UnityEngine;
using UnityEngine.UI;
using InkForm = LastLight.LastLightEngraving.Form;

namespace LastLight
{
    public sealed partial class LastLightInterface
    {
        private Material evening;
        private Texture2D woodGlyph, stoneGlyph;

        // One silhouette works on dark slots and on the inverted paper background.
        private Sprite ResourceGlyph(Supply item)
        {
            const int size=96;
            bool timber=item==Supply.Wood;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
            {
                name=timber?"Cut log":"Split rock",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp
            };
            if(timber)woodGlyph=tex;else stoneGlyph=tex;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float a=x-47.5f,b=y-47.5f;
                bool on=timber?LogInk(a,b):RockInk(a,b);
                pixels[y*size+x]=new Color32(255,255,255,on?(byte)255:(byte)0);
            }
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return Sprite.Create(tex,new UnityEngine.Rect(0,0,size,size),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
        }

        private static bool LogInk(float x,float y)
        {
            float u=.8f*x+.6f*y+23,v=-.6f*x+.8f*y;
            float cut=u*u*1.63f+v*v;
            if(cut<19*19)return cut>13*13 || cut<6*6;
            if(u<0 || Mathf.Abs(v)>23 || cut<24*24)return false;
            float end=Mathf.Max(0,u-46);
            if(end*end*1.63f+v*v>23*23)return false;
            return !(v>7 && v<12 && u<43 || v< -6 && v> -11 && u>32);
        }

        private static bool RockInk(float x,float y)
        {
            // Three facets with broad cuts that survive downsampling to 17 px.
            if(y< -31 || y>32 || x< -42 || x>42 || x+.53f*y< -50 || x-.90f*y>56 ||
               x+.54f*y>40 || x-.73f*y< -40 || y-.15f*x>31) return false;
            float dx=x-6,dy=y-7;
            if(dy>0 && Mathf.Abs(dx-.48f*dy)<3.1f)return false;
            if(dx<0 && Mathf.Abs(dy-.24f*dx)<3f)return false;
            if(dy<0 && Mathf.Abs(dx+.43f*dy)<3.2f)return false;
            return true;
        }
        private Font book;
        private static readonly Color Brass = new Color32(207,175,118,255);
        private static readonly Color Turquoise = new Color32(128,218,195,255);
        private static readonly Color Edge = new Color32(141,125,92,219);
        private static readonly Color Warning = new Color32(255,145,110,255);

        private static LastLightEngraving Etch(Transform parent,InkForm shape,AtlasKind kind,Vector2 anchor,
            float x,float y,float width,float height,Color tint)
        {
            var art=Rect(parent,shape.ToString(),anchor,x,y,width,height).gameObject.AddComponent<LastLightEngraving>();
            art.Style(shape,kind,tint);
            art.raycastTarget=false;
            return art;
        }

        private static void FineRule(Transform panel,float x,float y,float width,Color tint)
        {
            Plate(panel,"Inlay",Center,x,y,width,.84f,tint);
            Etch(panel,InkForm.Gem,AtlasKind.Star,Center,x-width*.5f,y,5,5,tint);
            Etch(panel,InkForm.Gem,AtlasKind.Star,Center,x+width*.5f,y,5,5,tint);
        }
        private void Typeset(Text label)
        {
            if(book)label.font=book;
            label.fontStyle=FontStyle.Normal;
            label.color=Gold;
            label.resizeTextForBestFit=true;
            label.resizeTextMinSize=14;
            label.resizeTextMaxSize=label.fontSize;
        }

        private void Emboss(Transform panel,string name,Text heading,float width)
        {
            Typeset(heading);
            if(name=="山谷舆图" || name=="光  栖")return;
            if(name=="已暂停"){heading.rectTransform.anchoredPosition=new Vector2(135,-38);return;}
            heading.rectTransform.anchoredPosition=Vector2.down*33;
            float span=Mathf.Min(width*.39f,name=="归火"?172:135f);
            float gap=Mathf.Min(span-15,name=="归火"?136:18+name.Length*14);
            for(int j=-1;j<=1;j+=2)
            {
                Plate(panel,"Chapter rule",Top,j*(span+gap)*.5f,-34,span-gap,1,Edge);
                Etch(panel,InkForm.Gem,AtlasKind.Star,Top,j*gap,-34,6,6,Brass);
            }
        }

        private void BuildEvening(Display d)
        {
            var title=Window(d,Page.Title,"光  栖",798,430);
            var heading=title.GetComponentInChildren<Text>();
            if(!evening)
            {
                var shader=Resources.Load<Shader>("LastLightEvening");
                if(shader && shader.isSupported)evening=new Material(shader);
            }
            if(evening)
            {
                var sky=Rect(title,"Tower at blue hour",Center,0,0,775,410).gameObject.AddComponent<RawImage>();
                sky.material=evening;sky.raycastTarget=false;
                sky.transform.SetSiblingIndex(2);
            }
            if(evening)
            {
                var pause=d.Menus[(int)Page.Pause-1];
                var inset=Rect(pause,"The watch",Center,-173,0,248,410).gameObject.AddComponent<RawImage>();
                inset.material=evening;inset.raycastTarget=false;
                inset.transform.SetSiblingIndex(2);
                inset.uvRect=new UnityEngine.Rect(.565f,0,248f/775,1);
                Frame(inset.transform,menuFrame,Edge,1.27f);
                Etch(pause,InkForm.Filigree,AtlasKind.Star,Center,-173,-140,138,12,Brass);
                Label(pause,"W H I S P E R    L I G H T",Center,-173,-167,213,22,12,Gold);
            }
            const float x=-211;
            heading.fontSize=63;
            heading.resizeTextMaxSize=63;
            heading.rectTransform.sizeDelta=new Vector2(290,87);
            heading.rectTransform.anchoredPosition=new Vector2(x,-83);
            heading.color=new Color32(255,230,174,255);
            Etch(title,InkForm.Filigree,AtlasKind.Star,Center,x,178,218,13,Brass);
            Label(title,"W H I S P E R    L I G H T",Center,x,73,280,22,12,Brass);
            var mark=Plate(title,"Guiding light",Center,x,41,15,18,Gold);
            mark.sprite=icons[(int)Supply.Lantern];mark.preserveAspect=true;
            for(int j=-1;j<=1;j+=2)
            {
                var half=Plate(title,"Light rays",Center,x+j*56,41,77,14,Edge);
                half.sprite=divider;half.rectTransform.localScale=new Vector3(-j,1,1);
            }
            string[] entries={"新存档","读取存档","设置","退出游戏"};
            for(int j=0;j<entries.Length;j++)
            {
                int row=j;
                d.TitleButtons[j]=Action(title,entries[j],Center,x,3-j*48,252,38,()=>Activate(row));
            }
            Etch(title,InkForm.Filigree,AtlasKind.Star,Center,x,-184,148,11,Edge);
        }
        private void TickArt()
        {
            if((page==Page.Title || page==Page.Pause) && evening)evening.SetFloat("_Clock",Time.unscaledTime);
            if(page==Page.Atlas)DrawAtlas();
        }
        private void ReleaseArt()
        {
            if(evening)Destroy(evening);
            if(runtimeBook && book && book!=font)Destroy(book);
            if(inkChart)Destroy(inkChart);
            if(pineMap)Destroy(pineMap);
        }
    }
}
