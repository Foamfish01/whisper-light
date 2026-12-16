using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private sealed class Haven
        {
            internal string id, name;
            internal Vector3 at;
            internal LastLightObject seat, fire, cache;
            internal LastLightTowerFlame flame;
            internal Haven(string key,string title,float x,float z)
            { id=key; name=title; at=new Vector3(x,0,z); }
            internal bool Lit => fire && fire.completed;
        }
        private readonly Haven[] havens = {
            new Haven("reed","泊光小屋",1212,1754),
            new Haven("ridge","拾星山舍",1164,1946),
            new Haven("salt","映潮驿",1406,1442)
        };
        private Material benchMat, tableMat, bucketMat, barrelMat;
        private LastLightObject homeBed, boundLight;
        private readonly List<LastLightObject> destinations = new List<LastLightObject>(68);
        private int LitHomes
        {
            get { int n=0; foreach(var h in havens) if(h.Lit) n++; return n; }
        }

        private void InstallHavens()
        {
            if (!patrolRoot || !towerBedMarker) return;
            homeBed = towerBedMarker.GetComponent<LastLightObject>();
            if (!homeBed) return;
            var prefab = Resources.Load<GameObject>("LastLightRoutes/WoodenShack/model");
            foreach (var h in havens)
            {
                var root = new GameObject(h.name).transform;
                root.SetParent(patrolRoot,false);
                h.at = ForestGround(patrolTerrain,h.at);
                root.position = h.at;
                root.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(ClearAreaCenter-h.at,Vector3.up));
                if (prefab)
                {
                    var model = Instantiate(prefab,root);
                    model.transform.localRotation = Quaternion.identity;
                    model.transform.localScale = Vector3.one*1.02f;
                    var b = PropBounds(model.GetComponentsInChildren<Renderer>());
                    model.transform.position += h.at-root.forward*1.48f-new Vector3(b.center.x,b.min.y+.24f,b.center.z);
                    foreach (var m in model.GetComponentsInChildren<MeshFilter>())
                        m.gameObject.AddComponent<MeshCollider>().sharedMesh=m.sharedMesh;
                }
                GameObject Furnish(string label, string path, float x, float z, float width, float height, ref Material mat)
                {
                    var ground = ForestGround(patrolTerrain,root.TransformPoint(x,0,z));
                    ground.y -= .045f;
                    var prop=PlaceProp(root,label,root.InverseTransformPoint(ground),path,new Vector2(width,height),ref mat, singleCrate: path == StorageAsset);
                    if (prop) fieldProps.AddRange(prop.GetComponentsInChildren<Renderer>());
                    return prop;
                }
                LastLightObject Mark(GameObject obj,ObjectKind kind,string label)
                {
                    var node=obj.AddComponent<LastLightObject>();node.kind=kind;node.label=label;
                    return node;
                }
                var bench=Furnish("守灯人长椅","LastLightRoutes/Bench/",-1.85f,3.65f,1.78f,1f,ref benchMat);
                bench.transform.localRotation=Quaternion.Euler(0,55,0);
                h.seat=Mark(bench,ObjectKind.HavenSeat,h.name);
                var bowl=Furnish("归火盆",ForestTowerAsset+"IronBrazier/",.15f,5.05f,1.18f,.86f,ref towerLampMaterial);
                h.fire=Mark(bowl,ObjectKind.HavenFire,h.name+" · 归火");
                h.fire.beacon=AddTowerLight(bowl.transform,BrazierFirePosition(bowl),new Color(1,.65f,.24f),12,11,8);
                h.flame=h.fire.beacon.gameObject.AddComponent<LastLightTowerFlame>();
                h.flame.Initialize(h.fire.beacon,1.58f);
                var box=Furnish("守灯人行粮",StorageAsset,1.9f,4.36f,.92f,.72f,ref crateMaterial);
                h.cache=Mark(box,ObjectKind.HavenCache,"守灯人补给");
                Furnish("水桶","LastLightRoutes/Bucket/",2.72f,4.05f,.42f,.52f,ref bucketMat);
                var table=Furnish("木桌","LastLightRoutes/Table/",1.68f,3.02f,1.25f,.88f,ref tableMat);
                var tabletop=table.GetComponent<BoxCollider>().bounds;
                Vector3 wick=tabletop.center;
                wick.y=tabletop.max.y+.012f;
                var deskLamp=PlaceProp(table.transform,"守灯人桌灯",table.transform.InverseTransformPoint(wick),
                    "LastLightEquipment/lantern/",new Vector2(.36f,.46f),ref builtHangingMaterial);
                if (deskLamp && builtHangingMaterial)
                {
                    builtHangingMaterial.SetTexture("_EmissionMap",Resources.Load<Texture2D>("LastLightEquipment/lantern/glass-emission"));
                    builtHangingMaterial.SetColor("_EmissionColor",new Color(1,.67f,.32f)*1.9f);
                    builtHangingMaterial.EnableKeyword("_EMISSION");
                    var lamp=AddTowerLight(deskLamp.transform,deskLamp.GetComponent<Collider>().bounds.center,
                        new Color(1,.62f,.29f),5f,6f);
                    lamp.intensity=1.15f;
                    lamp.enabled=true;
                    fieldProps.AddRange(deskLamp.GetComponentsInChildren<Renderer>());
                }
                PlaceHavenLetter(h,table);
                Furnish("储水桶","LastLightRoutes/Barrel/",-2.9f,2.8f,.85f,1.1f,ref barrelMat);
                for (int i=0;i<4;i++)
                    AddFieldNode("haven."+h.id+i,root.TransformPoint(i%2==0?-7f:7f,0,i<2?4f:-4f),i%2==0,i);
            }
            InstallWickRoad();
            RefreshFieldProps();
        }

        private void IgniteHaven(Haven h,bool restored)
        {
            h.fire.completed=true;
            h.fire.RepeatableHalo=true;
            h.flame.Ignite(restored);
            if (!restored) { RebuildLightMap(); RequestProgressSave(); }
        }

        internal bool UseHaven(LastLightObject source)
        {
            foreach (var h in havens)
            {
                if (source==h.cache && !source.completed)
                {
                    if (!Inventory.TryAddPatrolReward(2,1,1,Supply.Empty)) { SetProgressNotice("背包空间不足"); return false; }
                    source.completed=true;
                    LastLightSfx.PlayAt("chest_open",source.transform.position,.67f);
                    LastLightSfx.PlayAt("pickup",source.transform.position,.62f);
                    SetProgressNotice("木 2 · 石 1 · 辉光 1");
                    RequestProgressSave();
                    return true;
                }
                if (source==h.fire && !h.Lit)
                {
                    if (!Inventory.TrySpend(2,1,1)) { SetProgressNotice("归火需要木 2 · 石 1 · 辉光 1"); return false; }
                    IgniteHaven(h,false);
                    return true;
                }
                if (source!=h.fire && source!=h.seat) continue;
                if (h.Lit) return OpenLightRoutes(h.seat);
                RestAtBed();
                LastLightSfx.Play("prism_ember",.39f);
                SetProgressNotice("已休整 · 点亮归火可在此重生");
                return true;
            }
            return false;
        }

        internal bool OpenLightRoutes(LastLightObject source)
        {
            if (!source || !homeBed) return false;
            destinations.Clear();
            if (source!=homeBed) destinations.Add(homeBed);
            foreach(var s in posts)if(s.bed)
            {
                if(s.bed==source)ReachPost(s);
                else if(s.visited)destinations.Add(s.bed);
            }
            foreach(var s in watchSites)if(s.brazier.completed && s.brazier!=source)destinations.Add(s.brazier);
            foreach (var h in havens) if(h.Lit && h.seat!=source) destinations.Add(h.seat);
            foreach (var lamp in builtLights)
                if (lamp.state.item==Supply.BeaconKit && lamp.root && lamp.root!=source.gameObject)
                    destinations.Add(lamp.root.GetComponent<LastLightObject>());
            ui.OpenRoutes(source,destinations);
            return true;
        }

        private bool FindLightLanding(LastLightObject source,out Vector3 position,out Quaternion facing)
        {
            position=respawnPoint.position;
            facing=respawnPoint.rotation;
            if (!source) return false;
            if (source==homeBed) return Fits(position);
            if(source.kind==ObjectKind.Bed)foreach(var s in posts)
            {
                if(s.bed!=source || !s.visited)continue;
                if(!s.room.gameObject.activeSelf){s.room.gameObject.SetActive(true);Physics.SyncTransforms();}
                position=s.spawn.position;
                facing=s.spawn.rotation;
                return Fits(position);
            }
            if(source.kind==ObjectKind.PatrolBrazier)
            {
                var court=FindPatrol(source);
                if(court?.court==null || !source.completed || !TryArrival(court,out position))return false;
                facing=Quaternion.LookRotation(-court.court.forward);
                return true;
            }
            var anchor=source.transform.position;
            float radius=2.15f;
            if (source==forestTowerBeacon || source==lakeBeacon)
            {
                // The interaction target is the whole stone keep, not a lamp at ground level.
                var keep=source.GetComponent<MeshCollider>();
                if (!keep || !source.completed || !patrolTerrain) return false;
                var b=keep.bounds;
                anchor=ForestGround(patrolTerrain,b.center);
                radius=Mathf.Max(b.extents.x,b.extents.z)+1.65f;
            }
            for(int i=0;i<36;i++)
            {
                var point=anchor+Quaternion.Euler(0,i*30f,0)*Vector3.forward*(radius+i/12*.95f);
                if(!Walkable(patrolTerrain,point,out var at) || Mathf.Abs(at.y-anchor.y)>1.35f) continue;
                at.y+=.09f;
                if (!Fits(at) || Physics.CheckCapsule(at+Vector3.up*.41f,at+Vector3.up*1.57f,.32f,~0,QueryTriggerInteraction.Ignore)) continue;
                if(Physics.Linecast(at+Vector3.up*1.55f,anchor+Vector3.up*1.15f,out var wall,~0,QueryTriggerInteraction.Ignore)
                    && !wall.transform.IsChildOf(source.transform)) continue;
                position=at;
                facing=Quaternion.LookRotation(Vector3.ProjectOnPlane(anchor-at,Vector3.up));
                return true;
            }
            return false;
        }

        internal bool BindLight(LastLightObject point)
        {
            if (point==homeBed) { UseTowerBed(); return true; }
            if (!FindLightLanding(point,out _,out _)) return false;
            boundLight=point;
            if(point.kind==ObjectKind.Bed)RefreshGathering();
            RestAtBed();
            RequestProgressSave();
            LastLightSfx.Play("prism_link",.56f);
            SetProgressNotice("重生点 · "+point.label);
            return true;
        }
        internal bool IsBound(LastLightObject point) => boundLight ? point==boundLight : point==homeBed;
        internal bool TravelLight(LastLightObject point)
        {
            if (!point || !destinations.Contains(point) || !FindLightLanding(point,out var at,out var facing)) return false;
            ResetFlight();
            CancelLanternCharge();
            controller.enabled=false;
            transform.SetPositionAndRotation(at,facing);
            verticalSpeed=landingWeight=stepAmplitude=0;
            trackingFall=jumpCanClimb=climbing=plunging=plungeLanded=false;
            UpdateCrouch(false,1f);
            controller.enabled=true;
            crossedAt=Time.time;
            nextDamageAt=Time.time+.9f;
            nextPatrolCheck=nextVisibility=nextEcologyRefresh=0;
            TickWatchfires();
            LastLightSfx.Play("prism_cross",.62f);
            return true;
        }

        private string BoundKey()
        {
            if (!boundLight) return "";
            foreach(var s in posts)if(boundLight==s.bed)return s.id;
            foreach(var s in watchSites)if(s.brazier==boundLight)return s.id;
            foreach(var h in havens) if(h.seat==boundLight) return h.id;
            return "";
        }
        private void RestoreBinding(string key)
        {
            boundLight=null;
            foreach(var s in posts)if(key==s.id && s.visited)boundLight=s.bed;
            foreach(var s in watchSites)if(s.brazier.completed && s.id==key)boundLight=s.brazier;
            foreach(var h in havens) if(h.Lit && h.id==key) boundLight=h.seat;
            foreach(var lamp in builtLights)
                if(lamp.state.item==Supply.BeaconKit && lamp.state.bound)
                    boundLight=lamp.root.GetComponent<LastLightObject>();
        }
    }
}