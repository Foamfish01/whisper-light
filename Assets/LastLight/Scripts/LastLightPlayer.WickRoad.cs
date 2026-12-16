using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private sealed class Wick
        {
            internal string id;
            internal Vector3 at;
            internal LastLightObject node;
            internal float transferAt;
            internal readonly bool wild;
            internal readonly bool timber;
            internal readonly System.Collections.Generic.List<LastLightObject> stock=new System.Collections.Generic.List<LastLightObject>(5);
            internal string Cargo => timber?"伐木场":"采石场";
            internal Vector3 from;
            internal MeshRenderer[] glass;
            internal MaterialPropertyBlock tint;
            internal Wick(string key,float x,float z) { id=key; at=new Vector3(x,0,z); wild=key.StartsWith("wild-",System.StringComparison.Ordinal); timber=key[key.Length-1]%2==0; }
        }
        private readonly Wick[] wicks = {
            new Wick("west1",1280,1684), new Wick("west2",1246,1708), new Wick("west3",1223,1731),
            new Wick("hill1",1207,1788), new Wick("hill2",1194,1823), new Wick("hill3",1208,1886),
            new Wick("hill4",1176,1920),
            new Wick("south1",1128,1670), new Wick("south2",1104,1602), new Wick("south3",1092,1534),
            new Wick("south4",1092,1466), new Wick("south5",1158,1410), new Wick("south6",1226,1390),
            new Wick("south7",1294,1386), new Wick("south8",1362,1386), new Wick("south9",1396,1392),
            new Wick("wild-0",1285,1785),
            new Wick("wild-1",1475,1620),
            new Wick("wild-2",1495,1560),
            new Wick("wild-3",1420,1510),
            new Wick("wild-4",1415,1415),
            new Wick("wild-5",1165,1720),
            new Wick("wild-6",1170,1795),
            new Wick("wild-7",1230,1870),
            new Wick("wild-8",1255,1955),
            new Wick("wild-9",1660,1820),
            new Wick("wild-10",975,1735),
            new Wick("wild-11",955,1665),
            new Wick("wild-12",890,1650),
            new Wick("wild-13",1380,1355),
            new Wick("wild-14",1320,1375),
            new Wick("wild-15",1220,1180),
            new Wick("wild-16",1170,1380),
            new Wick("wild-17",1795,1630),
            new Wick("wild-18",1880,1685),
            new Wick("wild-19",1830,1775),
            new Wick("wild-20",1670,1905),
            new Wick("wild-21",1000,1910),
            new Wick("wild-22",935,1870),
            new Wick("wild-23",795,2015),
            new Wick("wild-24",1135,2100),
            new Wick("wild-25",1595,2050),
            new Wick("wild-26",1635,1965),
            new Wick("wild-27",1695,2085),
            new Wick("wild-28",1295,1905),
            new Wick("wild-29",810,1480),
            new Wick("wild-30",1880,2010),
            new Wick("wild-31",2010,1680),
            new Wick("wild-32",1405,1065),
            new Wick("wild-33",915,1210),
            new Wick("wild-34",1785,1665),
            new Wick("wild-35",1363,1753),
            new Wick("wild-36",1295,1748),
            new Wick("wild-37",1315,1634),
            new Wick("wild-38",1520,1585),
            new Wick("wild-39",1283,1662),
        };
        private int warmWicks;
        private Material wickCold, wickWarm;
        private const float WickSeconds=1.35f;
        private Wick transferring;
        internal Vector4 WickReveal { get; private set; }
        private static readonly Color WickGold = new Color(1f,.64f,.28f);
        private void InstallWickRoad()
        {
            foreach (var w in wicks)
            {
                Vector3 ground=default;
                bool placed=false;
                for(int j=0;j<25;j++)
                {
                    Vector3 pos=w.at+Quaternion.Euler(0,137.5f*j,0)*Vector3.forward*(.58f*j);
                    if (!Walkable(patrolTerrain,pos,out ground) || ground.y<63.4f) continue;
                    placed=true;break;
                }
                if (!placed) continue;
                var baseProp=PlaceProp(patrolRoot,"岸灯木桶",patrolRoot.InverseTransformPoint(ground-Vector3.up*.05f),
                    "LastLightRoutes/Barrel/",new Vector2(.75f,1.12f),ref barrelMat);
                var bounds=baseProp.GetComponent<BoxCollider>().bounds;
                var model=PlaceProp(baseProp.transform,"渡光灯",baseProp.transform.InverseTransformPoint(
                    new Vector3(bounds.center.x,bounds.max.y,bounds.center.z)),
                    "LastLightEquipment/lantern/",new Vector2(.48f,.6f),ref wickCold);
                if (!wickWarm)
                {
                    wickCold.SetTexture("_EmissionMap",Resources.Load<Texture2D>("LastLightEquipment/lantern/glass-emission"));
                    wickCold.SetColor("_EmissionColor",new Color(.24f,.76f,1f)*2.4f);
                    wickCold.EnableKeyword("_EMISSION");
                    wickWarm=new Material(wickCold);
                    wickWarm.SetColor("_EmissionColor",new Color(1,.55f,.17f)*2.6f);
                }
                var node=w.node=model.AddComponent<LastLightObject>();
                node.kind=ObjectKind.Wick; node.label=w.wild?w.Cargo+" · 无主灯":"渡光灯";
                var lamp=AddTowerLight(model.transform,model.GetComponent<Collider>().bounds.center,
                    new Color(.27f,.77f,1f),6f,3f);
                node.beacon=lamp;
                lamp.intensity=1.12f;
                lamp.enabled=true;
                fieldProps.AddRange(baseProp.GetComponentsInChildren<Renderer>());
                if(w.wild){PlaceStock(w,ground);continue;}
                AddFieldNode("road."+w.id,ground+Vector3.right*3.1f,w.id[w.id.Length-1]%2!=0,0);
            }
        }

        private void PlaceStock(Wick w,Vector3 ground)
        {
            var face=Quaternion.Euler(0,Mathf.Repeat(ground.x*11+ground.z*7,360),0);
            bool wood=w.timber;
            ref Material skin=ref (wood?ref fallenWood:ref looseStone);
            // Half-rings around a clear approach. Each boulder or windfall has its own depletion state.
            for(int k=0;k<5;k++)
            {
                for(int pass=0;pass<10;pass++)
                {
                    float angle=(k-2)*43f+pass*101f;
                    float reach=(k%2==0?3.05f:4.02f)+pass*.31f;
                    var at=ground+face*Quaternion.Euler(0,angle,0)*Vector3.forward*reach;
                    if(!Walkable(patrolTerrain,at,out var floor)||floor.y<64.1f||Mathf.Abs(floor.y-ground.y)>1.6f)continue;
                    bool overlap=false;
                    foreach(var found in w.stock)
                        if((floor-found.transform.position).sqrMagnitude<(wood?5f:3.1f)){overlap=true;break;}
                    if(overlap || Physics.CheckSphere(floor+Vector3.up, .84f,~0,QueryTriggerInteraction.Ignore))continue;
                    float diameter=wood ? 2.04f+.18f*(k%3) : k==2?2.48f:1.38f+.22f*(k%3);
                    var place=PlaceProp(patrolRoot,wood?"堆场原木":"石场矿岩",patrolRoot.InverseTransformPoint(floor),
                        wood?"LastLightGathering/FallenWood/":"LastLightGathering/LooseStone/",
                        new Vector2(diameter,wood?1.05f:diameter*.82f),ref skin);
                    if(!place)break;
                    var local=floor-patrolTerrain.transform.position;
                    var map=patrolTerrain.terrainData;
                    var normal=map.GetInterpolatedNormal(local.x/map.size.x,local.z/map.size.z);
                    place.transform.rotation=Quaternion.FromToRotation(Vector3.up,normal)*face*Quaternion.Euler(0,wood?angle+5:angle*7,0);
                    place.transform.position-=normal*(wood?.07f:.17f);
                    var node=place.AddComponent<LastLightObject>();
                    node.label=place.name;
                    node.kind=wood?ObjectKind.HarvestWood:ObjectKind.HarvestStone;
                    node.ProgressId="stock."+w.id+"."+k;
                    w.stock.Add(node);
                    fieldProps.AddRange(place.GetComponentsInChildren<Renderer>());
                    break;
                }
            }
        }

        internal bool WarmWick(LastLightObject node)
        {
            if (!node || node.completed) return false;
            if (!HoldingLantern && !guideLightLearned) { SetProgressNotice("提灯靠近渡光灯");return false; }
            if (LightEnergy<12f) { SetProgressNotice("在冷灯旁恢复光能"); return false; }
            if (!Inventory.TryAdd(Supply.GlowShard,1)) {SetProgressNotice("背包已满");return false;}
            SpendLanternEnergy(12f);
            Kindle(node,false);
            return true;
        }

        private void Kindle(LastLightObject node,bool restored)
        {
            if (node.completed) return;
            node.completed = true;
            warmWicks++;
            var lamp=node.beacon;
            if (restored)
            {
                FinishWick(node);
                return;
            }
            // Commit payment once. Only the spreading light waits for the animation.
            if (transferring!=null) CompleteTransferLight();
            transferring=System.Array.Find(wicks,w=>w.node==node);
            if (transferring==null) { FinishWick(node); RebuildLightMap(); return; }
            transferring.glass=node.GetComponentsInChildren<MeshRenderer>(true);
            transferring.tint=new MaterialPropertyBlock();
            transferring.from=Inventory.MainHand==Supply.Lantern ? heldItem.LightPosition :
                Inventory.Offhand==Supply.Lantern ? offhandItem.LightPosition :
                    viewMotion.position+viewMotion.forward*.68f-Vector3.up*.24f;
            transferring.transferAt=Time.time;
            LastLightSfx.PlayAt("prism_link",lamp.transform.position,.52f);
            LastLightSfx.PlayAfter("prism_ember",.41f,.44f,lamp.transform.position);
            RequestProgressSave();
        }

        private void FinishWick(LastLightObject node)
        {
            var lamp=node.beacon;
            lamp.color=WickGold;
            lamp.range=8f;
            lamp.intensity=1.76f;
            rechargeLamps.RemoveAll(s=>s.lamp==lamp);
            RegisterLamp(lamp,7f);
            foreach(var r in node.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.SetPropertyBlock(null);
                r.sharedMaterial=wickWarm;
            }
        }

        private void CompleteTransferLight()
        {
            FinishWick(transferring.node);
            transferring.glass=null;
            transferring.tint=null;
            transferring=null;
            WickReveal=Vector4.zero;
            RebuildLightMap();
        }

        private void TickWick(float now)
        {
            var w=transferring;
            if (w==null) return;
            float t=(now-w.transferAt)/WickSeconds;
            if (t>=1f) { CompleteTransferLight(); return; }
            var lamp=w.node.beacon;
            float warm=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,.87f,t));
            float pulse=Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.22f,.85f,t));
            var tint=Color.Lerp(new Color(.27f,.77f,1f),WickGold,warm);
            lamp.color=Color.Lerp(tint,new Color(1f,.94f,.79f),pulse*.56f);
            lamp.range=Mathf.Lerp(6,8,warm)+pulse*.8f;
            lamp.intensity=Mathf.Lerp(1.12f,1.76f,warm)+pulse*.75f;
            Color glass=Color.Lerp(wickCold.GetColor("_EmissionColor"),wickWarm.GetColor("_EmissionColor"),warm);
            w.tint.SetColor("_EmissionColor",glass+new Color(1f,.83f,.5f)*pulse*1.65f);
            foreach(var r in w.glass) if(r) r.SetPropertyBlock(w.tint);
            Vector3 p=lamp.transform.position;
            WickReveal=new Vector4(p.x,p.y,p.z,13f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.26f,1f,t)));
        }

        private void DrawWick(LastLightPrism fx)
        {
            if (transferring==null) return;
            float age=Time.time-transferring.transferAt;
            var lamp=transferring.node.beacon;
            if (age<.42f)fx.PostFlight(transferring.from,lamp.transform.position,age/.42f,false);
            if (age>.32f)fx.PostChord(lamp.transform.position,lamp.color,Mathf.Clamp01((age-.32f)/1.03f),false);
        }

        private bool GuideHomes(out (string completed,string destination,Transform target,string landmark) guide)
        {
            guide=default;
            if(!homeBed || LitHomes==havens.Length)return false;
            int stop=!havens[0].Lit?0:!havens[1].Lit?1:2;
            var h=havens[stop];
            if(!h.fire)return false;
            string title=$"循光安家  {LitHomes}/3";
            float dist=(h.at-transform.position).sqrMagnitude;
            var local=h.cache.completed?h.fire:h.cache;
            if(dist<22f*22f)
            {
                guide=(title,h.cache.completed?"点亮院前归火":"取走守灯人的灯材",local.transform,h.name);
                return true;
            }
            int start=stop==0?0:stop==1?3:7, end=stop==0?3:stop==1?7:16;
            bool viaWest=stop!=0 && (havens[0].at-transform.position).sqrMagnitude>85f*85f
                && transform.position.x>1215 && transform.position.z>1510 && transform.position.z<1800;
            if(viaWest && (transform.position-ClearAreaCenter).sqrMagnitude<100f)
            {
                guide=(title,"从床边传送至泊光小屋",towerBedMarker,"泊光小屋");return true;
            }
            if (viaWest){start=0;end=3;}
            float best=float.MaxValue;
            int nearest=-1;
            for(int i=start;i<end;i++)
            {
                if(!wicks[i].node) continue;
                float d=(transform.position-wicks[i].node.transform.position).sqrMagnitude;
                if (d<best){nearest=i;best=d;}
            }
            if (nearest>=0)
            {
                int i=nearest;
                if (wicks[i].node.completed || i+1<end && wicks[i+1].node &&
                    Vector3.Dot(transform.position-wicks[i].node.transform.position,
                        (wicks[i+1].node.transform.position-wicks[i].node.transform.position).normalized)>8f)i++;
                while(i<end && (!wicks[i].node || wicks[i].node.completed))i++;
                if(i<end && wicks[i].node)
                {
                    var node=wicks[i].node;
                    guide=(title,(node.transform.position-transform.position).sqrMagnitude<11f*11f?"点亮渡光灯":"循灯前往"+h.name,node.transform,"渡光灯");
                    return true;
                }
            }
            guide=(title,"前往"+h.name,local.transform,h.name);
            return true;
        }
    }
}