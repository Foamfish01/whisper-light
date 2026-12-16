using UnityEngine;

namespace LastLight
{
    // The firebird follows a fixed arena instead of chasing the player through the tower.
    internal sealed partial class LastLightSunbird : MonoBehaviour
    {
        internal const float Vitality=1380f;
        internal const string Title="烬天 · 火凤凰";
        internal float Health { get; private set; }
        internal bool Fighting { get; private set; }
        internal bool Vulnerable=>state==Flight.Perch;
        internal Vector3 Nest { get; private set; }
        internal int Phase=>Health>Vitality*.66f?1:Health>Vitality*.33f?2:3;
        internal string Intent=>state==Flight.Perch?"露心":state==Flight.Charge||state==Flight.Strike?
            (attack==0?"俯冲":attack==1?"焰环":"落羽"):"巡空";
        private enum Flight { Circle, Charge, Strike, Perch, Ascend }
        private Flight state;
        private LastLightPlayer player;
        private LastLightCanopyRig rig;
        private Transform shape;
        private LastLightGroundRing ring;
        private Light fire;
        private SphereCollider core;
        private Vector3 windup,mark,rest,finish;
        private int attack,turn,chain;
        private bool touched;
        private float since,hurtAt=-10,bank,absent,elapsed;
        private static readonly Color Amber=new Color(1,.452f,.07f);
        internal void Begin(LastLightPlayer owner,Vector3 ground,Terrain terrain)
        {
            player=owner;Nest=ground;
            shape=new GameObject("赤翎").transform;
            shape.SetParent(transform,false);
            shape.localScale=Vector3.one*4.65f;
            rig=shape.gameObject.AddComponent<LastLightCanopyRig>();
            rig.Load("Dawn");
            BindPlumage();
            core=gameObject.AddComponent<SphereCollider>();core.radius=1.65f;
            gameObject.AddComponent<LastLightActionTarget>().Hit+=Receive;
            ring=new LastLightGroundRing(transform,terrain,"金乌火纹"){Lift=.23f};
            fire=gameObject.AddComponent<Light>();
            fire.color=Amber;fire.shadows=LightShadows.None;fire.range=12;
            fire.renderMode=LightRenderMode.ForcePixel;
            ResetDuel();
        }
        internal void ResetDuel()
        {
            if(player.Daybreak)return;
            Fighting=false;Health=Vitality;turn=chain=attack=0;absent=elapsed=0;
            hurtAt=-10;bank=orbit=tuck=fan=sweep=bow=0;glide=Vector3.zero;core.enabled=false;
            shape.localRotation=Quaternion.identity;
            transform.position=Nest+Vector3.up*6.4f;
            Enter(Flight.Circle);
            fire.intensity=2.3f;rig.Signal(0,0,0,0);
        }
        private void Enter(Flight step)
        {
            state=step;since=Time.time;touched=false;ring.Hide();
        }
        private void Arm(Vector3 at)
        {
            windup=transform.position;
            mark=LastLightPlayer.ForestGround(Terrain.activeTerrain,at);
            Enter(Flight.Charge);
            LastLightSfx.PlayAt("prism_rise",windup,.65f);
            if(attack==2)LastLightSfx.PlayAt("glade_wings",mark,.49f);
        }
        private void Receive(LastLightStrike hit)
        {
            if(!hit.attacker||!Fighting||player.InPassage||Health<=0||Time.timeScale<=0)return;
            int previous=Phase;
            bool open=Vulnerable;
            float modifier=open?(hit.chargedLight?2.55f:1.6f):(hit.chargedLight?1f:.48f);
            Health=Mathf.Max(0,Health-hit.DamageAgainst(LastLightSurface.Mist)*modifier);
            hurtAt=Time.time;
            player.ReportHit(hit,LastLightSurface.Mist,open,Health<=0);
            if(Health<=0){
                Fighting=false;core.enabled=false;finish=transform.position;Enter(Flight.Ascend);
                player.WelcomeSun();
            }
            else if(previous!=Phase){
                LastLightSfx.PlayAt("tower_bell",transform.position,.86f);
                LastLightSfx.PlayAfter("prism_turn",.31f,.69f,transform.position);
            }
        }
        // Land near the impact mark, but leave room for the player to see the wings in both eyes.
        // Pick this point once so walking closer for a melee counter remains possible.
        private Vector3 PerchNear(Vector3 here)
        {
            Vector3 at=attack==0?mark:Vector3.Lerp(Nest,here,.55f);
            Vector3 away=Vector3.ProjectOnPlane(at-here,Vector3.up);
            if(away.sqrMagnitude<3.85f*3.85f)
            {
                if(away.sqrMagnitude<.01f)away=Vector3.ProjectOnPlane(Nest-here,Vector3.up);
                if(away.sqrMagnitude<.01f)away=-transform.forward;
                at=here+away.normalized*3.85f;
            }
            return LastLightPlayer.ForestGround(Terrain.activeTerrain,at);
        }
        internal void Fly(float dt)
        {
            if(dt<=0 || player.InPassage)return;
            Vector3 here=player.transform.position;
            float d=Vector3.ProjectOnPlane(here-Nest,Vector3.up).magnitude;
            float t=Time.time-since;
            if(state==Flight.Ascend)
            {
                float u=Mathf.Clamp01(t/3.8f);
                elapsed+=dt;
                float arc=Mathf.Sin(u*Mathf.PI);
                transform.position=Vector3.Lerp(finish,Nest+Vector3.up*20,u*u)
                    +new Vector3(Mathf.Sin(u*6.28f),-.45f,Mathf.Cos(u*6.28f))*arc*2.4f;
                shape.localRotation=Quaternion.Slerp(shape.localRotation,Quaternion.Euler(-38*u,0,arc*23),1-Mathf.Exp(-6*dt));
                fire.intensity=5f*Mathf.Sin(u*Mathf.PI);
                AnimateFlight(dt,.75f+u*1.18f,0,arc,arc,-6*arc);rig.Signal(0,1,0,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.23f,1f,u)));
                if(u>=1){fire.enabled=false;gameObject.SetActive(false);}
                return;
            }
            bool ground=Mathf.Abs(here.y-Nest.y)<6f;
            if(!Fighting && ground && d<13.5f){
                Fighting=true;core.enabled=true;Enter(Flight.Circle);t=0;
                LastLightSfx.PlayAt("glade_call",transform.position,.74f);
                LastLightSfx.Play("tower_bell",.62f);
            }
            if(Fighting){
                absent=ground&&d<20?0:absent+dt;
                if(absent>6){ResetDuel();return;}
            }
            elapsed+=dt;
            Vector3 aim=transform.position;
            float heat=0,fold=0,spread=0,tilt=0,speed=1,nod=0;
            var poseState=state;
            bank=0;
            if(state==Flight.Circle)
            {
                orbit+=dt*(Fighting?.87f:.47f);
                float a=orbit;
                aim=Nest+new Vector3(Mathf.Sin(a)*3.65f,(Fighting?4.6f:7.8f)+.75f*Mathf.Sin(a*2),Mathf.Cos(a)*3.15f);
                bank=16f*Mathf.Cos(a)+5f*Mathf.Sin(2*a);
                float lift=1-Mathf.SmoothStep(0,1,t/.84f);
                tilt=-18*lift-5*Mathf.Cos(a*2);
                spread=.48f*lift;
                speed=.93f+lift*.47f;
                if(Fighting && absent<=0 && t>(turn==0?2.5f:2.65f-Phase*.34f)){
                    attack=turn++%Phase;chain=attack==2?2:0;Arm(here);
                }
            }
            else if(state==Flight.Charge)
            {
                float cue=attack==2?.98f:1.86f-Phase*.14f;
                heat=Mathf.Clamp01(t/cue);
                float rise=Mathf.SmoothStep(0,1,heat);
                aim=windup+Vector3.up*(rise*(attack==2?.75f:1.52f))-transform.forward*(rise*.65f);
                spread=Mathf.Sin(heat*Mathf.PI)*.95f;
                fold=attack==0?rise*.52f:0;
                tilt=-19*spread+6*rise;
                speed=1.16f+.48f*spread;
                nod=13*rise;
                ring.Show(attack==1?Nest:mark,attack==0?2.75f:attack==1?1.4f:2.3f,Color.Lerp(Amber,Color.red,heat),.055f+.067f*heat);
                if(t>=cue){
                    windup=transform.position;Enter(Flight.Strike);
                    LastLightSfx.PlayAt(attack==0?"glade_wings":"prism_launch",windup,.8f);
                }
            }
            else if(state==Flight.Strike)
            {
                float length=attack==1?2.15f:attack==0?.74f:.48f;
                float u=Mathf.Clamp01(t/length);
                float reach=attack==1?1.4f+15f*u:attack==0?2.75f:2.3f;
                Vector3 centre=attack==1?Nest:mark;
                if(attack==0){
                    float dive=Mathf.SmoothStep(0,1,u);
                    float arc=Mathf.Sin(u*Mathf.PI);
                    aim=Vector3.Lerp(windup,mark+Vector3.up*1.8f,dive);
                    aim+=transform.right*(arc*.68f)+Vector3.up*(arc*.38f);
                    fold=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.46f,.86f,u));
                    spread=1-fold;
                    tilt=34*arc-17*spread;
                    bank=12*arc;
                    speed=.48f+spread*.94f;
                    float near=1f-Mathf.SmoothStep(0,1,Vector3.ProjectOnPlane(aim-here,Vector3.up).magnitude/3.5f);
                    aim.y=Mathf.Max(aim.y,here.y+1.7f+3.15f*near);
                }
                else
                {
                    float pulse=Mathf.Sin(u*Mathf.PI);
                    float wave=attack==1?Mathf.Sin(u*6.28f):pulse;
                    aim=windup-Vector3.up*(Mathf.SmoothStep(0,1,u)*.85f+wave*.39f)
                        +transform.right*(attack==2?pulse*(chain%2==0?.43f:-.43f):0);
                    spread=attack==1?pulse:.55f*wave;
                    tilt=attack==1?wave*11:pulse*23;
                    bank=attack==2?(chain%2==0?12:-12)*pulse:0;
                    speed=attack==2?1.5f:.86f;nod=11*pulse;
                }
                heat=1f;
                ring.Show(centre,reach,Amber,.14f);
                Vector3 groundAt=LastLightPlayer.ForestGround(Terrain.activeTerrain,here);
                float miss=Vector3.ProjectOnPlane(here-centre,Vector3.up).magnitude;
                bool contact=attack==1?Mathf.Abs(miss-reach)<.72f && here.y-groundAt.y<.68f:u>=.76f && miss<reach;
                if(!touched && contact && ground && d<20f){
                    touched=true;
                    player.TakeDamage(attack==0?31:attack==1?25:19);
                    if(!Fighting || player.InPassage)return;
                }
                if(u>=1){
                    LastLightSfx.PlayAt("prism_hit",centre,.65f);
                    if(!touched && absent<=0)player.LightEnergy+=attack==2?12f:26f;
                    if(chain>0){chain--;Arm(here);}
                    else{
                        rest=PerchNear(here);
                        Enter(Flight.Perch);
                        LastLightSfx.PlayAt("prism_full",rest,.64f);
                    }
                }
            }
            else
            {
                float landing=Mathf.Exp(-t*2.65f);
                aim=rest+Vector3.up*(1.53f+Mathf.Sin(t*3)*.13f+.4f*landing*Mathf.Cos(t*6));
                spread=landing;fold=.42f*(1-landing);
                tilt=14+5*Mathf.Sin(t*3)-27*landing;
                nod=9*(1-landing);speed=.39f+landing*.78f;
                if(t>3.95f-Phase*.36f)Enter(Flight.Circle);
            }
            Vector3 facing=poseState==Flight.Circle ? new Vector3(Mathf.Cos(orbit),0,-Mathf.Sin(orbit)) :
                (poseState==Flight.Charge||poseState==Flight.Strike) && attack!=1 ? mark-transform.position : here-transform.position;
            Vector3 forward=Vector3.ProjectOnPlane(facing,Vector3.up);
            if(forward.sqrMagnitude>.05f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(forward),dt*142f);
            if (poseState==Flight.Strike) { transform.position=aim; glide=Vector3.zero; }
            else transform.position=Vector3.SmoothDamp(transform.position,aim,ref glide,
                poseState==Flight.Charge?.11f:.24f,10.8f,dt);
            float flinch=Mathf.Clamp01(1-(Time.time-hurtAt)*5);
            tilt-=flinch*8;
            bank+=flinch*5;
            shape.localRotation=Quaternion.Slerp(shape.localRotation,Quaternion.Euler(tilt,0,bank),1-Mathf.Exp(-7*dt));
            fire.intensity=2.4f+heat*2f+.26f*Mathf.Sin(elapsed*5f);
            AnimateFlight(dt,speed,fold,spread,bank/18,nod-9*flinch);
            rig.Signal(heat,Vulnerable?.7f:0,.61f*Mathf.Clamp01(1-(Time.time-hurtAt)*6f),0);
        }
        internal void Paint(LastLightPrism fx)
        {
            if(!gameObject.activeSelf)return;
            float age=Time.time-since;
            fx.SolarWings(transform.position,transform.right,transform.forward,elapsed,Phase,Vulnerable,state==Flight.Ascend?age:-1);
            if(state==Flight.Charge || state==Flight.Strike){
                var target=(attack==1?Nest:mark)+Vector3.up*.28f;
                fx.PostChord(target,Amber,state==Flight.Charge?Mathf.Clamp01(age/(attack==2?.98f:1.86f-Phase*.14f)):.85f,true);
                if(state==Flight.Strike && attack==2)fx.PostFlight(transform.position,target,Mathf.Clamp01(age/.38f),true);
            }
        }
    }
}
