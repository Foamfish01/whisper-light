using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace LastLight
{
    public sealed partial class LastLightInterface
    {
        private LastLightObject routeSource;
        private List<LastLightObject> routeList;
        private int routeOffset;
        private int VisibleStops => Mathf.Min(3,routeList.Count-routeOffset);
        private bool CanPack => routeSource && routeSource.kind==ObjectKind.WayBeacon;
        internal LastLightObject WorkshopSource => page == Page.Craft ? routeSource : null;
        private int WorkshopRows => player.AtWorkshop(routeSource) ? (player.LightCapacity<player.MaxLight ? 2 : 1) : 0;
        private int RouteCount => 2+WorkshopRows+VisibleStops+(routeList.Count>3 ? 1 : 0)+(CanPack ? 1 : 0);

        internal void OpenRoutes(LastLightObject origin,List<LastLightObject> targets)
        {
            routeSource=origin;
            routeList=targets;
            routeOffset=0;
            menuStatus="";
            Show(Page.Routes);
        }

        private void BuildRoutes(Display d)
        {
            var pane = Window(d,Page.Routes,"归火",465,428);
            d.RouteTitle=pane.GetComponentInChildren<Text>();
            d.RouteTitle.rectTransform.sizeDelta=new Vector2(258,43);
            d.RouteStatus=Label(pane,"",Top,0,-76,397,22,15,Muted);
            for(int i=0;i<d.RouteButtons.Length;i++)
            {
                int row=i;
                var button=d.RouteButtons[i]=Action(pane,"归火",Top,0,-119-i*43,355,37,()=>Activate(row));
                d.RouteNames[i]=button.GetComponentInChildren<Text>();
                d.RouteNames[i].fontSize=17;
                var mark=d.RouteLights[i]=Plate(button.transform,"Route light",Center,-150,0,19,20,Gold);
                mark.sprite=icons[(int)Supply.Lantern];
                mark.preserveAspect=true;
                mark.raycastTarget=false;
            }
        }

        private static string StopName(LastLightObject node) => node.kind==ObjectKind.Bed && node.label=="床"?"初始瞭望塔":node.label;
        private void RefreshRoutes(Display d)
        {
            var menu=d.Menus[(int)Page.Routes-1];
            menu.sizeDelta=new Vector2(465,120+RouteCount*43);
            d.RouteTitle.text=StopName(routeSource);
            d.RouteTitle.color=Gold;
            d.RouteStatus.text=menuStatus.Length>0 ? menuStatus : player.IsBound(routeSource)?"归火已系于此":"沿灯光抵达已点亮的住处";
            int count=RouteCount;
            int extra=WorkshopRows;
            for(int i=0;i<d.RouteButtons.Length;i++)
            {
                d.RouteButtons[i].gameObject.SetActive(i<count);
                if(i>=count)continue;
                if(i==0) d.RouteNames[i].text=player.IsBound(routeSource)?"休整":"休整并设为重生点";
                else if(i==1 && extra>0)d.RouteNames[i].text="灯火工坊";
                else if(i==2 && extra==2)d.RouteNames[i].text=$"补缀灯芯   {player.LightCapacity} → {player.LightCapacity+LastLightPlayer.ScarCost}   ·   辉光 1";
                else if(i<=extra+VisibleStops)
                {
                    var stop=routeList[routeOffset+i-1-extra];
                    int meters=Mathf.RoundToInt(Vector3.Distance(routeSource.transform.position,stop.transform.position));
                    d.RouteNames[i].text=$"传送 · {StopName(stop)}    {meters} m";
                }
                else if(i==count-1)d.RouteNames[i].text="返回";
                else if(CanPack && i==count-2)d.RouteNames[i].text=player.IsBound(routeSource)?"回收石灯塔 · 重生点移回塔屋":"回收石灯塔";
                else d.RouteNames[i].text=$"下一页    {routeOffset/3+1} / {(routeList.Count+2)/3}";
                d.RouteLights[i].enabled=i==0 || i>extra && i<=extra+VisibleStops;
                d.RouteLights[i].color=i==focus ? new Color32(121,77,22,255) : Gold;
                Emphasize(d.RouteButtons[i],i==focus);
            }
        }

        private void ChooseRoute(int i)
        {
            if(i<0||i>=RouteCount)return;
            if(i==RouteCount-1){ GoBack();return; }
            bool ok;
            if(i==0)ok=player.BindLight(routeSource);
            else if(i==1 && WorkshopRows>0)
            {
                menuStatus="";
                Show(Page.Craft);
                return;
            }
            else if(i==2 && WorkshopRows==2)
            {
                bool mended=player.MendLight(routeSource);
                menuStatus=mended ? "灯芯已补好   ·   光能上限 "+player.LightCapacity :
                    player.Inventory.Offhand==Supply.GlowShard ? "请把副手辉光移入背包" : "需要辉光 1";
                if(mended && WorkshopRows<2)focus=0;
                RefreshMenu();
                return;
            }
            else if(i<=VisibleStops+WorkshopRows)ok=player.TravelLight(routeList[routeOffset+i-1-WorkshopRows]);
            else if(CanPack && i==RouteCount-2)
            {
                ok=player.RecoverBuiltLight(routeSource);
                if(!ok){menuStatus="背包空间不足";RefreshMenu();return;}
            }
            else
            {
                routeOffset=(routeOffset+3>=routeList.Count)?0:routeOffset+3;
                focus=1+WorkshopRows;
                menuStatus="";
                RefreshMenu();return;
            }
            if(ok) Show(Page.Play);
            else { menuStatus="落脚处被挡住了"; RefreshMenu(); }
        }
    }
}