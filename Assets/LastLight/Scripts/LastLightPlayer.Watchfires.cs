using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        // The building, boss, treasure, fire and travel destination share one durable patrol ID.
        private sealed class WatchCourt
        {
            internal readonly int index,parts;
            internal readonly string key,title,hint;
            internal readonly float height,offset,yaw;
            internal Vector3 floor,forward;
            internal Transform shell;
            internal LastLightObject desk;
            internal Light pool, deskGlow;
            internal LastLightTowerFlame flame;
            internal float ignited=-100;
            internal bool nearby;
            internal readonly List<Material> materials=new List<Material>(7);
            internal WatchCourt(int index,string key,float height,float offset,float yaw,int parts,string title,string hint)
            {
                this.index=index;this.key=key;this.height=height;this.offset=offset;
                this.yaw=yaw;this.parts=parts;this.title=title;this.hint=hint;
            }
        }
        private readonly List<PatrolSite> watchSites=new List<PatrolSite>(6);
        private static readonly Color WatchGold=new Color(1f,.72f,.44f);
        private static readonly Color WatchBlue=new Color(.27f,.65f,1f);

        private bool LocateCourt(PatrolSite site,TreeInstance[] grove,out Vector3 origin,out Vector3 approach)
        {
            var c=site.court;
            origin=approach=default;
            Vector3 home=Vector3.ProjectOnPlane(ClearAreaCenter-site.preferred,Vector3.up).normalized;
            // Surveyed on the playable side of the waterline. Keep the chest and landing outside the facade.
            var trees=new List<Vector3>();
            var size=patrolTerrain.terrainData.size;
            var basePoint=patrolTerrain.transform.position;
            foreach(var tree in grove)
            {
                Vector3 delta=basePoint+Vector3.Scale(tree.position,size)-site.preferred;
                delta.y=0;
                if(delta.sqrMagnitude<32*32)trees.Add(delta);
            }
            // Exclude trunks even if Unity has not enabled their terrain colliders yet.
            for(int pass=0;pass<2;pass++)
            for(int k=0;k<24;k++)
            {
                var face=Quaternion.Euler(0,(k%2==0?1:-1)*((k+1)/2)*15f,0)*home;
                Vector3 side=Vector3.Cross(Vector3.up,face);
                bool blocked=false;
                foreach(var t in trees)
                {
                    float along=Vector3.Dot(t,face)-c.offset;
                    float across=Vector3.Dot(t,side);
                    float width=pass==0?2.25f:1.05f;
                    if((along>-2.2f && along<10 && Mathf.Abs(across)<width) ||
                        (along*along+across*across<(pass==0?14f:4f)) ||
                        (Mathf.Abs(across-3.05f)<1.4f && Mathf.Abs(along)<1.4f))
                    {blocked=true;break;}
                }
                if(blocked)continue;
                Vector3 candidate=site.preferred+face*c.offset;
                if(!Walkable(patrolTerrain,candidate,out var at) || at.y<64f)continue;
                if(!Walkable(patrolTerrain,at-face*1.25f+side*.45f,out var cache) ||
                   !Walkable(patrolTerrain,at+face*1.55f-side*.75f,out var foe) ||
                   !Walkable(patrolTerrain,at+side*3.05f,out var fire) ||
                   !Walkable(patrolTerrain,at+face*4.3f,out var end) ||
                   !Walkable(patrolTerrain,at+face*7f,out var path) ||
                   !Walkable(patrolTerrain,at-side*3.4f,out _) ||
                   Mathf.Min(path.y,fire.y,foe.y,cache.y,end.y)<64f ||
                   Mathf.Abs(end.y-at.y)>1.25f || Mathf.Abs(cache.y-foe.y)>.85f ||
                   Mathf.Abs(fire.y-at.y)>.95f) continue;
                bool taken=false;
                foreach(var old in patrols)if(old.chest && (old.center-at).sqrMagnitude<23f*23f){taken=true;break;}
                if(taken || Physics.Linecast(end+Vector3.up*1.36f,cache+Vector3.up*.7f,~0,QueryTriggerInteraction.Ignore))continue;
                c.forward=approach=face;origin=at;
                var ground=ForestGround(patrolTerrain,site.preferred);
                float bottom=ground.y;
                for(int j=0;j<12;j++)
                {
                    var r=Quaternion.Euler(0,j*30,0)*Vector3.forward;
                    var p=ground+r*Mathf.Min(7.5f,c.height*.36f);
                    bottom=Mathf.Min(bottom,ForestGround(patrolTerrain,p).y);
                }
                ground.y=bottom-.10f-(c.index==1?1.04f:c.index==4?.69f:0);
                c.floor=ground;
                return true;
            }
            return false;
        }

        private void InstallWatchfires()
        {
            if(!patrolRoot || !patrolTerrain)return;
            var shader=Shader.Find("Standard");
            foreach(var site in patrols)
            {
                var c=site.court;
                if(c==null || !site.chest || !site.spirit || !site.brazier)continue;
                watchSites.Add(site);
                c.shell=new GameObject(site.name+" · 建筑").transform;
                c.shell.SetParent(patrolRoot,false);
                c.shell.SetPositionAndRotation(c.floor,Quaternion.LookRotation(c.forward)*Quaternion.Euler(0,c.yaw,0));
                c.shell.localScale=Vector3.one*c.height;
                for(int i=0;i<c.parts;i++)
                {
                    // Keep the existing Unity terrain in the temple instead of the source demo's grass plane.
                    if(c.index==1 && i==2)continue;
                    string key="Watchfires/"+c.key+"/Part"+i;
                    var original=Resources.Load<GameObject>(key);
                    if(!original){Debug.LogWarning("Missing "+key); continue;}
                    var mesh=Instantiate(original,c.shell,false);
                    var mat=new Material(shader){name=site.name+" "+i};
                    c.materials.Add(mat);
                    var albedo=Resources.Load<Texture2D>(key+"Base");
                    var normal=Resources.Load<Texture2D>(key+"Normal");
                    var glow=Resources.Load<Texture2D>(key+"Glow");
                    if(albedo){mat.mainTexture=albedo;if(c.index==1)mat.color=new Color(.56f,.64f,.72f);}
                    else mat.color=new Color(.35f,.53f,.66f);
                    mat.SetFloat("_Glossiness",.18f);
                    if(c.index==4)mat.mainTextureScale=Vector2.one*(i==0?4:i==3?2.5f:1);
                    if(normal){mat.SetTexture("_BumpMap",normal);mat.EnableKeyword("_NORMALMAP");mat.SetFloat("_BumpScale",.86f);}
                    if(c.index==3 && i==1)
                    {
                        mat.SetFloat("_Mode",1);mat.SetFloat("_Cutoff",.32f);
                        mat.SetOverrideTag("RenderType","TransparentCutout");
                        mat.EnableKeyword("_ALPHATEST_ON");mat.renderQueue=2450;
                    }
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap",glow?glow:albedo);
                    foreach(var r in mesh.GetComponentsInChildren<MeshRenderer>())
                    {
                        r.sharedMaterial=mat;
                        if(c.index==3 && i==1)continue;
                        var mf=r.GetComponent<MeshFilter>();
                        if(mf && mf.sharedMesh)r.gameObject.AddComponent<MeshCollider>().sharedMesh=mf.sharedMesh;
                    }
                }
                var lampPos=c.floor+c.forward*(c.offset*.61f)+Vector3.up*(c.height*.34f);
                c.pool=AddTowerLight(c.shell,lampPos,WatchBlue,Mathf.Min(14,c.offset+3),-1f);
                c.pool.shadows=LightShadows.None;
                c.flame=site.brazier.beacon.GetComponent<LastLightTowerFlame>();
                site.brazier.label=site.name+"归火";
                site.chest.WatchGuard=site.spirit;
                site.brazier.HaloAfter=site.chest;
                var side=Vector3.Cross(Vector3.up,c.forward);
                // Two extra gathering spots on the way in. They are outside the duel and use persistent keys.
                AddFieldNode(site.id+"-verge",site.center+c.forward*14+side*5,true,1);
                AddFieldNode(site.id+"-verge",site.center+c.forward*15-side*5,false,2);
                PlaceWayLight(site.center+c.forward*12f+side*3f,c.forward);
                FurnishWatch(site,side);
                PaintCourt(c,0);
                c.shell.gameObject.SetActive(false);
            }
            RefreshFieldProps();
            TickWatchfires();
        }


        private static int WatchJob(PatrolSite site) => 12+site.court.index/2;

        private string WatchService(PatrolSite site) => DuskComplete(WatchJob(site))
            ? "归火 · 工坊与传送" : "归火 · 休整与传送";

        internal string WatchNotes(LastLightObject desk)
        {
            foreach(var site in watchSites)
            {
                if(site.court.desk!=desk)continue;
                int job=WatchJob(site);
                if(DuskComplete(job))return "灯火工坊 · 休整与传送";
                if(!radioRegistered)return "追踪委托 · 去塔屋厨房登记";
                foreach(int i in DuskTrails[job-8])
                    if(!patrols[i].brazier.completed && patrols[i]!=site)
                        return "追踪"+patrols[i].name+" · 双火开工坊";
                return "点亮此处归火，开启两地工坊";
            }
            return "";
        }

        internal bool ReadWatchDesk(LastLightObject desk)
        {
            foreach(var site in watchSites)
            {
                if(site.court.desk!=desk)continue;
                int job=WatchJob(site);
                if(DuskComplete(job))return OpenLightRoutes(site.brazier);
                int row=System.Array.IndexOf(WindowJobOrder,job);
                if(row<0 || !TrackJournal(row+1))return false;
                LastLightSfx.PlayAt("glade_note1",desk.transform.position,.54f);
                SendLetterGlow(desk.transform.position+Vector3.up,site.brazier.beacon.transform.position);
                return true;
            }
            return false;
        }

        // The old map and trade tools sit outside the fighting lane, on the side opposite the fire.
        private void FurnishWatch(PatrolSite site,Vector3 side)
        {
            var c=site.court;
            var at=site.center-side*4.95f-c.forward*1.42f;
            if(!LandmarkFloor(at,.84f,.95f,out var floor) &&
               !LandmarkFloor(at+c.forward*2.3f,.79f,.95f,out floor))return;
            var desk=PlaceProp(patrolRoot,"巡灯桌",patrolRoot.InverseTransformPoint(floor),
                "LastLightRoutes/Table/",new Vector2(1.62f,1.08f),ref tableMat);
            if(!desk)return;
            desk.transform.rotation=Quaternion.LookRotation((side*.42f+c.forward).normalized);
            c.desk=desk.AddComponent<LastLightObject>();
            c.desk.kind=ObjectKind.WatchDesk;
            c.desk.HaloAfter=site.brazier;
            c.desk.label=site.name+" · 巡灯桌";
            fieldProps.AddRange(desk.GetComponentsInChildren<Renderer>());
            var top=desk.GetComponent<BoxCollider>().bounds;
            c.deskGlow=AddTowerLight(desk.transform,new Vector3(top.center.x,top.max.y+.62f,top.center.z),
                new Color(1f,.77f,.45f),2.35f,-1f);
            c.deskGlow.shadows=LightShadows.None;
            c.deskGlow.intensity=.56f;
            Tabletop(desk,"两地灯图",LetterAssets+"Atlas/",-.34f,.02f,.53f,.21f,ref paperMat,-12);
            if(c.index==0 || c.index==5)
                Tabletop(desk,"寻路镜",LetterAssets+"Scope/",.37f,0,.47f,.34f,ref binocularMat,16);
            else if(c.index==2)
                Tabletop(desk,"采集篮",LetterAssets+"Basket/",.37f,0,.43f,.41f,ref basketMat);
            else if(c.index==3)
                Tabletop(desk,"报时钟",LetterAssets+"Clock/",.36f,0,.41f,.47f,ref clockMat);
            else
                Tabletop(desk,"修灯盒","LastLightRoutes/Toolbox/",.34f,0,.46f,.34f,ref shedToolbox,-8);
            var near=floor-desk.transform.right*1.48f+desk.transform.forward*.42f;
            if(!LandmarkFloor(near,.41f,.74f,out var basePos) || (floor-basePos).sqrMagnitude<1.44f)return;
            var prop=c.index%2==0
                ? PlaceProp(patrolRoot,"储水桶",patrolRoot.InverseTransformPoint(basePos),"LastLightRoutes/Barrel/",new Vector2(.88f,1.12f),ref barrelMat)
                : PlaceProp(patrolRoot,"巡灯木凳",patrolRoot.InverseTransformPoint(basePos),LetterAssets+"Stool/",new Vector2(.6f,.64f),ref stoolMat);
            if(prop)fieldProps.AddRange(prop.GetComponentsInChildren<Renderer>());
        }

        private void TickWatchfires()
        {
            foreach(var site in watchSites)
            {
                var c=site.court;
                float d=(transform.position-c.floor).sqrMagnitude;
                bool shown=d<(c.shell.gameObject.activeSelf?152*152:138*138);
                bool changed=c.shell.gameObject.activeSelf!=shown;
                if(changed)c.shell.gameObject.SetActive(shown);
                bool wasClose=c.nearby;
                c.nearby=d<48*48;
                c.pool.enabled=c.nearby;
                // Keep destination state and collision independent from the flame and particle budget.
                bool burning=c.nearby && site.brazier.completed;
                if(c.flame && c.flame.enabled!=burning)c.flame.enabled=burning;
                if(site.brazier.beacon.enabled!=burning)site.brazier.beacon.enabled=burning;
                if(c.deskGlow)c.deskGlow.enabled=burning &&
                    (transform.position-c.desk.transform.position).sqrMagnitude<16*16;
                if(shown && (changed || wasClose!=c.nearby))PaintCourt(c,site.brazier.completed?1:0);
            }
        }

        private static void PaintCourt(WatchCourt c,float t)
        {
            var tint=Color.Lerp(new Color(.21f,.27f,.34f),new Color(.48f,.36f,.25f),t);
            if(c.index==2 || c.index==5)tint*=1.40f;
            foreach(var mat in c.materials)mat.SetColor("_EmissionColor",tint);
            c.pool.color=Color.Lerp(WatchBlue,WatchGold,t);
        }

        private void AnimateWatchfires()
        {
            foreach(var site in watchSites)
            {
                var c=site.court;
                if(!c.nearby)continue;
                float age=Time.time-c.ignited;
                if(c.deskGlow && c.deskGlow.enabled && c.deskGlow.intensity<.56f)
                    c.deskGlow.intensity=.56f*Mathf.SmoothStep(0,1,(age-1.2f)/1.05f);
                float t=site.brazier.completed?Mathf.SmoothStep(0,1,age/1.9f):0;
                if(site.brazier.completed && age<2.3f)PaintCourt(c,t);
                c.pool.intensity=(.94f+t*.94f)*(c.index==1?.4f:c.index==2 || c.index==5 ? 1.38f:1f)*(1+.049f*Mathf.Sin(Time.time*2.17f+c.index));
            }
        }

        private void KindleCourt(PatrolSite site,bool restored)
        {
            var c=site.court;
            if(c==null || !c.pool)return;
            site.brazier.RepeatableHalo=true;
            if(c.flame)c.flame.enabled=c.nearby;
            site.brazier.beacon.enabled=c.nearby;
            if(c.deskGlow)c.deskGlow.intensity=restored?.56f:0f;
            c.ignited=restored?Time.time-3f:Time.time;
            if(restored){PaintCourt(c,1);return;}
            if(c.desk && DuskComplete(WatchJob(site)))
                LastLightSfx.PlayAfter("prism_link",2.16f,.44f,c.desk.transform.position);
            LastLightSfx.PlayAfter("tower_bell",.74f,.43f,c.pool.transform.position);
            LastLightSfx.PlayAfter("glade_note2",1.52f,.46f,c.pool.transform.position);
        }

        private void DisposeWatchfires()
        {
            foreach(var mill in mills)foreach(var mat in mill.mill.materials)if(mat)Destroy(mat);
            foreach(var site in watchSites)foreach(var material in site.court.materials)if(material)Destroy(material);
            watchSites.Clear();
        }
    }
}
