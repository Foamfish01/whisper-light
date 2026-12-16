using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    internal enum AtlasKind { Tower, Refuge, Danger, Camp, Lamp, Letter, Bridge, Mark, Arrow, Star }

    internal readonly struct AtlasSite
    {
        internal readonly Vector2 at;
        internal readonly AtlasKind kind;
        internal readonly string name, detail;
        internal readonly bool lit;
        internal AtlasSite(Vector3 p, AtlasKind symbol, string title, string state, bool restored)
        {
            at=new Vector2(p.x,p.z);
            kind=symbol; name=title; detail=state; lit=restored;
        }
    }

    public sealed partial class LastLightPlayer
    {
        // Old slots used concentric sheets at home. New purchases keep their own origin.
        private readonly Vector2[] chartOrigins=new Vector2[AtlasSheets];
        private readonly Vector4[] atlasHoles=new Vector4[20];
        private int atlasHoleCount;
        internal Vector2 SheetOrigin(int level) => level>0?chartOrigins[level-1]:AtlasHere;
        internal void RefreshAtlasOpenings() => atlasHoleCount=AtlasOpenings(atlasHoles);
        // Opening the atlas pauses time. Flush a recent kill even before its dissolve finishes.
        internal void FlushAtlasClearings()
        {
            bool dirty=nextGroveReveal>0;
            nextGroveReveal=0;
            foreach(var site in patrols)
                if(site.chest && site.radius>0 && site.Defeated && !site.cleared)dirty=true;
            if(dirty)RebuildPatrolClear();
        }
        internal const int AtlasSheets=6;
        private static readonly int[] SheetRadii={0,56,120,220,420,960};
        internal int AtlasLevel { get; private set; }
        internal Vector2 AtlasHome => new Vector2(ClearAreaCenter.x,ClearAreaCenter.z);
        internal Vector2 AtlasHere => new Vector2(transform.position.x,transform.position.z);
        internal Vector2 AtlasMin => new Vector2(patrolTerrain.transform.position.x,patrolTerrain.transform.position.z);
        internal Vector2 AtlasMax => AtlasMin+new Vector2(patrolTerrain.terrainData.size.x,patrolTerrain.terrainData.size.z);
        internal TerrainData AtlasTerrain => patrolTerrain ? patrolTerrain.terrainData : null;
        internal bool CanChart => AtlasTerrain;
        internal bool HasAtlasMark { get; private set; }
        internal Vector2 AtlasMark { get; private set; }
        internal string AtlasMarkName { get; private set; }

        internal int SheetRadius(int n)
        {
            if(n<AtlasSheets)return SheetRadii[Mathf.Max(0,n)];
            // The sixth sheet must reach the opposite corner even if bought at the map edge.
            return Mathf.CeilToInt((AtlasMax-AtlasMin).magnitude)+1;
        }
        internal bool Surveyed(Vector2 point,float lastRadius=float.PositiveInfinity)
        {
            if(!CanChart)return false;
            var min=AtlasMin;var max=AtlasMax;
            if(point.x<min.x || point.y<min.y || point.x>max.x || point.y>max.y)return false;
            if(Daybreak)return true;
            for(int i=AtlasLevel;i>=1;i--)
            {
                float radius=SheetRadius(i);
                if(i==AtlasLevel)radius=Mathf.Min(radius,lastRadius);
                if((point-SheetOrigin(i)).sqrMagnitude<=radius*radius)return true;
            }
            if((point-AtlasHome).sqrMagnitude<10*10)return true;
            var uv=(point-min)/(max-min);
            if(PatrolClearMap && PatrolClearMap.GetPixelBilinear(uv.x,uv.y).r>.2f ||
               BuiltLightMap && BuiltLightMap.GetPixelBilinear(uv.x,uv.y).r>.2f)return true;
            for(int i=0;i<atlasHoleCount;i++){
                var hole=atlasHoles[i];
                float u=(point-new Vector2(hole.x,hole.y)).sqrMagnitude/(hole.z*hole.z);
                if(hole.w*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,1,u)))>.2f)return true;
            }
            return false;
        }
        internal static int SheetCost(int level,int currency) => (level+1)*(currency==0?1:2);
        internal static Supply SheetCurrency(int i) => i==0?Supply.GlowShard:i==1?Supply.Wood:Supply.Stone;
        internal bool PurchaseSheet(int expected,int currency,out string error)
        {
            error=null;
            if(Daybreak || !CanChart || expected!=AtlasLevel || currency<0 || currency>2 || AtlasLevel>=AtlasSheets)
            { error="图页已更新";return false; }
            if(string.IsNullOrEmpty(progressPath) || progressProtected)
            { error="存档暂不可写";return false; }
            int n=SheetCost(expected,currency);
            var before=Inventory.CaptureSlots();
            int selection=Inventory.SavedSelection;
            if(!Inventory.TrySpend(currency==1?n:0,currency==2?n:0,currency==0?n:0))
            { error="随身材料不足";return false; }
            chartOrigins[expected]=Vector2.Min(AtlasMax,Vector2.Max(AtlasMin,AtlasHere));
            AtlasLevel++;
            if(SaveProgress())
            {
                if(progressNotice=="保存失败")progressNoticeUntil=0;
                return true;
            }
            chartOrigins[expected]=Vector2.zero;
            AtlasLevel=expected;
            Inventory.RestoreSlots(before,selection);
            error="保存失败，已退还材料";
            return false;
        }
        internal bool SetAtlasMark(Vector2 at,string name)
        {
            if(name!=null && !Surveyed(at))return false;
            HasAtlasMark=name!=null;
            AtlasMark=HasAtlasMark?at:Vector2.zero;
            AtlasMarkName=name;
            RequestProgressSave();
            return true;
        }
        private void RestoreAtlas(ProgressFile data)
        {
            AtlasLevel=Mathf.Clamp(data.charts,0,AtlasSheets);
            for(int i=0;i<AtlasLevel;i++){
                var origin=data.chartOrigins!=null && i<data.chartOrigins.Length?data.chartOrigins[i]:AtlasHome;
                chartOrigins[i]=CanChart && origin.x>=AtlasMin.x && origin.y>=AtlasMin.y &&
                    origin.x<=AtlasMax.x && origin.y<=AtlasMax.y?origin:AtlasHome;
            }
            RefreshAtlasOpenings();
            HasAtlasMark=!string.IsNullOrEmpty(data.markName) && data.markName.Length<=32 && Surveyed(data.mapMark);
            AtlasMark=HasAtlasMark?data.mapMark:Vector2.zero;
            AtlasMarkName=HasAtlasMark?data.markName:null;
        }

        internal void AtlasSites(List<AtlasSite> list)
        {
            list.Clear();
            if(!CanChart)return;
            RefreshAtlasOpenings();
            void Add(Vector3 p,AtlasKind kind,string name,string detail,bool lit=false)
            {
                if(Surveyed(new Vector2(p.x,p.z)))list.Add(new AtlasSite(p,kind,name,detail,lit));
            }
            Add(ClearAreaCenter,AtlasKind.Tower,"初始瞭望塔","塔屋 · 床与储物箱",true);
            if(sunbird && !Daybreak)list.Add(new AtlasSite(sunbird.Nest,AtlasKind.Danger,LastLightSunbird.Title,"初始塔西北坡",false));
            foreach(var s in posts)if(s.bed) Add(s.at,AtlasKind.Tower,s.name,
                s.visited?"已通光路 · 床与电台":"可进驻 · 床与电台",s.visited);
            if(valleyWell)Add(valleyWell.position,AtlasKind.Lamp,"拾萤井","冷光 · 缓慢恢复光能",true);
            if(valleyGate)Add(valleyGate.position,AtlasKind.Refuge,"藤影门","循石灯前往泊光小屋");
            foreach (var site in valleySites) if (site != valleyWell && site != valleyGate)
                Add(site.position,AtlasKind.Lamp,"引路石灯","暖光 · 恢复光能",true);
            if(forestTowerBeacon)Add(forestTowerBeacon.transform.position,AtlasKind.Tower,"林间废塔",
                forestTowerBeacon.completed?"已点亮 · 引光":forestBoss && !forestBoss.Defeated?"缠灯兽驻守":"等待点灯",forestTowerBeacon.completed);
            if(lakeBeacon)Add(lakeBeacon.transform.position,AtlasKind.Tower,"湖岸废塔",
                lakeBeacon.completed?"已点亮 · 光盾":lakeGuard && !lakeGuard.Defeated?"沉钟守卫驻守":"等待点灯",lakeBeacon.completed);
            foreach(var h in havens)if(h.fire)Add(h.at,AtlasKind.Refuge,h.name,h.Lit?"归火已燃 · 可休息":"归火未燃",h.Lit);
            if(windowDesk)Add(windowDesk.transform.position,AtlasKind.Letter,"窗下邮桌",windowSolved?"已接通 · 借光返塔":windowRead?"回信已读":"未寄出的回信",windowSolved);
            if(windowClock)Add(windowClock.transform.position,AtlasKind.Letter,"听灯钟",windowSolved?"座钟已修复":CanChime?"可以演奏":"缺少钟舌或曲谱",windowSolved);
            if(forestCache)Add(forestCache.transform.position,forestGuard&&!forestGuard.Defeated?AtlasKind.Danger:AtlasKind.Camp,
                "林路补给地",forestGuard&&!forestGuard.Defeated?"雾灵驻守":forestCache.completed?"已收取":"守卫已退",forestGuard&&forestGuard.Defeated);
            if(forestWard)Add(forestWard.transform.position,AtlasKind.Lamp,"林路结界",forestWard.completed?"结界已解除":"提灯前往",forestWard.completed);
            if(woodlandShedLamp)Add(woodlandShedLamp.position,AtlasKind.Refuge,"林路工具棚","木棚 · 工作灯",true);
            if(pierRepairWest)Add(pierRepairWest.transform.position,AtlasKind.Bridge,"浅湾栈桥",pierDeck&&pierDeck.activeSelf?"栈桥已修复":"栈桥待修",pierDeck&&pierDeck.activeSelf);
            if(shoreAngler)Add(new Vector3(AnglerMist.x,AnglerMist.y,AnglerMist.z),shoreAngler.Defeated?AtlasKind.Camp:AtlasKind.Danger,
                "浅湾游光",shoreAngler.Defeated?"诱灯鱼已退":"诱灯鱼出没",shoreAngler.Defeated);
            if(dewNearby)Add(dewGround,AtlasKind.Star,"林间凝露","提灯靠近 · 每秒恢复 4 光能",true);
            foreach(var unit in driftPool)if(unit && unit.Alive)
                Add(unit.Home,AtlasKind.Danger,unit.Title,unit.Hint+" · 辉光 ×1");
            foreach(var site in patrols)
            {
                // Secret unguarded caches are still found on foot.
                if(!site.chest || site.radius<=0f)continue;
                bool safe=site.Defeated;
                if (site.spirit)
                {
                    bool warm=site.brazier && site.brazier.completed;
                    string note=!safe ? site.spirit.Title+" · "+site.spirit.Hint : warm ? (site.court!=null?WatchService(site):"灯火已归 · 可回能") :
                        !site.claimed ? "雾已散 · 可取物资" : site.brazier ? DuskStep(site) : "已取物资";
                    Add(site.center,warm?(site.court!=null?AtlasKind.Refuge:AtlasKind.Lamp):safe?AtlasKind.Camp:AtlasKind.Danger,site.name,note,safe);
                    continue;
                }
                string state=site.claimed?"物资已收取":safe?"雾已散 · 可取物资":site.tide?"潮汐水母驻守":
                    site.shell?(site==BellCamp?"伏壳兽 · 窃光":"伏壳兽驻守"):site.roaming?"雾灵巡游":"雾灵驻守";
                Add(site.center,safe?AtlasKind.Camp:AtlasKind.Danger,site.name,state,safe);
            }
            foreach(var light in builtLights)
            {
                if(!light.root)continue;
                var recipe=LampRecipes[(int)light.state.item-(int)Supply.CampfireKit];
                Add(light.state.position,AtlasKind.Lamp,recipe.label,"自建 · 驱雾 "+recipe.radius.ToString("0")+" m",true);
            }
            foreach(var w in wicks)if(w.node){
                string note=w.node.completed?"暖灯 · 已点亮":"冷灯 · 可借光";
                if(w.wild){
                    int left=0;
                    foreach(var node in w.stock)if(node && !node.completed)left+=2;
                    note=(w.node.completed?"已点亮":"可点亮")+" · "+(w.timber?"木料":"石料")+" ×"+left;
                }
                Add(w.node.transform.position,AtlasKind.Lamp,w.node.label,note,w.node.completed);
            }
        }

        // A top-down projection of the same ground haze, only lasting openings are mapped for free.
        internal int AtlasOpenings(Vector4[] openings)
        {
            int count=0;
            void Hole(Vector4 center,float strength=0f)
            {
                if(center.w<=.01f || strength>=.999f || count>=openings.Length)return;
                openings[count++]=new Vector4(center.x,center.z,center.w,1f-strength);
            }
            Vector3 home=ClearAreaCenter;
            Hole(new Vector4(home.x,home.y,home.z,12f));
            Hole(GuardMistVolume,forestGuard && forestGuard.Defeated?0:GuardMistStrength);
            Hole(WardMistVolume,WardMistStrength);
            Hole(ForestTowerMistVolume,ForestTowerMistStrength);
            Hole(LakeMistVolume,LakeMistStrength);
            Hole(AnglerMist,shoreAngler && shoreAngler.Defeated?0:AnglerMistStrength);
            Hole(TrailLight);Hole(WoodlandLantern);Hole(WoodlandShedGlow);
            // A hand-held light can push the local fog back, but is not a permanent survey.
            return count;
        }
    }
}
