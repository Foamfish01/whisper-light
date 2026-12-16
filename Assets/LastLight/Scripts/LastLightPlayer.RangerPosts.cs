using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        // Coordinates mark the centre of the support frame. The original room origin is off-centre.
        private sealed class RangerPost
        {
            internal readonly string id,name;
            internal readonly Quaternion rotation;
            internal Vector3 at;
            internal Transform room,spawn;
            internal LastLightObject bed,radio;
            internal Light window;
            internal bool visited;
            internal RangerPost(string id,string name,float x,float z,float yaw)
            {
                this.id="range."+id; this.name=name; at=new Vector3(x,0,z); rotation=Quaternion.Euler(0,yaw,0);
            }
        }
        private readonly RangerPost[] posts={
            new RangerPost("west","西岭瞭望塔",935,1640,75),
            new RangerPost("south","南岬瞭望塔",1230,1075,180),
            new RangerPost("east","东川瞭望塔",1870,1565,240),
            new RangerPost("pine","北松瞭望塔",1790,1955,315),
            new RangerPost("dew","白露瞭望塔",1150,2005,0),
            new RangerPost("sky","云顶瞭望塔",775,2035,120)
        };

        private void InstallPosts()
        {
            if(!patrolRoot || !homeBed)return;
            InstallMills();
            var model=Resources.Load<GameObject>("RangeHouse");
            if(!model)return;
            foreach(var s in posts)
            {
                s.at=ForestGround(patrolTerrain,s.at);
                var offset=s.rotation*new Vector3(-3.12f,15.52f,-.73f);
                // Embed the footings slightly below the lowest corner without burying the entrance.
                float floor=s.at.y;
                for(int i=0;i<12;i++)
                {
                    var edge=s.at+Quaternion.Euler(0,i*30,0)*Vector3.forward*6f;
                    floor=Mathf.Min(floor,ForestGround(patrolTerrain,edge).y);
                }
                offset.y-=Mathf.Min(.56f,s.at.y-floor);
                s.room=Instantiate(model,s.at+offset,s.rotation,patrolRoot).transform;
                s.room.name=s.name;
                s.spawn=s.room.Find("Bedside respawn");
                s.bed=s.room.Find("SM_SingleBed_11").gameObject.AddComponent<LastLightObject>();
                s.bed.kind=ObjectKind.Bed;
                s.bed.label=s.name;
                s.radio=s.room.Find("SM_Radio_01_234").gameObject.AddComponent<LastLightObject>();
                s.radio.kind=ObjectKind.PatrolRadio;
                s.radio.label="巡灯电台";
                var before=s.room.Find("SM_CardboardBox_A4 (1)");
                if(before)before.gameObject.SetActive(false);
                var box=PlaceCrate(s.room,"巡灯物资箱",new Vector3(4.51f,-.05f,.48f));
                box.transform.localRotation=Quaternion.Euler(0,180,0);
                var chest=box.AddComponent<LastLightObject>();
                chest.kind=ObjectKind.Storage;
                chest.label="塔屋储物箱";
                chest.SetStorage(towerStorage);
                s.window=AddTowerLight(s.room,s.spawn.position+Vector3.up*1.65f,new Color(1f,.63f,.31f),8f);
                s.window.intensity=1.52f;
                s.window.shadows=LightShadows.None;
                s.window.enabled=true;
                s.room.gameObject.SetActive(false);
            }
        }

        private readonly List<PatrolSite> mills=new List<PatrolSite>();
        private void InstallMills()
        {
            foreach(var site in patrols)
            {
                var c=site.mill;
                if(c==null || !site.chest)continue;
                if(site.lodge==0)
                {
                    var hut=Resources.Load<GameObject>("LastLightRoutes/WoodenShack/model");
                    c.shell=Instantiate(hut,patrolRoot).transform;
                    c.shell.rotation=Quaternion.LookRotation(c.forward);
                    c.shell.localScale=Vector3.one*.92f;
                    var b=PropBounds(c.shell.GetComponentsInChildren<Renderer>());
                    c.shell.position+=c.floor-new Vector3(b.center.x,b.min.y+.22f,b.center.z);
                    foreach(var f in c.shell.GetComponentsInChildren<MeshFilter>())
                        if(f.sharedMesh && !f.GetComponent<Collider>()) f.gameObject.AddComponent<MeshCollider>().sharedMesh=f.sharedMesh;
                }
                else
                {
                    int index=site.lodge==1?0:site.lodge;
                    var reference=watchSites.Find(s=>s.court.index==index);
                    if(reference==null)continue;
                    c.shell=new GameObject(site.name).transform;
                    c.shell.SetParent(patrolRoot,false);
                    c.shell.SetPositionAndRotation(c.floor,Quaternion.LookRotation(c.forward)*Quaternion.Euler(0,c.yaw,0));
                    c.shell.localScale=Vector3.one*c.height;
                    var instances=new Dictionary<Material,Material>();
                    foreach(Transform part in reference.court.shell)
                    {
                        if(part==reference.court.pool.transform)continue;
                        var copy=Instantiate(part,c.shell,false);
                        foreach(var r in copy.GetComponentsInChildren<Renderer>(true)){
                            // Do not inherit light changes at a distant quest building.
                            var original=r.sharedMaterial;
                            if(!original)continue;
                            if(!instances.TryGetValue(original,out var m))
                            {
                                m=new Material(original);
                                m.SetColor("_EmissionColor",new Color(.14f,.18f,.22f));
                                instances.Add(original,m);
                                c.materials.Add(m);
                            }
                            r.sharedMaterial=m;
                        }
                    }
                }
                c.shell.name=site.name;
                c.shell.gameObject.SetActive(false);
                c.flame=site.brazier.beacon.GetComponent<LastLightTowerFlame>();
                mills.Add(site);
            }
        }
        private void TickMills(Vector3 here)
        {
            foreach(var s in mills){
                var c=s.mill;
                float sq=(here-s.center).sqrMagnitude;
                bool on=sq<(c.shell.gameObject.activeSelf?136*136:120*120);
                if(on!=c.shell.gameObject.activeSelf)c.shell.gameObject.SetActive(on);
                bool fire=s.brazier.completed && sq<48*48;
                if(c.flame.enabled!=fire)c.flame.enabled=fire;
                if(s.brazier.beacon.enabled!=fire)s.brazier.beacon.enabled=fire;
            }
        }
        private void WarmMill(PatrolSite site,bool restored)
        {
            if(site.mill==null || !site.mill.shell)return;
            var c=site.mill;
            foreach(var mat in c.materials)mat.SetColor("_EmissionColor",new Color(.49f,.32f,.15f));
            if(!restored)SendLetterGlow(site.brazier.beacon.transform.position,c.floor+Vector3.up*3f);
        }

        private void TickPosts()
        {
            var here=transform.position;
            TickMills(here);
            foreach(var s in posts)
            {
                if(!s.room)continue;
                float range=(here-s.at).sqrMagnitude;
                bool show=range<(s.room.gameObject.activeSelf ? 208*208 : 182*182);
                if(show!=s.room.gameObject.activeSelf)s.room.gameObject.SetActive(show);
                if(!show)continue;
                s.window.enabled=range<87*87;
                if(!s.visited && (here-s.spawn.position).sqrMagnitude<6*6 && Mathf.Abs(here.y-s.spawn.position.y)<2.6f)
                    ReachPost(s);
            }
        }
        private void ReachPost(RangerPost s)
        {
            if(s.visited)return;
            s.visited=true;
            RebuildLightMap();
            LastLightSfx.PlayAt("glade_note1",s.spawn.position,.45f);
            LastLightSfx.PlayAfter("prism_link",.24f,.38f,s.spawn.position);
            RequestProgressSave();
        }
        private Transform NearbyRadio()
        {
            var best=patrolRadio.transform;
            float distance=(transform.position-best.position).sqrMagnitude;
            foreach(var s in posts)if(s.radio && (s.visited || (s.at-transform.position).sqrMagnitude<65*65))
            {
                float d=(s.radio.transform.position-transform.position).sqrMagnitude;
                if(d<distance){distance=d;best=s.radio.transform;}
            }
            return best;
        }
    }
}
