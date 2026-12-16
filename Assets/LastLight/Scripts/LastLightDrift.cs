using UnityEngine;

namespace LastLight
{
    // Wild guardians belong to one persistent patch of fog, separate from quest encounters.
    internal sealed class LastLightDrift : MonoBehaviour
    {
        private int form;
        private const int Fire=1, Stone=2, Ice=3;
        private static readonly string[] Keys={"Drift","Dawn","Rune","Frost"};
        private static readonly string[] Names={"噬露灵","烬羽雏凤","苔岩小傀","霜晶小傀"};
        internal string Title=>Echo?"余烬 · "+Names[form]:Names[form];
        internal string Hint=>form==Fire?"侧避俯冲":form==Stone?"重击前离开岩圈":form==Ice?"避过霜环":"蓄光打断";
        internal float Life { get; private set; }
        internal bool Echo { get; private set; }
        private float force;
        private float Altitude=>form==Fire?1.69f:form==Stone?.68f:form==Ice?.62f:1.27f;
        private LastLightSurface Surface=>form==Stone?LastLightSurface.Stone:form==Ice?LastLightSurface.Water:LastLightSurface.Mist;
        private Transform body;
        private readonly LastLightCanopyRig[] variants=new LastLightCanopyRig[4];
        private bool struck;
        private Vector3 diveFrom;
        internal float Health {get;private set;}
        internal int Cell {get;private set;}
        internal Vector3 Home {get;private set;}
        internal bool Alive => Health>0 && gameObject.activeSelf;
        internal float Mist => Echo ? 0f : Dissolve;
        private float Dissolve => Alive ? 1f:1-Mathf.SmoothStep(0,1,(Time.time-faded)/1.3f);
        private LastLightPlayer player;
        private Terrain terrain;
        private LastLightCanopyRig rig;
        private SphereCollider hitbox;
        private LastLightHitReaction recoil;
        private LastLightGroundRing warning;
        private Vector3 mark,push;
        private float phase,windup,cooldown,flash,faded,nextSample,previous,litUntil,stage;
        private Color Dew;
        internal void Prepare(LastLightPlayer owner,Terrain ground)
        {
            player=owner;terrain=ground;
            body=new GameObject("山灵").transform;
            body.SetParent(transform,false);

            recoil=LastLightHitReaction.Bind(body);
            hitbox=gameObject.AddComponent<SphereCollider>();
            hitbox.radius=.45f;
            gameObject.AddComponent<LastLightActionTarget>().Hit+=Receive;
            warning=new LastLightGroundRing(transform,ground,"霜露"){Lift=.32f};
        }

        internal void Occupy(int id,Vector3 home)=>Spawn(id,home,false);
        internal void ReturnToGrove(int id,Vector3 home)=>Spawn(id,home,true);
        private void Spawn(int id,Vector3 home,bool echo)
        {
            Echo=echo;
            Cell=id;Home=home;phase=id*1.31f;
            // Keep the same species for a given patch even when approaching from the other side.
            int roll=(int)(((uint)id*2654435761u>>16)%10);
            form=roll<3?Fire:roll<6?Stone:roll<9?Ice:0;
            if(echo)form=Random.Range(0,4);
            float distance=player.DistanceRank(home);
            float baseHP=form==Stone?116f:form==Ice?102f:form==Fire?96f:92f;
            Life=Mathf.Round(baseHP*(1+1.05f*distance)*(echo?.57f:1f));
            force=(1f+.48f*distance)*(echo?.62f:1f);
            if(rig)rig.gameObject.SetActive(false);
            rig=variants[form];
            if(!rig){
                var shape=new GameObject(Title);
                shape.transform.SetParent(body,false);
                rig=variants[form]=shape.AddComponent<LastLightCanopyRig>();
                rig.Load(Keys[form]);
            }
            rig.gameObject.SetActive(true);
            gameObject.name=Title;
            Dew=form==Fire?new Color(1,.38f,.06f):form==Stone?new Color(.64f,.97f,.33f):
                form==Ice?new Color(.2f,.79f,1):new Color(.27f,.92f,.76f);
            hitbox.radius=form==Stone?.56f:form==Ice?.52f:.45f;
            struck=false;
            gameObject.SetActive(true);
            transform.position=home+Vector3.up*Altitude;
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
            Health=Mathf.Max(0,Health-strike.DamageAgainst(Surface)*(lit?1.4f:1));
            player.ReportHit(strike,Surface,lit,!Alive);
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
                aim=here+flat.normalized*Mathf.Max(0,flat.magnitude-(form==Stone?1.35f:form==Fire?3.4f:2.6f));
                float engage=form==Fire?5.4f:form==Stone?2.75f:4.1f;
                if(range<engage*engage && t>=cooldown && windup<=0){
                    windup=t;struck=false;diveFrom=here;mark=LastLightPlayer.ForestGround(terrain,at);
                    LastLightSfx.PlayAt("prism_rise",here,.31f);
                }
            }
            stage=0;
            if(windup>0){
                stage=Mathf.Clamp01((t-windup)/(form==Fire?1.18f:form==Stone?1.48f:form==Ice?1.85f:1.12f));
                float radius=form==Stone?1.92f:form==Ice?Mathf.Lerp(.36f,2.85f,Mathf.Clamp01((stage-.53f)/.47f)):1.34f;
                warning.Show(mark,radius,Color.Lerp(Dew,new Color(1,.41f,.11f),stage),.035f+stage*.031f);
                aim=here;
                if(form==Fire && stage>.56f)
                    aim=Vector3.Lerp(diveFrom,mark,Mathf.SmoothStep(0,1,(stage-.56f)/.37f));
                float miss=Vector3.ProjectOnPlane(at-mark,Vector3.up).magnitude;
                bool contact=form==Ice ? stage>.53f && Mathf.Abs(miss-radius)<.49f :
                    stage>=.93f && miss<radius && (form!=Fire || (here-mark).sqrMagnitude<2.6f*2.6f);
                if(!struck && contact && Mathf.Abs(at.y-mark.y)<2.05f){
                    struck=true;
                    if(player.TakeDamage((form==Stone?14:form==Fire?10:8)*force) && form==0)
                        player.LightEnergy=Mathf.Max(0,player.LightEnergy-4);
                }
                if(stage>=1){
                    windup=0;cooldown=t+(form==Stone?3.65f:3.1f);warning.Hide();
                    LastLightSfx.PlayAt(form==Stone?"hit_stone":form==Fire?"prism_ember":form==Ice?"prism_guard":"glade_crack",mark,.44f);
                }
            }
            var heading=Vector3.ProjectOnPlane(aim-here,Vector3.up);
            Vector3 face=sees&&!threatened?flat:heading;
            if(face.sqrMagnitude>.001f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(face),dt*180);
            Vector3 step=Vector3.ClampMagnitude(heading,dt*(form==Fire && stage>.56f?17f:form==Stone?1.32f:sees?2.15f:1.14f))+push*dt;
            push=Vector3.MoveTowards(push,Vector3.zero,dt*6);
            if(step.sqrMagnitude>.00001f && !Physics.SphereCast(here,.4f,step.normalized,out _,step.magnitude+.06f,~0,QueryTriggerInteraction.Ignore)){
                Vector3 trial=LastLightPlayer.ForestGround(terrain,here+step);
                if((trial-Home).sqrMagnitude<6.3f*6.3f && trial.y>64.15f)here+=step;
            }
            var floor=LastLightPlayer.ForestGround(terrain,here);
            float lift=form==Fire?Mathf.Sin(Mathf.PI*stage*1.48f)*.76f:
                form==Ice?0:form==Stone?stage*.12f:stage*.26f;
            float bob=form==Ice?0:form==Stone?.055f:.17f;
            here.y=Mathf.MoveTowards(here.y,floor.y+Altitude+Mathf.Sin(phase+t*2)*bob+lift,dt*(form==Fire?5:3));
            transform.position=here;
            rig.Pose(stage>0?2:step.sqrMagnitude>.00001f?1:0,stage,dt);
            rig.Signal(stage,t<litUntil?1:0,Mathf.Clamp01((flash-t)*6),0);
        }
        internal void Draw(LastLightPrism fx)
        {
            if(!gameObject.activeSelf)return;
            if(!Alive)fx.PostChord(transform.position,Dew,1-Dissolve,false);
            else if(windup>0){
                fx.PostChord(transform.position,Dew,stage,true);
                fx.PostChord(mark+Vector3.up*.48f,Dew,stage,true);
            }
        }
    }
}
