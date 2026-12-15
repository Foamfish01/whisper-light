using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    public sealed partial class LastLightInterface
    {
        private Material passageInk;
        private void BuildPassage(Display d)
        {
            if (!passageInk)
            {
                var shader=Resources.Load<Shader>("LastLightPassage");
                if(shader && shader.isSupported) passageInk=new Material(shader);
            }
            var panel=Rect(d.Layout,"Light passage",Center,0,0,0,0);
            Stretch(panel,Vector2.zero,Vector2.one);
            d.Veil=panel.gameObject.AddComponent<RawImage>();
            if (passageInk) d.Veil.material=passageInk;
            d.Veil.raycastTarget=false;
            d.Verse=Label(panel,"",Center,0,-55,650,62,31,Gold);
            Typeset(d.Verse);
            d.Verse.fontSize=31;
            d.Verse.resizeTextForBestFit=false;
            panel.gameObject.SetActive(false);
        }

        private void DrawPassage()
        {
            bool active=player.InPassage;
            if (!active && !left.Veil.gameObject.activeSelf && !right.Veil.gameObject.activeSelf) return;
            float t=player.PassageAge;
            bool fallen=player.Returning;
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float cover=fallen ? Ease(0,1.13f)*(1-Ease(2.22f,3.75f)) : 1-Ease(.58f,2.15f);
            float letters=fallen ? Ease(.69f,1.23f)*(1-Ease(2.14f,2.77f)) : Ease(0,.36f)*(1-Ease(.81f,1.49f));
            if (passageInk && active)
            {
                Rect area=left.Layout.rect;
                passageInk.SetVector("_Passage",new Vector4(t,cover,area.width/Mathf.Max(1,area.height),fallen ? 1:0));
            }
            void Paint(Display d)
            {
                d.Veil.gameObject.SetActive(active);
                d.HudOpacity.alpha=!active ? 1 : 1-Mathf.Max(player.FallFade,Mathf.SmoothStep(0,1,Mathf.Clamp01(cover*4)));
                if(!active)return;
                d.Veil.color=passageInk ? Color.white : new Color(.025f,.052f,.082f,cover);
                d.Verse.text=fallen ? "风吹灭了灯，山谷还记得你。" : "掬一捧月色，归还人间。";
                d.Verse.color=new Color(1,.90f,.69f,letters);
                d.Verse.rectTransform.anchoredPosition=Vector2.down*(60-8*Ease(0,player.PassageDuration));
            }
            Paint(left);
            Paint(right);
        }
    }
}
