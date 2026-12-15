using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Form=LastLight.LastLightEngraving.Form;

namespace LastLight
{
    public sealed partial class LastLightInterface
    {
        private const float PaperW=636, PaperH=412, PaperX=-123, PaperY=-14;
        private static readonly string[] Tender={"辉光","木料","石料"};
        private static readonly string[] Legends={"图例 · 全部","图例 · 守卫","图例 · 灯火"};
        private static readonly string[] Editions={"塔脚","近林","湖岸","三家归火","山谷深处","全境"};
        private static readonly int[] Scales={1,2,5,10,20,50,100,200,500,1000};
        private readonly List<AtlasSite> places=new List<AtlasSite>(96);
        private readonly List<Vector2> plotted=new List<Vector2>(96);
        private readonly List<int> shownPlaces=new List<int>(96);
        private readonly Vector4[] openings=new Vector4[20];
        private Material inkChart;
        private Texture2D pineMap;
        private int payWith,legend=0,shownLevel,hoverSite=-1,scaleStep;
        private bool downLatched,dragChart,mouseTravel;
        private float span,goalSpan,unrollAt=-50f,fromRadius,radiusShown,nextTick,toastEnd;
        private Vector2 chartCenter,zoomAnchor,grabAt,grabCenter,chartCursor,underCursor,lastMouse;
        private string atlasToast;
        private Page chartReturn;
        private sealed class AtlasView
        {
            internal RectTransform map;
            internal readonly List<LastLightEngraving> pins=new List<LastLightEngraving>();
            internal LastLightEngraving arrow,marker,reticle,siteIcon,rose;
            internal Text name,detail,distance,level,expansion,balance,hint,scale,heading;
            internal RectTransform scaleBar,veil,shop,key;
            internal Text filterText,plotText;
            internal Button plotButton,buyButton;
            internal int lastStep=-1,lastMetres=-1;
            internal Image plot,filter,buy;
            internal readonly Image[] prices=new Image[3];
            internal readonly Text[] costs=new Text[3];
            internal readonly LastLightEngraving[] pages=new LastLightEngraving[LastLightPlayer.AtlasSheets];
        }

        private void BuildChart(Display d)
        {
            var a=d.atlas=new AtlasView();
            var pane=Window(d,Page.Atlas,"山谷舆图",920,486);
            var title=pane.GetComponentInChildren<Text>();
            title.rectTransform.anchoredPosition=new Vector2(-371,-27);
            title.rectTransform.sizeDelta=new Vector2(148,35);
            title.fontSize=23;title.resizeTextMaxSize=23;
            a.heading=Label(pane,"",Center,-155,214,270,26,14,Muted,TextAnchor.MiddleLeft);
            a.filter=Action(pane,"全部",Center,122,214,129,29,()=>FilterChart(1));
            a.filterText=a.filter.GetComponentInChildren<Text>();
            a.level=Label(pane,"",Center,275,214,151,28,14,Brass,TextAnchor.MiddleLeft);
            Action(pane,"返回",Center,398,214,73,30,CloseChart);

            var sheet=a.map=Rect(pane,"Survey sheet",Center,PaperX,PaperY,PaperW,PaperH);
            var raw=sheet.gameObject.AddComponent<RawImage>();
            raw.raycastTarget=false;
            if(!inkChart)
            {
                var shader=Resources.Load<Shader>("LastLightAtlas");
                if(shader && shader.isSupported)inkChart=new Material(shader);
            }
            if(inkChart)raw.material=inkChart;else raw.color=Ink;
            Frame(sheet,menuFrame,Brass,1.35f);
            Etch(sheet,Form.Compass,AtlasKind.Star,Center,-281,151,48,48,Brass);
            Label(sheet,"N",Center,-281,181,18,16,12,Gold);
            a.veil=Rect(sheet,"Uncharted",Center,0,0,285,90);
            a.rose=Etch(a.veil,Form.Compass,AtlasKind.Star,Center,0,0,69,69,Gold);
            var note=Label(a.veil,"未绘之地",Center,0,-76,234,36,24,Gold);
            Typeset(note);
            a.arrow=Etch(sheet,Form.Symbol,AtlasKind.Arrow,Center,0,0,28,28,Turquoise);
            a.marker=Etch(sheet,Form.Beacon,AtlasKind.Mark,Center,0,0,22,22,Gold);
            a.reticle=Etch(sheet,Form.Reticle,AtlasKind.Star,Center,0,0,31,31,Paper);
            var readout=Plate(sheet,"Distance key",Center,-245,-174,110,38,Ink);
            Frame(readout.transform,actionFrame,Edge,1.75f);
            a.scale=Label(readout.transform,"",Center,0,5,96,20,12,Paper);
            a.scaleBar=Plate(readout.transform,"Scale",Center,0,-7,62,1.4f,Brass).rectTransform;
            for(int j=0;j<2;j++)Plate(a.scaleBar,"Scale end",new Vector2(j,.5f),0,2,1.2f,5,Brass);
            Action(sheet,"−",Center,151,-177,35,32,()=>ChangeZoom(-.43f,Vector2.zero));
            Action(sheet,"+",Center,191,-177,35,32,()=>ChangeZoom(.43f,Vector2.zero));
            Action(sheet,"定位",Center,254,-177,78,32,RecenterChart);

            var side=Rect(pane,"Survey ledger",Center,320,PaperY,224,412);
            Frame(side,menuPanel,new Color32(8,23,29,228),1.35f);
            Frame(side,menuFrame,Edge,1.35f);
            a.siteIcon=Etch(side,Form.Pin,AtlasKind.Tower,Center,0,165,42,42,Gold);
            a.name=Label(side,"",Center,0,124,202,34,20,Gold);
            Typeset(a.name);
            a.detail=Label(side,"",Center,0,94,200,26,14,Paper);
            a.distance=Label(side,"",Center,0,72,207,22,13,Muted);
            a.plot=Action(side,"标记图心",Center,0,39,167,32,PlotCenter);
            a.plotButton=a.plot.GetComponent<Button>();
            a.plotText=a.plot.GetComponentInChildren<Text>();
            Etch(side,Form.Filigree,AtlasKind.Star,Center,0,4,185,14,Brass);
            for(int j=0;j<a.pages.Length;j++)
                a.pages[j]=Etch(side,Form.Gem,AtlasKind.Star,Center,(j-2.5f)*19,-14,10,10,Brass);
            a.expansion=Label(side,"",Center,0,-39,210,26,15,Gold);
            a.shop=Rect(side,"Exchange",Center,0,0,210,400);
            for(int j=0;j<3;j++)
            {
                int item=j;
                var price=a.prices[j]=Action(a.shop,"",Center,(j-1)*64,-81,58,51,()=>SetTender(item));
                var button=price.GetComponent<LastLightMenuButton>();
                var glyph=Plate(button.Visuals,"Tender",Center,0,9,17,17,Paper);
                glyph.sprite=icons[(int)LastLightPlayer.SheetCurrency(j)];glyph.preserveAspect=true;
                button.AttachGlyph(glyph);
                var counts=a.costs[j]=price.GetComponentInChildren<Text>();
                counts.rectTransform.anchoredPosition=new Vector2(0,-10);
                counts.rectTransform.sizeDelta=new Vector2(52,21);counts.fontSize=13;
            }
            a.balance=Label(a.shop,"",Center,0,-122,208,22,13,Muted);
            a.buy=Action(a.shop,"购入图页",Center,0,-155,182,36,BuyChart);
            a.buyButton=a.buy.GetComponent<Button>();
            a.key=Rect(side,"Map key",Center,0,-112,206,122);
            var kinds=new[]{AtlasKind.Tower,AtlasKind.Danger,AtlasKind.Refuge,AtlasKind.Camp,AtlasKind.Lamp,AtlasKind.Letter};
            var names=new[]{"瞭望塔","敌据点","归火处","已驱雾","灯具","来信"};
            for(int j=0;j<kinds.Length;j++)
            {
                float x=-83+(j%2)*99,y=38-(j/2)*38;
                var color=j==1?Warning:j==0||j==4?Gold:j==5?Paper:Turquoise;
                Etch(a.key,Form.Pin,kinds[j],Center,x,y,25,25,color);
                Label(a.key,names[j],Center,x+50,y,65,24,13,Paper,TextAnchor.MiddleLeft);
            }
            a.hint=Label(side,"",Center,0,-185,199,23,12,Turquoise);
        }

        private bool PreparePaper()
        {
            if(!inkChart || !player.CanChart)return false;
            var sky=player.GetComponent<LastLightAtmosphere>();
            if(!sky)return false;
            sky.Bind(inkChart);
            var data=player.AtlasTerrain;
            if(data.alphamapTextureCount>0)inkChart.SetTexture("_Cover",data.GetAlphamapTexture(0));
            if(!pineMap)
            {
                // Build the tree ink once, never walk GameObjects or read back the camera for the map.
                const int n=1024;
                var pixels=new byte[n*n];
                var types=data.treePrototypes;
                var wood=new bool[types.Length];
                for(int j=0;j<types.Length;j++)wood[j]=types[j].prefab && types[j].prefab.name.Contains("Pine");
                foreach(var tr in data.treeInstances)
                {
                    if(tr.prototypeIndex>=wood.Length || !wood[tr.prototypeIndex])continue;
                    int x=Mathf.Clamp((int)(n*tr.position.x),1,n-2),y=Mathf.Clamp((int)(n*tr.position.z),1,n-2);
                    pixels[y*n+x]=240;
                    for(int k=-1;k<=1;k+=2)
                    {
                        int b=y*n+x;
                        if(pixels[b+k]<58)pixels[b+k]=58;
                        if(pixels[b+k*n]<58)pixels[b+k*n]=58;
                    }
                }
                pineMap=new Texture2D(n,n,TextureFormat.R8,true,true){name="Atlas pine ink",wrapMode=TextureWrapMode.Clamp};
                pineMap.SetPixelData(pixels,0);pineMap.Apply(true,true);
            }
            inkChart.SetTexture("_Trees",pineMap);
            inkChart.SetTexture("_PatrolClearMap",player.PatrolClearMap?player.PatrolClearMap:Texture2D.blackTexture);
            inkChart.SetTexture("_BuiltLightMap",player.BuiltLightMap?player.BuiltLightMap:Texture2D.blackTexture);
            inkChart.SetInt("_HoleCount",player.AtlasOpenings(openings));
            inkChart.SetVectorArray("_Holes",openings);
            return true;
        }
        private void OpenChart(bool pad)
        {
            if(!PreparePaper()){player.Notify("当前无法展开舆图");return;}
            chartReturn=page==Page.Pause?Page.Pause:Page.Play;
            shownLevel=player.AtlasLevel;
            gamepad=pad;dragChart=false;lastMouse=Input.mousePosition;
            chartCursor=Vector2.zero;legend=0;hoverSite=-1;
            toastEnd=-1; unrollAt=-50;fromRadius=radiusShown=player.SheetRadius(shownLevel);
            chartCenter=player.Surveyed(player.AtlasHere)?player.AtlasHere:player.AtlasHome;
            span=goalSpan=shownLevel==0?160:Mathf.Clamp(player.SheetRadius(shownLevel)*2.15f,98,230);
            zoomAnchor=Vector2.zero;
            player.AtlasSites(places);
            if(shownLevel<LastLightPlayer.AtlasSheets)
                for(int k=0;k<3;k++)
                    if(inventory.Count(LastLightPlayer.SheetCurrency(k),false)>=LastLightPlayer.SheetCost(shownLevel,k))
                    {payWith=k;break;}
            Show(Page.Atlas);
            LastLightSfx.Play("glade_paper",.54f,.035f);
            UpdateLedger();
            DrawAtlas();
        }
        private void CloseChart()
        {
            dragChart=false;
            LastLightSfx.Play("glade_paper",.36f,.05f);
            Show(chartReturn);
            if (chartReturn==Page.Pause) { focus=5; RefreshMenu(); }
        }
        private void Toast(string value)
        {
            atlasToast=value;toastEnd=Time.unscaledTime+1.9f;
        }
        private void SetTender(int n)
        {
            payWith=(n+3)%3;toastEnd=-1;
            UpdateLedger();
        }
        private void BuyChart()
        {
            if(page!=Page.Atlas || Time.unscaledTime-unrollAt<1.35f || shownLevel>=LastLightPlayer.AtlasSheets)return;
            if(!player.PurchaseSheet(shownLevel,payWith,out var reason))
            {
                Toast(reason);LastLightSfx.Play("glade_clock",.35f,.025f);return;
            }
            fromRadius=player.SheetRadius(shownLevel);
            shownLevel=player.AtlasLevel;
            unrollAt=Time.unscaledTime;
            chartCenter=player.AtlasHome;
            chartCursor=zoomAnchor=Vector2.zero;
            goalSpan=Mathf.Min(MaxSpan,player.SheetRadius(shownLevel)*2.37f);
            player.AtlasSites(places);
            LastLightSfx.Play("glade_paper",.65f);
            LastLightSfx.PlayAfter("glade_note0",.07f,.43f);
            LastLightSfx.PlayAfter("glade_note1",.34f,.32f);
            LastLightSfx.PlayAfter("glade_note2",.76f,.40f);
            toastEnd=-1;
            UpdateLedger();
        }
        private void UpdateLedger()
        {
            foreach(var d in new[]{left,right})
            {
                var a=d.atlas;
                a.level.text="图页   "+shownLevel+"  /  "+LastLightPlayer.AtlasSheets;
                a.heading.text=shownLevel==0?"初始瞭望塔":"初始瞭望塔    /    "+(shownLevel==LastLightPlayer.AtlasSheets?"全境":"半径 "+player.SheetRadius(shownLevel)+" m");
                for(int i=0;i<a.pages.Length;i++)a.pages[i].Style(Form.Gem,AtlasKind.Star,i<shownLevel?Gold:Edge);
                bool done=shownLevel==LastLightPlayer.AtlasSheets;
                a.shop.gameObject.SetActive(!done);
                a.key.gameObject.SetActive(done);
                if(done){a.expansion.text="全境已绘";continue;}
                a.expansion.text=Editions[shownLevel]+"   ·   "+(shownLevel==5?"全境":player.SheetRadius(shownLevel+1)+" m");
                for(int j=0;j<3;j++)
                {
                    a.costs[j].text="× "+LastLightPlayer.SheetCost(shownLevel,j);
                    Emphasize(a.prices[j],payWith==j);
                }
                int owned=inventory.Count(LastLightPlayer.SheetCurrency(payWith),false);
                int cost=LastLightPlayer.SheetCost(shownLevel,payWith);
                a.balance.text=Tender[payWith]+"   "+owned+"  /  "+cost;
                a.balance.color=owned>=cost?Turquoise:Warning;
            }
        }

        private float MaxSpan
        {
            get { var size=player.AtlasMax-player.AtlasMin;return Mathf.Max(size.x,size.y*PaperW/PaperH)*1.12f; }
        }
        private Vector2 Constrain(Vector2 at)
        {
            return Vector2.Min(Vector2.Max(at,player.AtlasMin),player.AtlasMax);
        }
        private Vector2 MapScreen(Vector2 at) => (at-chartCenter)*(PaperW/span);
        private Vector2 MapWorld(Vector2 xy) => chartCenter+xy*(span/PaperW);
        private bool OnPaper(Vector2 v,float pad=0) => Mathf.Abs(v.x)<PaperW*.5f-pad && Mathf.Abs(v.y)<PaperH*.5f-pad;
        private void RecenterChart()
        {
            chartCenter=shownLevel>0?player.AtlasHere:player.AtlasHome;
            zoomAnchor=chartCursor=Vector2.zero;
            goalSpan=shownLevel==0?160:110;
            LastLightSfx.Play("glade_note0",.23f,.02f);
        }
        private void FilterChart(int delta)
        {
            legend=(legend+delta+3)%3;
            LastLightSfx.Play("glade_clock",.32f);
            DrawAtlas();
        }
        private void ChangeZoom(float amount,Vector2 pivot)
        {
            zoomAnchor=pivot;
            goalSpan=Mathf.Clamp(goalSpan*Mathf.Exp(-amount),24,MaxSpan);
        }
        private void DriveChart(Vector2 pan,float zoom,float dt)
        {
            if(pan.sqrMagnitude>.042f || Mathf.Abs(zoom)>.20f)
            {
                chartCursor=zoomAnchor=Vector2.zero;
                if(pan.sqrMagnitude>.042f)
                    chartCenter=Constrain(chartCenter+Vector2.ClampMagnitude(pan,1f)*(.64f*span*dt));
                if(Mathf.Abs(zoom)>.20f)ChangeZoom(zoom*1.96f*dt,Vector2.zero);
            }
        }
        private void ChartInput(bool padConfirm, int tenderStep)
        {
            bool leftB=Input.GetKeyDown(KeyCode.JoystickButton4),rightB=Input.GetKeyDown(KeyCode.JoystickButton5);
            if (leftB != rightB) tenderStep = leftB ? -1 : 1;
            bool buy = Input.GetKeyDown(KeyCode.JoystickButton2) || Input.GetKeyDown(KeyCode.X);
            bool home = Input.GetKeyDown(KeyCode.JoystickButton3) || Input.GetKeyDown(KeyCode.Space);
            bool filter = Input.GetKeyDown(KeyCode.T) || Input.GetKeyDown(KeyCode.JoystickButton8);
            bool clear = Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.JoystickButton9);
            var pan = new Vector2(Input.GetAxisRaw("LLMoveX"), -Input.GetAxisRaw("LLMoveY"));
            float zoom = -Input.GetAxisRaw("LLLookY");
            if (ChartPad(pan,zoom,Time.unscaledDeltaTime,padConfirm,tenderStep,buy,home,filter,clear)) return;
            if(Input.GetKeyDown(KeyCode.Alpha1))SetTender(0);
            if(Input.GetKeyDown(KeyCode.Alpha2))SetTender(1);
            if(Input.GetKeyDown(KeyCode.Alpha3))SetTender(2);
            Vector2 mouse=Input.mousePosition;
            var d=player.stereo && mouse.x>=Screen.width*.5f?right:left;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(d.atlas.map,mouse,null,out var local);
            bool inside=OnPaper(local,4) && !(local.y<-155 && local.x>128);
            bool moved=(mouse-lastMouse).sqrMagnitude>.1f;lastMouse=mouse;
            if(inside && (moved || Input.GetMouseButtonDown(0) || Input.mouseScrollDelta.y!=0))
            { gamepad=false; chartCursor=local; }
            if(inside && Input.GetMouseButtonDown(0))
            {
                dragChart=true;mouseTravel=false;grabCenter=chartCenter;grabAt=local;
                goalSpan=span;
            }
            if(dragChart && Input.GetMouseButton(0))
            {
                if((local-grabAt).sqrMagnitude>10)mouseTravel=true;
                if(mouseTravel)chartCenter=Constrain(grabCenter-(local-grabAt)*(span/PaperW));
            }
            if(inside && !dragChart && Input.mouseScrollDelta.y!=0)ChangeZoom(Input.mouseScrollDelta.y*.26f,local);
            bool click=dragChart && Input.GetMouseButtonUp(0) && !mouseTravel && inside;
            if(!Input.GetMouseButton(0))dragChart=false;
            pan=Vector2.zero;
            if(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow))pan.y=1;
            if(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow))pan.y=-1;
            if(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow))pan.x=1;
            if(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow))pan.x=-1;
            zoom=0;
            if(Input.GetKey(KeyCode.Equals)||Input.GetKey(KeyCode.KeypadPlus))zoom=1;
            if(Input.GetKey(KeyCode.Minus)||Input.GetKey(KeyCode.KeypadMinus))zoom=-1;
            DriveChart(pan,zoom,Mathf.Min(.06f,Time.unscaledDeltaTime));
            if((click && shownLevel>0) || Input.GetKeyDown(KeyCode.Return))
            {
                if(shownLevel==0) { BuyChart(); return; }
                ProjectPlaces();
                ToggleMark();
            }
        }
        // Read the controller before the mouse. A stationary desktop pointer must not take
        // the reticle away from the centre of either eye while the map is open.
        private bool ChartPad(Vector2 pan,float zoom,float dt,bool confirm,int tenderStep,
            bool buy,bool home,bool filter,bool clear)
        {
            if (pan.sqrMagnitude<=.042f && Mathf.Abs(zoom)<=.20f && !confirm && tenderStep==0 &&
                !buy && !home && !filter && !clear) return false;
            gamepad=true;
            dragChart=false;
            chartCursor=zoomAnchor=Vector2.zero;
            if (tenderStep!=0 && shownLevel<LastLightPlayer.AtlasSheets)
            {
                SetTender(payWith+tenderStep);
                LastLightMenuButton.Sound();
            }
            if (home) RecenterChart();
            else DriveChart(pan,zoom,Mathf.Min(.06f,dt));
            if (filter) FilterChart(1);
            if (clear) RemoveMark();
            else if (buy || (confirm && shownLevel==0)) BuyChart();
            else if (confirm) { ProjectPlaces(); ToggleMark(); }
            return true;
        }

        private void PlotCenter()
        {
            if(player.HasAtlasMark){ RemoveMark();return; }
            chartCursor=Vector2.zero;ProjectPlaces();ToggleMark();
        }
        private void RemoveMark()
        {
            if(!player.HasAtlasMark)return;
            DeferPin=false;
            player.SetAtlasMark(Vector2.zero,null);
            toastEnd=-1;LastLightSfx.Play("glade_clock",.31f);
        }
        private void ToggleMark()
        {
            if(page!=Page.Atlas)return;
            if(player.HasAtlasMark && (hoverSite>=0 ?
                (places[hoverSite].at-player.AtlasMark).sqrMagnitude<.25f :
                (MapScreen(player.AtlasMark)-chartCursor).sqrMagnitude<16*16))
            { RemoveMark();return; }
            var point=hoverSite<0?underCursor:places[hoverSite].at;
            if(!player.Surveyed(point)||(point-player.AtlasHome).sqrMagnitude>radiusShown*radiusShown)
            { Toast("此处尚未绘入图页");return; }
            string name=hoverSite<0?"灯标":places[hoverSite].name;
            if(player.SetAtlasMark(point,name))
            {
                DeferPin=false;toastEnd=-1;
                LastLightSfx.Play("glade_latch",.35f);LastLightSfx.PlayAfter("glade_note2",.06f,.27f);
            }
        }
        private void ProjectPlaces()
        {
            plotted.Clear();shownPlaces.Clear();
            int previous=hoverSite;hoverSite=-1;
            underCursor=MapWorld(chartCursor);
            if (shownLevel==0) return;
            float best=16*16;
            for(int i=0;i<places.Count;i++)
            {
                var site=places[i];
                if(legend==1 && site.kind!=AtlasKind.Danger || legend==2 && site.kind!=AtlasKind.Lamp &&
                   site.kind!=AtlasKind.Refuge && site.kind!=AtlasKind.Tower)continue;
                if((site.at-player.AtlasHome).sqrMagnitude>radiusShown*radiusShown)continue;
                var pos=MapScreen(site.at);
                if(!OnPaper(pos,19) || (pos.y<-144 && (pos.x>117 || pos.x<-178)) || (pos.x<-248 && pos.y>117))continue;
                bool hidden=false;
                for(int j=0;j<plotted.Count;j++)if((plotted[j]-pos).sqrMagnitude<27*27){hidden=true;break;}
                if(hidden)continue;
                plotted.Add(pos);shownPlaces.Add(i);
                float sq=(pos-chartCursor).sqrMagnitude;
                if(sq<best){best=sq;hoverSite=i;}
            }
            if(previous!=hoverSite && hoverSite>=0 && !dragChart && Time.unscaledTime>nextTick)
            { LastLightSfx.Play("glade_clock",.16f,.09f);nextTick=Time.unscaledTime+.21f; }
        }
        private static Color MarkColor(AtlasSite item) => item.kind==AtlasKind.Danger?Warning:
            item.kind==AtlasKind.Tower || item.kind==AtlasKind.Lamp?Gold:item.lit?Turquoise:Paper;
        private void DrawAtlas()
        {
            if(!inkChart || !player.CanChart)return;
            float now=Time.unscaledTime;
            float t=Mathf.SmoothStep(0,1,(now-unrollAt)/1.35f);
            radiusShown=Mathf.Lerp(fromRadius,player.SheetRadius(shownLevel),t);
            float oldSpan=span;
            span=Mathf.Lerp(span,goalSpan,1f-Mathf.Exp(-15f*Mathf.Min(.08f,Time.unscaledDeltaTime)));
            if(Mathf.Abs(goalSpan-span)<.001f)span=goalSpan;
            chartCenter=Constrain(chartCenter+zoomAnchor*((oldSpan-span)/PaperW));
            int step=0;
            while(step<Scales.Length-1 && Scales[step+1]*PaperW/span<83)step++;
            if(scaleStep!=step && now>nextTick && t>.98f)
            { LastLightSfx.Play("glade_paper",.17f,.1f);nextTick=now+.24f; }
            scaleStep=step;
            var origin=player.AtlasHome;
            inkChart.SetVector("_View",new Vector4(chartCenter.x,chartCenter.y,span,span*PaperH/PaperW));
            inkChart.SetVector("_Page",new Vector4(origin.x,origin.y,radiusShown,1f-t));
            inkChart.SetVector("_Dial",new Vector4(now,Scales[step],0,0));
            ProjectPlaces();
            RenderChart(left.atlas,now);
            if(player.stereo)RenderChart(right.atlas,now);
        }
        private void RenderChart(AtlasView a,float now)
        {
            bool known=shownLevel>0;
            a.veil.gameObject.SetActive(!known);
            if(!known)
            {
                a.veil.anchoredPosition=Vector2.ClampMagnitude(MapScreen(player.AtlasHome),110f);
                a.rose.rectTransform.localScale=Vector3.one*(1+.039f*Mathf.Sin(now*1.6f))*Mathf.Clamp(Mathf.Sqrt(160f/span),.68f,1.4f);
            }
            a.scaleBar.sizeDelta=new Vector2(Scales[scaleStep]*PaperW/span,1.4f);
            if(a.lastStep!=scaleStep){a.lastStep=scaleStep;a.scale.text=Scales[scaleStep]+" m";}
            a.filterText.text=Legends[legend];
            Vector2 here=MapScreen(player.AtlasHere);
            bool overlap=false;
            var markerAt=MapScreen(player.AtlasMark);
            bool above=false;
            while(a.pins.Count<plotted.Count)
            {
                var pin=Etch(a.map,Form.Pin,AtlasKind.Camp,Center,0,0,26,26,Paper);
                pin.transform.SetSiblingIndex(1);a.pins.Add(pin);
            }
            for(int j=0;j<a.pins.Count;j++)
            {
                var pin=a.pins[j];
                if(j>=plotted.Count) {pin.gameObject.SetActive(false);continue;}
                pin.gameObject.SetActive(true);
                int index=shownPlaces[j];var site=places[index];
                if((plotted[j]-here).sqrMagnitude<21*21)overlap=true;
                if((plotted[j]-markerAt).sqrMagnitude<20*20)above=true;
                bool focusHere=index==hoverSite;
                pin.Style(Form.Pin,site.kind,MarkColor(site),focusHere);
                pin.rectTransform.anchoredPosition=plotted[j];
                pin.rectTransform.localScale=Vector3.one*(focusHere?1.15f:1);
            }
            a.arrow.Style(overlap?Form.Bearing:Form.Symbol,AtlasKind.Arrow,Turquoise);
            a.arrow.rectTransform.sizeDelta=Vector2.one*(overlap?44:28);
            a.arrow.gameObject.SetActive(known && OnPaper(here,overlap?26:16));
            a.arrow.rectTransform.anchoredPosition=here;
            if(player.view)a.arrow.rectTransform.localEulerAngles=new Vector3(0,0,-player.view.transform.eulerAngles.y);
            bool marked=known && player.HasAtlasMark && OnPaper(markerAt,13);
            a.marker.gameObject.SetActive(marked);
            if(marked)
            {
                a.marker.rectTransform.anchoredPosition=markerAt+Vector2.up*(above?(markerAt.y>165?-26:26):0);
                a.marker.rectTransform.localScale=Vector3.one*(.9f+.06f*Mathf.Sin(now*4));
            }
            a.reticle.gameObject.SetActive(known && hoverSite<0 && chartCursor==Vector2.zero && (here.sqrMagnitude>225));
            bool plottedHere=hoverSite>=0;
            var s=plottedHere?places[hoverSite]:default;
            bool visible=known && player.Surveyed(underCursor) &&
                (player.AtlasHome-underCursor).sqrMagnitude<=radiusShown*radiusShown;
            a.siteIcon.Style(Form.Pin,plottedHere?s.kind:AtlasKind.Mark,plottedHere?MarkColor(s):Brass);
            a.name.text=plottedHere?s.name:!known?"空白图册":visible?"山谷灯标":"未绘之地";
            a.detail.text=plottedHere?s.detail:!known?"材料三选一":"";
            var where=plottedHere?s.at:underCursor;
            int metres=plottedHere||visible?Mathf.RoundToInt(Vector2.Distance(player.AtlasHere,where)):-1;
            if(metres!=a.lastMetres || metres<0)
            {
                a.lastMetres=metres;
                a.distance.text=metres>=0?"距你  "+metres+" m":player.HasAtlasMark?"已标 · "+player.AtlasMarkName:"";
            }
            a.plotButton.interactable=player.HasAtlasMark || (known && player.Surveyed(chartCenter) &&
                (chartCenter-player.AtlasHome).sqrMagnitude<=radiusShown*radiusShown);
            a.plotText.text=player.HasAtlasMark?"移除灯标":"标记图心";
            a.buyButton.interactable=now-unrollAt>=1.35f;
            Emphasize(a.buy,gamepad && !known);
            Emphasize(a.plot,gamepad && known && a.plotButton.interactable);
            a.hint.text=now<toastEnd?atlasToast:"";
        }
    }
}
