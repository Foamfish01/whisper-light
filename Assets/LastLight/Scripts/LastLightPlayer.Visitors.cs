using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private sealed class Visitor
        {
            internal LastLightCanopyRig rig;
            internal LastLightObject lead;
            internal Vector3 home;
            internal float phase,next,updated,sound;
            internal bool bird, spring;
        }
        private readonly Visitor[] visitors = new Visitor[4];

        private void VisitWildlife(Vector3 viewer)
        {
            var baseCell=new Vector2Int(Mathf.FloorToInt(viewer.x/HabitatCellSize),Mathf.FloorToInt(viewer.z/HabitatCellSize));
            for(int i=0;i<visitors.Length;i++){
                var v=visitors[i];
                bool bird=i==0 || i==2;
                if(v!=null && v.rig.gameObject.activeSelf &&
                    (v.rig.transform.position-viewer).sqrMagnitude>27*27)v.rig.gameObject.SetActive(false);
                if(v==null || !v.rig.gameObject.activeSelf)
                {
                    bool found=false;
                    Vector3 spot=default;
                    for(int k=0;k<12;k++){
                        int a=(i*3+k)%9;
                        var cell=baseCell+new Vector2Int(a%3-1,a/3-1);
                        uint seed=HabitatSeed(cell)^unchecked((uint)(i*19997+k*821));
                        if(!FindHabitatSite(cell,seed,viewer,out spot))continue;
                        float dist=(spot-viewer).sqrMagnitude;
                        if(dist<5*5 || dist>21*21 || spot.y<64.25f || Mathf.Abs(spot.y-viewer.y)>8f ||
                            HabitatDistance(spot,ClearAreaCenter)<11)continue;
                        if(!bird && Vector3.Angle(patrolTerrain.terrainData.GetInterpolatedNormal(
                            (spot.x-patrolTerrain.transform.position.x)/patrolTerrain.terrainData.size.x,
                            (spot.z-patrolTerrain.transform.position.z)/patrolTerrain.terrainData.size.z),Vector3.up)>23)continue;
                        bool crowded=false;
                        foreach(var other in visitors)
                            if(other!=null && other.rig.gameObject.activeSelf && (other.home-spot).sqrMagnitude<4*4)crowded=true;
                        if(crowded||Physics.CheckSphere(spot+Vector3.up*.43f,.31f,~0,QueryTriggerInteraction.Ignore))continue;
                        found=true;break;
                    }
                    if(!found)continue;
                    if(v==null){
                        var go=new GameObject(bird?"逐光蜂鸟":"林兔");
                        go.transform.SetParent(forestEcology,false);
                        visitors[i]=v=new Visitor{bird=bird,rig=go.AddComponent<LastLightCanopyRig>()};
                        v.rig.Load(bird?"Bird":"Hare");
                    }
                    v.rig.gameObject.SetActive(true);
                    v.home=spot;v.phase=spot.z*.64f;v.lead=null;
                    v.rig.transform.position=spot+Vector3.up*(bird?1.58f:.027f);
                    v.updated=Time.time;
                }
                if(!bird)continue;
                v.spring=i==2 && dewNearby && (viewer-dewGround).sqrMagnitude<14*14;
                if(!HoldingLantern || i!=0){v.lead=null;continue;}
                if(v.lead && !v.lead.completed && (viewer-v.lead.transform.position).sqrMagnitude<18*18)continue;
                v.lead=null;
                float range=14f*14f;
                foreach(var n in progressNodes){
                    if(!n || n.completed || !n.gameObject.activeInHierarchy ||
                        n.kind!=ObjectKind.HarvestWood && n.kind!=ObjectKind.HarvestStone)continue;
                    var delta=n.transform.position-viewer;
                    float d=delta.sqrMagnitude;
                    if(Mathf.Abs(delta.y)>5f || d>range)continue;
                    range=d;v.lead=n;
                }
            }
        }

        private void TickVisitors()
        {
            float now=Time.time;
            foreach(var v in visitors)
            {
                if(v==null || !v.rig.gameObject.activeSelf || now<v.next)continue;
                Transform root=v.rig.transform;
                Vector3 here=root.position;
                float dt=Mathf.Min(.14f,now-v.updated);
                v.updated=now;
                Vector3 away=Vector3.ProjectOnPlane(here-transform.position,Vector3.up);
                bool close=away.sqrMagnitude<10*10;
                v.next=now+(close?(v.bird?.023f:.041f):.089f);
                float clock=now+v.phase;
                if(v.bird){
                    bool guiding=v.lead && !v.lead.completed && v.lead.gameObject.activeInHierarchy;
                    bool tending=v.spring && dewNearby;
                    Vector3 center=guiding?v.lead.transform.position:tending?dewGround:v.home;
                    float radius=guiding?.57f:1.38f;
                    if(!tending && !guiding && HoldingLantern && close && away.sqrMagnitude>2.5f*2.5f)
                        center=Vector3.Lerp(center,transform.position,.46f);
                    var aim=center+new Vector3(Mathf.Sin(clock*1.46f)*radius,0,Mathf.Cos(clock*1.46f)*radius);
                    aim.y=ForestGround(patrolTerrain,aim).y+(guiding?1.23f:1.74f)+Mathf.Sin(3.3f*clock)*.17f;
                    var step=Vector3.ClampMagnitude(aim-here,dt*(guiding?3.5f:2.6f));
                    if(step.sqrMagnitude>.00001f && Physics.SphereCast(here,.15f,step.normalized,out _,step.magnitude+.1f,~0,QueryTriggerInteraction.Ignore))
                        step=Vector3.up*dt*1.9f;
                    Vector3 trial=here+step;
                    var floor=ForestGround(patrolTerrain,trial);
                    trial.y=Mathf.Clamp(trial.y,floor.y+.85f,floor.y+3.3f);
                    root.position=trial;
                    var tangent=Vector3.ProjectOnPlane(step,Vector3.up);
                    if(tangent.sqrMagnitude>.00001f)root.rotation=Quaternion.RotateTowards(root.rotation,Quaternion.LookRotation(tangent),dt*315);
                    bool arriving=guiding && (here-center).sqrMagnitude<4.8f;
                    if(arriving && now>v.sound){
                        LastLightSfx.PlayAt("glade_wings",here,.28f);
                        LastLightSfx.PlayAfter("glade_note1",.10f,.22f,here);
                        v.sound=now+12;
                    }
                    v.rig.Signal(0,arriving?.75f:tending?.42f:.12f,0,0);
                    v.rig.Pose((aim-here).sqrMagnitude>.68f?1:0,0,dt);
                }
                else
                {
                    bool flee=away.sqrMagnitude<3.6f*3.6f;
                    var goal=v.home+new Vector3(Mathf.Cos(clock*.41f),0,Mathf.Sin(clock*.38f))*1.82f;
                    var move=flee?away:Vector3.ProjectOnPlane(goal-here,Vector3.up);
                    bool walking=flee || Mathf.Sin(clock*.84f)>.26f;
                    if(walking && move.sqrMagnitude>.001f){
                        root.rotation=Quaternion.RotateTowards(root.rotation,Quaternion.LookRotation(move),dt*(flee?410:115));
                        float advance=dt*(flee?1.46f:.47f);
                        var trial=ForestGround(patrolTerrain,here+root.forward*advance);
                        trial.y+=.027f;
                        if(trial.y<64.2f || Mathf.Abs(trial.y-here.y)>advance*.83f ||
                           Physics.SphereCast(here+Vector3.up*.24f,.19f,root.forward,out _,advance+.22f,~0,QueryTriggerInteraction.Ignore))walking=false;
                        else root.position=trial;
                    }
                    if(flee && walking && now>v.sound){LastLightSfx.PlayAt("step_grass",here,.16f);v.sound=now+.39f;}
                    v.rig.Pose(walking?1:0,0,dt*(flee?2.0f:1));
                }
            }
        }

        // Neutral wildlife never blocks bolts, travel or gathering.
        private bool ReadWildlife(float limit,out LightReading reading,out float depth)
        {
            reading=default;depth=limit;
            if(dewNearby)
            {
                var offset=DewCenter-viewMotion.position;
                float z=Vector3.Dot(offset,viewMotion.forward);
                if(z>.48f && z<depth && (offset-z*viewMotion.forward).sqrMagnitude<.36f*.36f)
                {
                    depth=z;
                    reading=new LightReading("林间凝露","提灯靠近 · 每秒补光 4",AtlasKind.Star);
                }
            }
            foreach(var v in visitors)
            {
                if(v==null || !v.rig.gameObject.activeSelf)continue;
                var delta=v.rig.transform.position+Vector3.up*(v.bird?0:.21f)-viewMotion.position;
                float projected=Vector3.Dot(delta,viewMotion.forward);
                if(projected<=0 || projected>=depth || (delta-viewMotion.forward*projected).sqrMagnitude>(v.bird?.09f:.145f))continue;
                depth=projected;
                reading=v.bird?new LightReading("逐光蜂鸟",v.spring && dewNearby?
                    "凝露附近 · 提灯补光":v.lead && !v.lead.completed?
                    (v.lead.kind==ObjectKind.HarvestWood?"正飞向风折木":"正飞向松动岩块"):"逐灯而来 · 寻找散落的材料",AtlasKind.Star):
                    new LightReading("林兔","听见脚步会躲进草间",AtlasKind.Star);
            }
            return reading.Name!=null;
        }
    }
}
