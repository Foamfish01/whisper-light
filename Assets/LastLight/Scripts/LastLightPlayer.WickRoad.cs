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
            internal Wick(string key,float x,float z) { id=key; at=new Vector3(x,0,z); }
        }
        private readonly Wick[] wicks = {
            new Wick("west1",1280,1684), new Wick("west2",1246,1708), new Wick("west3",1223,1731),
            new Wick("hill1",1207,1788), new Wick("hill2",1194,1823), new Wick("hill3",1208,1886),
            new Wick("hill4",1176,1920),
            new Wick("south1",1128,1670), new Wick("south2",1104,1602), new Wick("south3",1092,1534),
            new Wick("south4",1092,1466), new Wick("south5",1158,1410), new Wick("south6",1226,1390),
            new Wick("south7",1294,1386), new Wick("south8",1362,1386), new Wick("south9",1396,1392)
        };
        private int warmWicks;
        private Material wickCold, wickWarm;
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
                node.kind=ObjectKind.Wick; node.label="渡光灯";
                var lamp=AddTowerLight(model.transform,model.GetComponent<Collider>().bounds.center,
                    new Color(.27f,.77f,1f),6f,3f);
                node.beacon=lamp;
                lamp.intensity=1.12f;
                lamp.enabled=true;
                fieldProps.AddRange(baseProp.GetComponentsInChildren<Renderer>());
                AddFieldNode("road."+w.id,ground+Vector3.right*3.1f,w.id[w.id.Length-1]%2!=0,0);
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
            lamp.color=new Color(1f,.64f,.28f);
            lamp.range=8f; lamp.intensity=1.76f;
            rechargeLamps.RemoveAll(s=>s.lamp==lamp);
            RegisterLamp(lamp,7f);
            foreach(var r in node.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial=wickWarm;
            if (restored) return;
            DrawLanternBolt(viewMotion.position,viewMotion.forward,lamp.transform.position,Vector3.up,false,true,true);
            LastLightSfx.PlayAt("prism_link",lamp.transform.position,.6f);
            LastLightSfx.PlayAfter("prism_ember",.14f,.41f,lamp.transform.position);
            RebuildLightMap();
            RequestProgressSave();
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
            int start=stop==0?0:stop==1?3:7, end=stop==0?3:stop==1?7:wicks.Length;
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