using UnityEngine;

namespace LastLight
{
    // Wild guardians belong to one persistent patch of fog, separate from quest encounters.
    internal sealed class LastLightDrift : MonoBehaviour
    {
        internal const float Life=34f;
        internal float Health {get;private set;}
        internal int Cell {get;private set;}
        internal Vector3 Home {get;private set;}
        internal bool Alive => Health>0 && gameObject.activeSelf;
        internal float Mist => Alive ? 1f:1-Mathf.SmoothStep(0,1,(Time.time-faded)/1.3f);
        private LastLightPlayer player;
        private Terrain terrain;
        private LastLightCanopyRig rig;
        private SphereCollider hitbox;
        private LastLightHitReaction recoil;
        private LastLightGroundRing warning;
        private Vector3 mark,push;
        private float phase,windup,cooldown,flash,faded,nextSample,previous,litUntil,stage;
        private static readonly Color Dew=new Color(.27f,.92f,.76f);
        internal void Prepare(LastLightPlayer owner,Terrain ground)
        {
            player=owner;terrain=ground;
            var body=new GameObject("露翼").transform;
            body.SetParent(transform,false);
            rig=body.gameObject.AddComponent<LastLightCanopyRig>();
            rig.Load("Drift");
            recoil=LastLightHitReaction.Bind(body);
            hitbox=gameObject.AddComponent<SphereCollider>();
            hitbox.radius=.45f;
            gameObject.AddComponent<LastLightActionTarget>().Hit+=Receive;
            warning=new LastLightGroundRing(transform,ground,"霜露"){Lift=.32f};
        }

        internal void Occupy(int id,Vector3 home)
        {
            Cell=id;Home=home;phase=id*1.31f;
            gameObject.SetActive(true);
            transform.position=home+Vector3.up*1.3f;
            Health=Life;hitbox.enabled=true;
            flash=windup=litUntil=stage=faded=nextSample=0;
            push=Vector3.zero;
            previous=Time.time;
            cooldown=Time.time+1.65f;
            recoil.ResetPose();warning.Hide();
            rig.Signal(0,0,0,0);rig.Pose(0,0,0);
        }
        internal void Sleep()
        {
            warning.Hide();gameObject.SetActive(false);
        }
        internal void Dazzle()
        {
            if(!Alive)return;
            if(windup>0)LastLightSfx.PlayAt("prism_guard",transform.position,.35f);
            windup=0;cooldown=Time.time+2.9f;litUntil=Time.time+3.7f;warning.Hide();
        }
        private void Receive(LastLightStrike strike)
        {
            if(!Alive || !strike.attacker)return;
            if(strike.chargedLight)Dazzle();
            bool lit=Time.time<litUntil;
            Health=Mathf.Max(0,Health-strike.DamageAgainst(LastLightSurface.Mist)*(lit?1.4f:1));
            player.ReportHit(strike,LastLightSurface.Mist,lit,!Alive);
            if(Alive){
                flash=Time.time+.16f;
                recoil.Kick(strike,lit,.61f);
                push=Vector3.ProjectOnPlane(transform.position-player.transform.position,Vector3.up).normalized*1.74f;
                return;
            }
            faded=Time.time;
            hitbox.enabled=false;
            windup=0;
            warning.Hide();recoil.ResetPose();
            player.FreeGrove(this);
        }
        private void Update()
        {
            float t=Time.time;
            if(Time.deltaTime<=0 || t<nextSample)return;
            var here=transform.position;
            Vector3 at=player.EncounterTarget;
            float range=(here-at).sqrMagnitude;
            float dt=Mathf.Min(.13f,t-previous);previous=t;
            nextSample=t+(range>18*18?.094f:range>11*11?.042f:0);
            if(!Alive){
                float u=Mathf.Clamp01((t-faded)/1.32f);
                if(u>=1){Sleep();return;}
                transform.position+=Vector3.up*(dt*.74f);
                rig.Pose(3,u,dt);rig.Signal(0,1,0,u);
                return;
            }
            bool threatened=player.TryShunLight(here,out var away);
            if(threatened)Dazzle();
            var delta=at-here;
            bool sees=range<10*10 && Mathf.Abs(delta.y)<3.5f &&
                (!Physics.Raycast(here,delta.normalized,out var block,delta.magnitude,~0,QueryTriggerInteraction.Ignore)
                 || block.transform.IsChildOf(player.transform));
            if(windup>0 && !sees){windup=0;warning.Hide();cooldown=t+1;}
            Vector3 flat=Vector3.ProjectOnPlane(delta,Vector3.up);
            var aim=Home+new Vector3(Mathf.Cos(t*.58f+phase)*2.25f,0,Mathf.Sin(t*.86f+phase)*1.6f);
            if(threatened)aim=here+away.normalized*2.5f;
            else if(sees){
                aim=here+flat.normalized*Mathf.Max(0,flat.magnitude-2.6f);
                if(range<4.1f*4.1f && t>=cooldown && windup<=0){
                    windup=t;mark=LastLightPlayer.ForestGround(terrain,at);
                    LastLightSfx.PlayAt("prism_rise",here,.31f);
                }
            }
            stage=0;
            if(windup>0){
                stage=Mathf.Clamp01((t-windup)/1.12f);
                warning.Show(mark,1.34f,Color.Lerp(Dew,new Color(1,.41f,.11f),stage),.035f+stage*.031f);
                aim=here;
                if(stage>=1){
                    windup=0;cooldown=t+3.1f;warning.Hide();
                    LastLightSfx.PlayAt("glade_crack",mark,.38f);
                    if(Vector3.ProjectOnPlane(at-mark,Vector3.up).sqrMagnitude<1.34f*1.34f &&
                        Mathf.Abs(at.y-mark.y)<2.05f && player.TakeDamage(8))player.LightEnergy=Mathf.Max(0,player.LightEnergy-4);
                }
            }
            var heading=Vector3.ProjectOnPlane(aim-here,Vector3.up);
            Vector3 face=sees&&!threatened?flat:heading;
            if(face.sqrMagnitude>.001f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(face),dt*180);
            Vector3 step=Vector3.ClampMagnitude(heading,dt*(sees?2.15f:1.14f))+push*dt;
            push=Vector3.MoveTowards(push,Vector3.zero,dt*6);
            if(step.sqrMagnitude>.00001f && !Physics.SphereCast(here,.4f,step.normalized,out _,step.magnitude+.06f,~0,QueryTriggerInteraction.Ignore)){
                Vector3 trial=LastLightPlayer.ForestGround(terrain,here+step);
                if((trial-Home).sqrMagnitude<6.3f*6.3f && trial.y>64.15f)here+=step;
            }
            var floor=LastLightPlayer.ForestGround(terrain,here);
            here.y=Mathf.MoveTowards(here.y,floor.y+1.27f+Mathf.Sin(phase+t*2)*.17f+stage*.26f,dt*3);
            transform.position=here;
            rig.Pose(stage>0?2:step.sqrMagnitude>.00001f?1:0,stage,dt);
            rig.Signal(stage,t<litUntil?1:0,Mathf.Clamp01((flash-t)*6),0);
        }
        internal void Draw(LastLightPrism fx)
        {
            if(!gameObject.activeSelf)return;
            if(!Alive)fx.PostChord(transform.position,Dew,1-Mist,false);
            else if(windup>0){
                fx.PostChord(transform.position,Dew,stage,true);
                fx.PostChord(mark+Vector3.up*.48f,Dew,stage,true);
            }
        }
    }
}
