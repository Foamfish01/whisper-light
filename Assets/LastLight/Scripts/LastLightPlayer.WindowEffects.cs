using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {

        private LastLightGroundRing siphonRing;
        private float drainAt=-1, drainNext, postNext, nextGladeCall, nextWildSound;
        private bool closeToPost;
        private Vector3 glowFrom,glowTo;
        private int callIndex;
        private bool ShowWindowMagic => transferring!=null || closeToPost || Time.time-glowAt<1.05f || drainAt>0f;

        // A full lantern shot leaves a short-lived refuge. No passive damage,
        // and only the new roaming spirits retreat. Story encounters stay intact.
        internal bool TryShunLight(Vector3 at,out Vector3 away)
        {
            away=Vector3.zero;
            float nearest=3.45f*3.45f;
            for(int i=0;i<glowCount;i++) {
                var ember=afterglows[i];
                if(!ember.lamp || ember.until<=Time.time)continue;
                Vector3 delta=at-ember.lamp.transform.position;
                if(delta.sqrMagnitude>=nearest)continue;
                nearest=delta.sqrMagnitude;
                away=delta;
            }
            for(int i=0;i<builtLights.Count;i++) {
                var lamp=builtLights[i];
                if(!lamp.root)continue;
                var delta=at-lamp.state.position;
                if(delta.sqrMagnitude>=nearest)continue;
                nearest=delta.sqrMagnitude;
                away=delta;
            }
            if(nearest>=3.45f*3.45f)return false;
            away.y=0;
            if(away.sqrMagnitude<.0001f)away=Vector3.right;
            return true;
        }

        private void SendLetterGlow(Vector3 from,Vector3 to)
        {
            glowFrom=(from-viewMotion.position).sqrMagnitude<.04f ? viewMotion.position+viewMotion.forward*1.45f-Vector3.up*.32f : from;
            glowTo=(to-viewMotion.position).sqrMagnitude<.04f ? viewMotion.position+viewMotion.forward*1.45f-Vector3.up*.32f : to;
            glowAt=Time.time;
        }

        private void SilenceBellCamp()
        {
            if(drainAt>0f)siphonRing?.Hide();
            drainAt=-1;
            drainNext=Time.time+1.8f;
        }

        internal void BreakBellDrain(LastLightShellback shell)
        {
            if(!shell || BellCamp.shell!=shell || drainAt<=0f)return;
            SilenceBellCamp();
            drainNext=Time.time+5.2f;
            shell.ExposeByGuideLight();
            LightEnergy+=12;
            rechargeUntil=Time.time+.68f;
            LastLightSfx.PlayAt("glade_crack",shell.transform.position,.78f);
            SendLetterGlow(shell.transform.position+Vector3.up*.65f,viewMotion.position);
            SetProgressNotice("窃光中断 · 夺回 12 光能");
        }

        private void TickBellCamp(float now)
        {
            var site=BellCamp;
            if(!site.shell || site.Defeated || (site.center-transform.position).sqrMagnitude>9.5f*9.5f)
            {
                if(drainAt>0)SilenceBellCamp();
                return;
            }
            if(drainAt<0)
            {
                if(now<drainNext || (site.center-transform.position).sqrMagnitude>6.8f*6.8f)return;
                drainAt=now+2.45f;
                LastLightSfx.PlayAt("glade_pull",site.center+Vector3.up,.59f);
                SetProgressNotice("窃光 · 出圈或用蓄光打断");
                siphonRing.Show(site.center,6.8f,new Color(.99f,.30f,.17f,.86f),.082f);
            }
            if(now<drainAt)return;
            Vector3 diff=site.center-transform.position;
            if(diff.x*diff.x+diff.z*diff.z<6.8f*6.8f && Mathf.Abs(diff.y)<3.1f)
            {
                float loss=Mathf.Clamp(LightEnergy-12f,0f,12f);
                if(loss>.001f)
                {
                    SpendLanternEnergy(loss);
                    LastLightSfx.PlayAt("prism_guard",site.shell.transform.position,.48f);
                    SendLetterGlow(viewMotion.position,site.shell.transform.position+Vector3.up*.65f);
                    SetProgressNotice("钟场的光被夺走了");
                }
            }
            SilenceBellCamp();
            drainNext=now+5.3f;
        }

        private void WelcomeButterfly(PatrolSite site,float now,bool visible)
        {
            if(!site.butterfly)return;
            Vector3 nest=site.releasedLife.transform.position;
            float sq=(transform.position-nest).sqrMagnitude;
            if(!visible || sq>8f*8f) {site.visited=false;site.giveAt=0;return;}
            if(sq>4.5f*4.5f || !HoldingLantern || CombatRecent || Mathf.Abs(nest.y-transform.position.y)>2.5f)
            {
                site.giveAt=0;
                return;
            }
            if(site.giveAt>0)
            {
                if(now<site.giveAt)return;
                site.giveAt=0;
                LightEnergy+=6f;
                rechargeUntil=now+.73f;
                var lamp=Inventory.MainHand==Supply.Lantern?heldItem:offhandItem;
                SendLetterGlow(site.butterfly.transform.position,lamp.LightPosition);
                LastLightSfx.PlayAt("glade_note1",site.butterfly.transform.position,.22f,.015f);
                return;
            }
            if(site.visited || now<site.nextVisit)return;
            var toNest=Vector3.ProjectOnPlane(nest-head.position,Vector3.up).normalized;
            if(toNest.sqrMagnitude<.01f || Vector3.Dot(viewMotion.forward,toNest)<.26f)return;
            var landing=head.position+toNest*1.46f-Vector3.up*.54f;
            if(Physics.Linecast(head.position,landing,~0,QueryTriggerInteraction.Ignore))return;
            site.visited=true;
            site.nextVisit=now+35f;
            site.giveAt=now+1.06f;
            site.butterfly.VisitLamp(landing);
            LastLightSfx.PlayAt("glade_wings",nest+Vector3.up,.24f);
        }

        private void TickWindowPost()
        {
            if(!postRoot || paused || !WindowAvailable)return;
            float now=Time.time;
            if(now>=postNext)
            {
                postNext=now+.24f;
                closeToPost=(windowClock.transform.position-transform.position).sqrMagnitude<48f*48f;
                foreach(var l in postLamps)
                {
                    // Preserve the emissive lens at distance, fade the costlier spill.
                    float sq=(l.Center-transform.position).sqrMagnitude;
                    l.lightWeight=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(12f*12f,19f*19f,sq));
                    bool near=l.lightWeight>0f;
                    if(l.light.enabled!=near)l.light.enabled=near;
                    if(near)l.light.intensity=l.intensity*l.lightWeight;
                }
                if(returningFlock && returningFlock.gameObject.activeSelf!=(windowSolved&&closeToPost))
                    returningFlock.gameObject.SetActive(windowSolved&&closeToPost);
                for(int j=22;j<patrols.Length;j++)
                {
                    var site=patrols[j];
                    if (!site.releasedLife)continue;
                    bool show=site.cleared && (site.center-transform.position).sqrMagnitude<34f*34f;
                    if(site.releasedLife.activeSelf!=show)site.releasedLife.SetActive(show);
                    if(show||site.visited)WelcomeButterfly(site,now,show);
                }
                TickWoodlandSounds(now);
            }
            if((rehearsing || listening) && (windowClock.transform.position-transform.position).sqrMagnitude>12f*12f)
                CancelChimes();
            if(!closeToPost) { if(drainAt>0)SilenceBellCamp(); return; }
            if(windowSolved && minuteHand && hourHand && (windowClock.transform.position-transform.position).sqrMagnitude<17f*17f)
            {
                float elapsed=now-clockStart;
                float sweep=360f*Mathf.SmoothStep(0,1,elapsed/2.6f)+elapsed*6;
                minuteHand.localRotation=minuteRest*Quaternion.AngleAxis(sweep,Vector3.forward);
                hourHand.localRotation=hourRest*Quaternion.AngleAxis(sweep/12,Vector3.forward);
            }
            TickBellCamp(now);
            if(rehearsing && now>=beatAt)
            {
                var seq=Tunes[nextTune];
                if(beat<seq.Length)
                {
                    SoundChime(seq[beat++],.89f);
                    beatAt=now+.89f;
                }
                else
                {
                    rehearsing=false;
                    listening=true;
                    SetProgressNotice("轮到你了 · 敲灯或用灯矢");
                }
            }
            foreach(var lamp in postLamps)
            {
                float t=now-Mathf.Max(lamp.struck,lamp.kindled);
                if(t>=0 && (t<.72f || lamp.animating))PaintPostLamp(lamp,Mathf.Clamp01(1f-t/.72f));
            }
        }

        private void TickWoodlandSounds(float now)
        {
            if(rehearsing || listening || now<4f)return;
            Vector3 here=transform.position;
            if(now>=nextGladeCall && !CombatRecent)
            {
                nextGladeCall=now+3.5f;
                float nearest=17.5f*17.5f;
                Transform caller=null;
                for(int j=20;j<patrols.Length;j++)
                {
                    var site=patrols[j];
                    if (!site.chest || site.Defeated)continue;
                    var actor=site.wisp?site.wisp.transform:site.shell?site.shell.transform:null;
                    if(!actor || Mathf.Abs(actor.position.y-here.y)>4.8f)continue;
                    float sq=(actor.position-here).sqrMagnitude;
                    if(sq>nearest || sq<3.2f*3.2f)continue;
                    nearest=sq;caller=actor;
                }
                if(caller)
                {
                    LastLightSfx.PlayAt("glade_call",caller.position,.31f,.08f);
                    nextGladeCall=now+UnityEngine.Random.Range(7.5f,13f);
                }
            }
            if(now<nextWildSound || CombatRecent)return;
            nextWildSound=now+UnityEngine.Random.Range(5.6f,10.7f);
            if(here.y-patrolTerrain.SampleHeight(here)-patrolTerrain.transform.position.y>4.2f)return;
            float a=++callIndex*2.39996f;
            Vector3 mark=here+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*UnityEngine.Random.Range(4.8f,10.3f);
            mark=ForestGround(patrolTerrain,mark);
            if(mark.y<63.25f || Mathf.Abs(mark.y-here.y)>5f)return;
            int kind=callIndex%5;
            if(kind==2)LastLightSfx.PlayAt("glade_wings",mark+Vector3.up*2.25f,.28f,.12f);
            else if(kind==1 || kind==4)LastLightSfx.PlayAt("glade_warbler",mark+Vector3.up*4.3f,.17f,.09f);
            else LastLightSfx.PlayAt("glade_leaves",mark+Vector3.up*.5f,.32f,.08f);
        }

        private void DrawWindowMagic(LastLightPrism fx)
        {
            float now=Time.time;
            DrawWick(fx);
            if(now-glowAt<1.05f)fx.PostFlight(glowFrom,glowTo,(now-glowAt)/1.05f,false);
            if(!closeToPost || !WindowAvailable)return;
            for (int j=20;j<patrols.Length;j++)
            {
                var site=patrols[j];
                if(!site.chest || site.claimed || (site.center-transform.position).sqrMagnitude>18f*18f)continue;
                if(site.Defeated)fx.PostMotes(site.chest.transform.position+Vector3.up*1.26f,false,j);
                else if(site.shell)fx.PostMotes(site.shell.transform.position+Vector3.up*.96f,true,j);
                else if(site.wisp)fx.PostMotes(site.wisp.transform.position+Vector3.up*.24f,true,j);
            }
            if(windowRead && CanChime && !windowSolved && !rehearsing && !listening &&
                (transform.position-windowClock.transform.position).sqrMagnitude<15*15)
                fx.PostMotes(windowClock.transform.position+Vector3.up*1.32f,false,2);
            if(drainAt>0f && BellCamp.shell && !BellCamp.Defeated)
            {
                var end=BellCamp.shell.transform.position+Vector3.up*.84f;
                fx.PostFlight(bellLamp.Center,end,Mathf.Repeat(now*.93f,1f),true);
                fx.PostChord(end,new Color(1f,.21f,.11f),1-Mathf.Clamp01((drainAt-now)/2.45f),true);
            }
            foreach(var lamp in postLamps)
            {
                if(!lamp.light.enabled)continue;
                float t=now-Mathf.Max(lamp.struck,lamp.kindled);
                if(t<.94f)fx.PostChord(lamp.Center,lamp.note,t/.94f,false);
            }
            if(now-refrainAt<2.8f)
                for (int j=0;j<3;j++)
                {
                    float t=(now-refrainAt-j*.29f)/2.15f;
                    if(t>=0f && t<=1f)fx.PostFlight(chimes[j].Center,porch.Center,t,false);
                }
        }
    }
}
