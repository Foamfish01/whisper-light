using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LastLight
{
    internal enum DuskKind { None, Rune, Frost, Dawn, Wind }

    // The visual rig is created once when its clearing first comes into range.
    internal sealed class LastLightDuskGuardian : MonoBehaviour
    {
        private enum Phase { Watch, Call, Cast, Open }
        private LastLightPlayer player;
        private Terrain terrain;
        private DuskKind kind;
        private Vector3 origin, mark, direction, push;
        private Transform body, model, core;
        private CapsuleCollider shell;
        private LastLightHitReaction reaction;
        private LastLightGroundRing ring, echo;
        private Material[] hides;
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private AnimationClipPlayable[] clips;
        private Phase phase;
        private float openHeight, health, began, next, exposed, impact, nearLightAt, lastSample, nextTell;
        private bool hit, inLight, peaceful, echoCast, enraged;
        private Color hue;
        internal bool Defeated { get; private set; }
        internal float CurrentHealth => Mathf.Max(health,0f);
        internal float FullHealth => Life;
        internal float DefeatedAt { get; private set; }
        internal bool AwakeNearby => body && body.gameObject.activeSelf && enabled;
        internal bool Restored => peaceful;
        private int watch=-1;
        private string watchName,watchHint;
        private static readonly float[] WatchLife={192,228,158,187,202,245};
        internal void AssignWatch(int number,string title,string hint)
        { watch=number;watchName=title;watchHint=hint; }
        internal string Title => watch>=0?watchName:kind==DuskKind.Rune ? "苔灯石灵" : kind==DuskKind.Frost ? "霜脊守望者" :
            kind==DuskKind.Dawn ? "衔曦鸟" : "逐云兽";
        internal string Hint => watch>=0?watchHint:kind==DuskKind.Rune ? "亮起时蓄光破甲" : kind==DuskKind.Frost ? "离开霜圈，借灯融冰" :
            kind==DuskKind.Dawn ? "避开焰痕，等它落下" : "跃过风环，蓄光截断";
        private bool Flier => kind==DuskKind.Dawn || kind==DuskKind.Wind;
        private float distanceRank;
        private float Life => Mathf.Round((watch>=0?WatchLife[watch]*1.6f:kind==DuskKind.Rune?134f:kind==DuskKind.Frost?126f:kind==DuskKind.Dawn?248f:286f)*(1f+.92f*distanceRank));
        private bool Returns => watch==0 || watch==1 || watch==2 || watch==3 || watch==5;
        private bool Wave => kind==DuskKind.Wind && !(watch==5 && echoCast);
        private float Windup => echoCast ? (watch==3||watch==5 ? 1.05f:.83f) : kind==DuskKind.Rune ? 1.05f : kind==DuskKind.Frost ? 1.32f : 1.55f;
        private float Duration => watch==5 && echoCast ? .49f : kind==DuskKind.Wind ? 1.60f : kind==DuskKind.Dawn ? .92f : .46f;
        private Vector3 Heart => transform.position+shell.center;
        private LastLightSurface Surface => kind==DuskKind.Rune ? LastLightSurface.Stone :
            kind==DuskKind.Frost ? LastLightSurface.Water : LastLightSurface.Mist;

        internal void Initialize(LastLightPlayer owner,Terrain ground,DuskKind type)
        {
            player=owner; distanceRank=owner.DistanceRank(transform.position);terrain=ground;kind=type;origin=transform.position;
            hue=kind==DuskKind.Rune ? new Color(.34f,.95f,.47f) : kind==DuskKind.Frost ?
                new Color(.15f,.73f,1) : kind==DuskKind.Dawn ? new Color(1,.36f,.035f) : new Color(.36f,.55f,1);
            if(watch==4)hue=new Color(1,.65f,.15f);
            if(watch==5)hue=new Color(.17f,.97f,.86f);
            if(watch==1)hue=new Color(.77f,.5f,1);
            shell=gameObject.AddComponent<CapsuleCollider>();
            shell.radius=Flier ? .68f : .57f;
            shell.height=Flier ? 1.42f : 1.96f;
            if(watch>=0){shell.height*=1.16f;shell.radius*=1.16f;}
            shell.center=Vector3.up*(Flier ? 2.35f : 1.04f);
            gameObject.AddComponent<LastLightActionTarget>().Hit+=Receive;
            health=Life;
            enabled=false;
            shell.enabled=false;
        }

        private void LoadBody()
        {
            string path="LastLightDusk/"+kind+"/";
            body=new GameObject(Title).transform;
            body.SetParent(transform,false);
            body.localPosition=shell.center;
            model=Instantiate(Resources.Load<GameObject>(path+"model"),body).transform;
            float scale=kind==DuskKind.Rune ? .266f : kind==DuskKind.Frost ? .00114f : kind==DuskKind.Dawn ? .90f : 1.72f;
            model.localScale*=scale*(watch>=0?1.16f:1f);
            if(kind==DuskKind.Frost)model.localRotation=Quaternion.Euler(0,180,0)*model.localRotation;
            var skins=model.GetComponentsInChildren<SkinnedMeshRenderer>();
            if(Flier)core=skins[0].bones[kind==DuskKind.Dawn ? 1:3];
            else model.localPosition=kind==DuskKind.Rune ? new Vector3(-.05f,.14f,-.19f) : new Vector3(0,-.96f,.10f);
            hides=new Material[skins.Length];
            Shader shader=Resources.Load<Shader>("LastLightMoonlit");
            for(int i=0;i<skins.Length;i++)
            {
                var src=skins[i].sharedMaterial;
                var mat=hides[i]=new Material(shader){mainTexture=src.mainTexture};
                if(src.GetTexture("_BumpMap")) mat.SetTexture("_BumpMap",src.GetTexture("_BumpMap"));
                if(src.GetTexture("_EmissionMap")) mat.SetTexture("_EmissionMap",src.GetTexture("_EmissionMap"));
                mat.SetColor("_Edge",hue);
                if(kind==DuskKind.Wind)mat.SetColor("_Color",new Color(.53f,.78f,.95f));
                if(kind==DuskKind.Rune)mat.SetColor("_Color",new Color(.86f,.82f,.92f));
                mat.SetFloat("_Aura",kind==DuskKind.Wind ? .25f : .13f);
                mat.SetFloat("_Smooth",kind==DuskKind.Frost ? .61f:.29f);
                if(kind==DuskKind.Dawn)mat.SetFloat("_Cutoff",.34f);
                skins[i].sharedMaterial=mat;
                skins[i].updateWhenOffscreen=false;
            }
            var animator=model.GetComponent<Animator>();
            if(!animator)animator=model.gameObject.AddComponent<Animator>();
            animator.applyRootMotion=false;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            graph=PlayableGraph.Create(Title);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            string[] keys={"rest","move","strike","flinch","depart"};
            clips=new AnimationClipPlayable[kind==DuskKind.Wind?5:kind==DuskKind.Rune?3:1];
            mixer=AnimationMixerPlayable.Create(graph,clips.Length);
            for(int i=0;i<clips.Length;i++){
                clips[i]=AnimationClipPlayable.Create(graph,Resources.Load<AnimationClip>(path+keys[i]));
                graph.Connect(clips[i],0,mixer,i);
                mixer.SetInputWeight(i,i==0?1:0);
            }
            AnimationPlayableOutput.Create(graph,"Dusk",animator).SetSourcePlayable(mixer);
            graph.Play();
            reaction=LastLightHitReaction.Bind(body);
            ring=new LastLightGroundRing(transform,terrain,"落光"){Lift=.26f};
            echo=new LastLightGroundRing(transform,terrain,"光潮"){Lift=.38f};
            Pose(0,0,0);
        }

        internal void Near(bool visible)
        {
            if(Defeated && !peaceful && Time.time-DefeatedAt>1.35f)visible=false;
            if(visible && !body)LoadBody();
            if(!body || (enabled==visible && body.gameObject.activeSelf==visible))return;
            if(!visible && !Defeated) ResetFight();
            body.gameObject.SetActive(visible);
            shell.enabled=visible && !Defeated;
            enabled=visible;
            if(!visible){ring.Hide();echo.Hide();}
            else if(peaceful && Time.time-DefeatedAt>=1.28f)
            {
                lastSample=Time.time-1f;
                After(Time.time,0f);
            }
        }

        private void Pose(int mode,float phaseTime,float dt)
        {
            int active=Mathf.Min(mode,clips.Length-1);
            for(int i=0;i<clips.Length;i++){
                float w=Mathf.Lerp(mixer.GetInputWeight(i),i==active?1:0,dt<=0 ? 1:1-Mathf.Exp(-dt*16));
                mixer.SetInputWeight(i,w);
                if(w<=.0001f)continue;
                float length=clips[i].GetAnimationClip().length;
                clips[i].SetTime(i<2 ? Mathf.Repeat(Time.time*(kind==DuskKind.Dawn?.77f:1)+origin.x*.27f,length) :
                    Mathf.Clamp01(phaseTime)*length);
            }
            graph.Evaluate(0);
            // Strip vertical root motion in the two flight cycles. The same anchor drives the hit capsule.
            if(core)model.position+=body.position-core.position;
        }

        private void Shade(float warn,float bright,float fade)
        {
            var state=new Vector4(warn,bright,Mathf.Clamp01((impact-Time.time)*5),fade);
            foreach(var mat in hides)mat.SetVector("_State",state);
        }

        private bool Clear(Vector3 target)
        {
            var delta=target-Heart;
            return !Physics.Raycast(Heart,delta.normalized,out RaycastHit wall,delta.magnitude,~0,QueryTriggerInteraction.Ignore)
                || wall.transform.IsChildOf(player.transform);
        }

        private void Step(Vector3 step)
        {
            if(step.sqrMagnitude<.000001f)return;
            if(Physics.SphereCast(Heart,.42f,step.normalized,out _,step.magnitude+.05f,~0,QueryTriggerInteraction.Ignore))return;
            var to=LastLightPlayer.ForestGround(terrain,transform.position+step);
            if(Mathf.Abs(to.y-transform.position.y)<.32f && (to-origin).sqrMagnitude<64f)transform.position=to;
        }

        private void Update()
        {
            float t=Time.time,dt=Mathf.Min(.06f,Time.deltaTime);
            if(dt<=0 || !player)return;
            if(Defeated){After(t,dt);return;}
            Vector3 at=player.EncounterTarget;
            float range=(origin-at).sqrMagnitude;
            if(range>26*26 && (phase!=Phase.Watch || health<Life || (transform.position-origin).sqrMagnitude>.05f))ResetFight();
            if(range>18*18 && phase==Phase.Watch && health>=Life && t-lastSample<.085f)return;
            lastSample=t;
            Vector3 flat=Vector3.ProjectOnPlane(at-transform.position,Vector3.up);
            float distance=flat.magnitude;
            if(t>=nearLightAt)
            {
                inLight=player.TryShunLight(transform.position+Vector3.up,out _);
                nearLightAt=t+.16f;
            }
            float age=t-began;
            bool weak=t<exposed || inLight || phase==Phase.Open;
            float warn=0,progress=0;
            int motion=0;
            float lift=Flier ? 2.22f+.16f*Mathf.Sin(t*2.5f) : kind==DuskKind.Rune ? 1.18f+.073f*Mathf.Sin(t*2.7f) : 1.06f;
            if(push.sqrMagnitude>.001f){ Step(push*dt);push=Vector3.MoveTowards(push,Vector3.zero,dt*11); }
            if(phase==Phase.Watch)
            {
                if(distance>.05f && (range<19*19 || health<Life))transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(flat),dt*162);
                if((range<(Flier?225:121) || health<Life) && Mathf.Abs(at.y-Heart.y)<4 && Clear(at))
                {
                    float reach=kind==DuskKind.Rune?3.1f:kind==DuskKind.Wind?8.4f:9.5f;
                    if(distance>reach && distance>.1f){Step(flat.normalized*dt*(Flier?2.75f:1.78f));motion=1;}
                    else if(t>=next && (distance<.1f || Vector3.Dot(transform.forward,flat.normalized)>.83f))Tell(at,t);
                }
            }
            else if(phase==Phase.Call)
            {
                progress=Mathf.Clamp01(age/Windup);
                warn=.28f+progress*.72f;motion=2;
                if(Flier)lift+=Mathf.Sin(progress*1.57f)*1.14f;
                if(kind==DuskKind.Frost)lift+=Mathf.Sin(progress*Mathf.PI)*.23f;
                if(t>=nextTell)
                {
                    nextTell=t+.032f;
                    Color alarm=Color.Lerp(hue,new Color(1,.31f,.10f),progress);
                    float radius=watch==1 && echoCast?9.7f:Wave?1.4f:kind==DuskKind.Dawn?1.45f:watch==4&&enraged?2.5f:1.86f;
                    ring.Show(mark,radius,alarm,.055f);
                    echo.Show(mark,Mathf.Lerp(radius*1.46f,radius,progress),alarm,.022f);
                }
                if(age>=Windup)
                {
                    phase=Phase.Cast;began=t;hit=false;ring.Hide();echo.Hide();
                    LastLightSfx.PlayAt(kind==DuskKind.Rune?"enemy_stone_heavy":(kind==DuskKind.Frost || watch==5 && echoCast)?"glade_crack":
                        kind==DuskKind.Dawn?"fire_ignite":"prism_cross",mark,.7f);
                }
                progress*=.61f;
            }
            else if(phase==Phase.Cast)
            {
                float u=Mathf.Clamp01(age/Duration);
                warn=1-u;progress=.61f+.39f*u;motion=2;
                if(Flier)lift=Mathf.Lerp(3.36f,1.36f,Mathf.SmoothStep(0,1,u));
                if(kind==DuskKind.Dawn && !echoCast && distance>2.1f)
                {
                    // The dive follows the original cast, so a sidestep really dodges the trail.
                    float advance=Mathf.Min(distance-2.1f,dt*6.7f*Mathf.Sin(u*Mathf.PI));
                    Step(direction*advance);
                }
                Pulse(at,u,t);
                if(u>=1)
                {
                    if(!echoCast && enraged && Returns && range<18*18 && Clear(at))Reprise(at,t);
                    else Open(t,Flier?2.45f:1.45f);
                }
            }
            else
            {
                float recovery=Mathf.Clamp01((t-began)/Mathf.Max(.01f,next-began));
                if(Flier)
                {
                    float perch=kind==DuskKind.Wind?1.38f:1.3f;
                    float settle=Mathf.SmoothStep(openHeight,perch,age/.28f);
                    lift=Mathf.SmoothStep(settle,lift,(recovery-.61f)/.39f);
                }
                if(kind==DuskKind.Wind && age<.77f){motion=3;progress=age/.77f;}
                if(t>=next){phase=Phase.Watch;next=t+.82f;}
            }
            if(Flier)
            {
                float bank=phase==Phase.Call ? Mathf.Sin(Mathf.Clamp01(age/Windup)*Mathf.PI) : 0;
                float dive=phase==Phase.Cast ? Mathf.Sin(Mathf.Clamp01(age/Duration)*Mathf.PI) : 0;
                var tilt=Quaternion.Euler(dive*15-bank*11,0,bank*(kind==DuskKind.Dawn?18:-12));
                body.localRotation=Quaternion.Slerp(body.localRotation,tilt,1-Mathf.Exp(-dt*12));
            }
            shell.center=body.localPosition=Vector3.up*lift;
            Shade(warn,weak?1:0,0);
            Pose(motion,progress,dt);
        }

        private void Tell(Vector3 target,float now)
        {
            echoCast=false;
            phase=Phase.Call;began=now;nextTell=0;
            direction=Vector3.ProjectOnPlane(target-transform.position,Vector3.up).normalized;
            mark=LastLightPlayer.ForestGround(terrain,kind==DuskKind.Wind ? transform.position :
                kind==DuskKind.Rune ? transform.position+direction*1.73f : target);
            LastLightSfx.PlayAt(kind==DuskKind.Rune?"glade_pull":kind==DuskKind.Frost?"prism_rise":
                kind==DuskKind.Dawn?"glade_wings":"tower_bell",Heart,.5f);
        }

        // At half life, expose a second, dodgeable tell. Re-lock only at the start of the second tell.
        private void Reprise(Vector3 target,float now)
        {
            echoCast=true;phase=Phase.Call;began=now;nextTell=0;
            if(watch==0){mark=LastLightPlayer.ForestGround(terrain,mark+direction*5);direction=-direction;}
            else if(watch==1)mark=LastLightPlayer.ForestGround(terrain,transform.position);
            else if(watch==2)
            {
                direction=Vector3.ProjectOnPlane(target-transform.position,Vector3.up).normalized;
                mark=LastLightPlayer.ForestGround(terrain,transform.position+direction*2.22f);
            }
            else mark=LastLightPlayer.ForestGround(terrain,target);
            LastLightSfx.PlayAt(watch==0?"glade_wings":watch==2?"glade_pull":"prism_rise",mark,.57f);
        }

        private void Pulse(Vector3 at,float u,float now)
        {
            bool wind=Wave;
            float radius=wind ? 1.4f+8.3f*(echoCast?1-u:u) : kind==DuskKind.Dawn ? 1.45f:watch==4&&enraged?2.5f:1.86f;
            Vector3 point=kind==DuskKind.Dawn? LastLightPlayer.ForestGround(terrain,mark+direction*(u*5f)):mark;
            if(now>=nextTell)
            {
                nextTell=now+.032f;
                ring.Show(point,radius,hue,.115f);
                echo.Show(point,radius*(wind?.96f:Mathf.Max(.08f,u)),new Color(1,.86f,.54f,.86f),.047f);
            }
            if(hit)return;
            float d=Vector3.ProjectOnPlane(at-point,Vector3.up).magnitude;
            bool touches=wind?Mathf.Abs(d-radius)<.62f && player.transform.position.y-LastLightPlayer.ForestGround(terrain,at).y<.42f:
                d<=radius && Mathf.Abs(at.y-point.y)<2.5f;
            if(!touches || !Clear(at))return;
            hit=true;
            float damage=kind==DuskKind.Rune ? 18:kind==DuskKind.Frost ? 14:22;
            player.TakeDamage((inLight ? damage*.58f:damage)*(1f+.48f*distanceRank));
        }

        private void Open(float now,float seconds)
        {
            openHeight=shell.center.y;
            phase=Phase.Open;began=now;next=now+seconds;
            ring.Hide();echo.Hide();
        }

        internal void Illuminate()
        {
            if(Defeated || !enabled)return;
            exposed=Time.time+3.5f;
            if(phase==Phase.Call){Open(Time.time,watch==4?3.1f:2.25f);LastLightSfx.PlayAt("prism_guard",Heart,.56f);}
        }

        private void Receive(LastLightStrike strike)
        {
            if(Defeated || !enabled || !strike.attacker)return;
            if(strike.chargedLight)Illuminate();
            bool weak=Time.time<exposed || inLight || phase==Phase.Open;
            bool cracked=kind==DuskKind.Rune && strike.hand==Supply.Hammer;
            bool sealedGate=watch==4 && enraged && !weak;
            health-=strike.DamageAgainst(Surface)*(weak?1.42f:cracked?1:sealedGate?.34f:Flier?.79f:.71f);
            if(watch>=0 && !enraged && health>0 && health<=Life*.5f)
            {
                enraged=true;
                LastLightSfx.PlayAt(watch==4?"enemy_stone_heavy":"tower_bell",Heart,.55f);
                LastLightSfx.PlayAfter("prism_rise",.21f,.38f,Heart);
            }
            impact=Time.time+.18f;
            if(health>0)
            {
                reaction.Kick(strike,weak,Flier?.52f:.82f);
                push=Vector3.ProjectOnPlane(transform.position-player.transform.position,Vector3.up).normalized*
                    Mathf.Min(3f,strike.knockback*(weak?.95f:.45f));
            }
            strike.attacker.ReportHit(strike,Surface,weak,health<=0);
            if(health<=0){ SetDefeated(false);player.RequestProgressSave(); }
        }

        internal void SetDefeated(bool restored)
        {
            if(Defeated)return;
            Defeated=true;DefeatedAt=restored ? Time.time-4:Time.time;
            shell.enabled=false;
            ring?.Hide();echo?.Hide();reaction?.ResetPose();
            if(!restored)LastLightSfx.PlayAt("prism_link",Heart,.53f);
            if(restored)Near(false);
        }

        internal void Release()
        {
            peaceful=true;
            transform.position=origin;
        }

        private void After(float now,float dt)
        {
            float u=Mathf.Clamp01((now-DefeatedAt)/1.28f);
            if(u>=1 && !peaceful){Near(false);return;}
            if(u<1)
            {
                body.localPosition=shell.center+Vector3.up*(u*u*(Flier?3f:1.3f));
                Shade(0,1,u);
                Pose(Flier?4:0,u,dt);
                return;
            }
            if(now-lastSample<.042f)return;
            lastSample=now;
            float phaseAngle=now*.48f+origin.x;
            body.localScale=Vector3.one*.31f;
            body.localPosition=new Vector3(1.65f*Mathf.Sin(phaseAngle),2.22f+.32f*Mathf.Sin(phaseAngle*2),1.65f*Mathf.Cos(phaseAngle));
            body.localRotation=Quaternion.Euler(0,phaseAngle*Mathf.Rad2Deg+90,0);
            Shade(0,1,0);
            Pose(0,0,dt);
        }

        internal void Draw(LastLightPrism fx)
        {
            if(!AwakeNearby)return;
            float t=Time.time;
            if(Defeated)
            {
                if(t-DefeatedAt<1.28f)fx.PostChord(body.position,hue,(t-DefeatedAt)/1.28f,false);
                else if(peaceful)fx.PostMotes(body.position,false,11);
                return;
            }
            if(enraged && phase==Phase.Watch)fx.PostMotes(Heart,watch==4,watch+47);
            if(phase==Phase.Call)
            {
                float progress=Mathf.Clamp01((t-began)/Windup);
                fx.PostChord(Heart,hue,progress,true);
                fx.PostChord(mark+Vector3.up*.52f,hue,progress,true);
            }
            if(phase==Phase.Cast){
                float u=Mathf.Clamp01((t-began)/Duration);
                Vector3 target=kind==DuskKind.Dawn ? LastLightPlayer.ForestGround(terrain,mark+direction*(5*u)):mark;
                fx.PostFlight(Heart,target+Vector3.up*.34f,Mathf.Min(1,u*4),true);
                fx.PostChord(target+Vector3.up*.4f,hue,u,false);
                if(watch==5 && echoCast && u<.61f)
                    fx.Link(mark+Vector3.up*8,mark+Vector3.up*.15f,true);
            }
        }

        internal void ResetFight()
        {
            if(Defeated)return;
            enraged=echoCast=false;
            health=Life;push=Vector3.zero;transform.position=origin;
            phase=Phase.Watch;next=Time.time+1;exposed=impact=nearLightAt=0;
            inLight=false;
            shell.center=Vector3.up*(Flier?2.35f:1.12f);
            if(body){body.localPosition=shell.center;body.localRotation=Quaternion.identity;Shade(0,0,0);}
            reaction?.ResetPose();ring?.Hide();echo?.Hide();
        }

        private void OnDestroy()
        {
            if(graph.IsValid())graph.Destroy();
            if(hides!=null)foreach(var mat in hides)if(mat)Destroy(mat);
        }
    }
}
