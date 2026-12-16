using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    public sealed partial class LastLightInterface
    {
        private float chartHold=-1;
        private string growthMessage="";
        private sealed class GrowthPanel
        {
            internal readonly Image[] buttons=new Image[4];
            internal readonly Image[,] beads=new Image[3,5];
            internal readonly Text[] amounts=new Text[3], prices=new Text[3];
            internal Text balance, message;
        }
        private bool GrowthInput(bool down,bool tap,bool keyboard,float now)
        {
            if(page==Page.Growth && keyboard){GoBack();return true;}
            if(page!=Page.Play){chartHold=-1;return false;}
            if(tap)chartHold=now;
            bool held=chartHold>=0 && now-chartHold>=.36f;
            if(!keyboard && !held && (down||chartHold<0))return false;
            chartHold=-1;
            gamepad=!keyboard;
            if(held&&!keyboard)OpenChart(true);
            else
            {
                LastLightMenuButton.Sound();
                growthMessage="";
                Show(Page.Growth);
            }
            return true;
        }

        private void BuildSunHUD(Display d)
        {
            d.sunTrack=Rect(d.Hud,"Sunbird",Top,0,-47,390,55);
            WindowSurface(d.sunTrack,.72f);
            d.sunName=Label(d.sunTrack,"",Center,0,8,330,28,18,Gold);
            var rail=Plate(d.sunTrack,"Life",Center,0,-13,348,6,new Color(.16f,.05f,.03f,.86f));
            d.sunFill=Plate(rail.transform,"Ember",Center,0,0,0,0,new Color(1,.37f,.14f)).rectTransform;
            Stretch(d.sunFill,Vector2.zero,Vector2.one);
            for(int i=1;i<=2;i++)Plate(rail.transform,"Phase",new Vector2(i*.33f,.5f),0,0,2,10,Paper);
            d.sunTrack.gameObject.SetActive(false);
            d.dawnVerse=Label(d.Layout,"长夜尽，万山明",Top,0,-100,510,51,29,Gold);
            Typeset(d.dawnVerse);
            var shade=d.dawnVerse.gameObject.AddComponent<Outline>();
            shade.effectColor=new Color(.08f,.035f,.01f,.85f);
            d.dawnVerse.gameObject.SetActive(false);
        }
        private void PaintSunHUD(Display d)
        {
            bool live=player.Dueling;
            d.sunTrack.gameObject.SetActive(live);
            if(live){
                d.Compass.Root.gameObject.SetActive(false);
                d.Sight.Visibility.alpha=0;
                var boss=player.Phoenix;
                d.sunName.text=LastLightSunbird.Title+"     "+boss.Intent;
                d.sunTrack.anchoredPosition=Vector2.down*(player.stereo?77:47);
                UpdateMeter(d.sunFill,boss.Health/LastLightSunbird.Vitality);
            }
            bool dawn=player.SeeingDawn;
            d.dawnVerse.gameObject.SetActive(dawn && page==Page.Play);
            if(!player.InPassage){
                float age=player.DawnAge;
                d.HudOpacity.alpha=dawn ? 1f-Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(age/.64f,(14f-age)/1.15f))) : 1f;
            }
            if(!dawn)return;
            d.Compass.Root.gameObject.SetActive(false);
            d.Sight.Visibility.alpha=0;
            float t=player.DawnAge;
            d.dawnVerse.color=new Color(1,.91f,.65f,Mathf.Clamp01(Mathf.Min((t-6f)/1.7f,(13.6f-t)/2f)));
        }

        private void BuildGrowth(Display d)
        {
            var root=Window(d,Page.Growth,"守灯人",568,382);
            var a=d.growth;
            a.balance=Label(root,"",Top,0,-78,356,30,18,Gold);
            string[] labels={"生命","光能","耐力"};
            for(int i=0;i<3;i++)
            {
                int row=i;
                float y=-129-61*i;
                Label(root,labels[i],Top,-211,y,76,34,21,Paper);
                for(int j=0;j<5;j++){
                    var bead=Plate(root,"Rank",Top,-152+16*j,y,9,9,Rule);
                    bead.transform.localRotation=Quaternion.Euler(0,0,45);
                    bead.raycastTarget=false;a.beads[i,j]=bead;
                }
                a.amounts[i]=Label(root,"",Top,14,y,166,35,19,Paper);
                a.buttons[i]=Action(root,"",Top,176,y,132,42,()=>Invest(row));
                a.prices[i]=a.buttons[i].GetComponentInChildren<Text>();
            }
            a.message=Label(root,"",Top,0,-297,460,31,16,Turquoise);
            a.buttons[3]=Action(root,"返回",Bottom,0,47,126,35,()=>Invest(3));
        }
        private void Invest(int row)
        {
            if(page!=Page.Growth)return;
            if(row==3){GoBack();return;}
            focus=row;
            if(!player.Upgrade(row,out growthMessage))LastLightSfx.Play("latch",.34f);
            RefreshMenu();
        }
        private void PaintGrowth(GrowthPanel a)
        {
            a.balance.text=inventory.Unlimited?"辉光    ∞":"辉光    "+inventory.Count(Supply.GlowShard,false);
            for(int i=0;i<3;i++)
            {
                for(int j=0;j<5;j++)a.beads[i,j].color=j<player.Rank(i)?Gold:new Color32(65,83,89,255);
                int cost=player.GlowCost(i);
                float cap=i==0?player.MaxHealth:i==1?player.MaxLight:player.SprintDuration;
                string unit=i==2?" 秒":"";
                a.amounts[i].text=cap.ToString("0.#")+(cost>0?"  →  "+(cap+(i==2?1.2f:20f)).ToString("0.#"):"")+unit;
                a.prices[i].text=cost==0?"已满":"辉光  × "+cost;
                Emphasize(a.buttons[i],focus==i);
            }
            a.message.text=growthMessage.Length>0?growthMessage:player.LightCapacity<player.MaxLight?
                "灯芯受损 · 当前光能上限 "+player.LightCapacity:"";
            Emphasize(a.buttons[3],focus==3);
        }
    }
}
