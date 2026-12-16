using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        internal const int ScarCost = 15;
        private const int MaxScars = 3;
        private int lightScars;
        internal int LightCapacity => DebugMode ? MaxLight : MaxLight - lightScars * ScarCost;

        private bool returningToLight, landedInLight;
        private float passageStart;
        internal bool InPassage { get; private set; }
        internal bool Returning => returningToLight;
        internal float PassageDuration => returningToLight ? 3.75f : 2.15f;
        internal float PassageAge => Mathf.Max(0f,Time.unscaledTime-passageStart-fallDuration);
        internal float FallFade => returningToLight && !landedInLight ?
            Mathf.SmoothStep(0f,1f,Mathf.Clamp01((Time.unscaledTime-passageStart)/.37f)) : 0f;
        private float fallDuration, fallSide;
        private bool softFall, groundSound, passageSound;
        private Vector3 fallStart, fallOffset;
        private Quaternion fallRotation;

        private void StartCollapse()
        {
            softFall=stereo || (useHeadTracking && poseValid);
            fallDuration=softFall ? .85f : .96f;
            groundSound=passageSound=false;
            fallStart=viewMotion.position-head.position;
            fallRotation=viewMotion.localRotation;
            Vector3 forward=Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized;
            if (forward.sqrMagnitude<.01f) forward=transform.forward;
            Vector3 right=Vector3.Cross(Vector3.up,forward);
            var threat=LastLightActionTarget.Nearest(head.position);
            fallSide=threat && Vector3.Dot(threat.transform.position-head.position,right)>0f ? -1f : 1f;
            // The player capsule stays in place. Only the common parent of the two eyes falls.
            float feet=controller.bounds.min.y;
            float drop=Mathf.Clamp(head.position.y-feet-.27f,0f,softFall ? .54f : 1.62f);
            fallOffset=Vector3.down*drop + (right*fallSide*.29f-forward*.15f)*(softFall ? .10f : 1f);
            float reach=fallOffset.magnitude;
            int hits=Physics.SphereCastNonAlloc(head.position,.16f,fallOffset.normalized,aimHits,
                reach,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<hits;i++)
                if(!aimHits[i].collider.transform.IsChildOf(transform))
                    reach=Mathf.Min(reach,Mathf.Max(0f,aimHits[i].distance-.035f));
            fallOffset=Vector3.ClampMagnitude(fallOffset,reach);
        }

        private void PoseCollapse(float elapsed)
        {
            float impact=softFall ? .76f : .69f;
            float t=Mathf.Clamp01(elapsed/impact);
            float fall=softFall ? Mathf.SmoothStep(0f,1f,t) : t*t;
            float settle=Mathf.Clamp01((elapsed-impact)/(fallDuration-impact));
            float bounce=softFall ? 0f : Mathf.Sin(settle*Mathf.PI)*(1f-settle);
            viewMotion.position=head.position+Vector3.Lerp(fallStart,fallOffset,fall)+Vector3.up*(.07f*bounce);
            // Retain the tracked horizon, even when the wearer is turning during the transition.
            viewMotion.localRotation=softFall ? Quaternion.Slerp(fallRotation,Quaternion.identity,fall) :
                Quaternion.Slerp(fallRotation,Quaternion.Euler(14f-3f*bounce,0,-fallSide*(67f-6f*bounce)),
                    .28f*t+.72f*fall);
            if (elapsed>=impact && !groundSound)
            {
                groundSound=true;
                PlayFootfall(.34f);
                LastLightSfx.Play("land_body",.55f);
            }
        }

        internal bool MendLight(LastLightObject origin)
        {
            if (InPassage || lightScars<=0 || !AtWorkshop(origin) || !Inventory.TrySpend(0,0,1)) return false;
            --lightScars;
            RefillLightEnergy();
            RequestProgressSave();
            LastLightSfx.Play("prism_link",.55f);
            return true;
        }

        internal void BeginPassage(bool fallen)
        {
            if (InPassage) return;
            InPassage=true;
            returningToLight=fallen;
            landedInLight=false;
            passageStart=Time.unscaledTime;
            fallDuration=0f;
            // Freeze the world, but leave the image sharp and the two eyes aligned.
            paused=true;
            Time.timeScale=0;
            hitstopUntil=0;
            CancelLanternCharge();
            shakeAmount=hurtPulse=strikeRecoil=0;
            UpdateMotionBlur();
            if (fallen)
            {
                if(sunbird)sunbird.ResetDuel();
                StartCollapse();
                Health=0;
                lightScars=Mathf.Min(MaxScars,lightScars+1);
                LightEnergy=Mathf.Min(LightEnergy,LightCapacity);
                LeaveRecovery();
                RequestProgressSave();
                SaveProgress();
            }
            if(!fallen) LastLightSfx.Play("prism_ember",.43f,0);
        }

        private void AdvancePassage(float now)
        {
            if (!InPassage) return;
            float elapsed=now-passageStart;
            float age=elapsed-fallDuration;
            if(returningToLight && !passageSound)
            {
                PoseCollapse(elapsed);
                if (age<0f) return;
                passageSound=true;
                LastLightSfx.Play("glade_note0",.43f,0);
            }
            if (!landedInLight && age >= (returningToLight ? 1.64f : .65f))
            {
                landedInLight=true;
                if (returningToLight)
                {
                    viewMotion.localPosition=Vector3.zero;
                    viewMotion.localRotation=Quaternion.identity;
                    if (!useHeadTracking || !poseValid)
                    {
                        pitch=0f;
                        head.localRotation=Quaternion.identity;
                    }
                    Respawn();
                }
                LastLightSfx.Play(returningToLight ? "prism_cross" : "glade_note1",.39f,0);
            }
            if (age<PassageDuration) return;
            InPassage=false;
            if (returningToLight)
            {
                SetProgressNotice(lostPacks.Count>0 ? "遗物留在骷髅标记处" : "灯芯受损   ·   光能上限 "+LightCapacity);
                LastLightSfx.Play("glade_note2",.31f,0);
            }
            returningToLight=false;
            nextDamageAt=Time.time+1.5f;
            ui.FinishPassage();
        }

        // A death is a rescue, not a new binding or a voluntary rest. Check each
        // closer candidate against the same slope, clearance and wall tests as travel.
        private void LandAtNearestLight()
        {
            Vector3 from=transform.position;
            Vector3 goal=respawnPoint ? respawnPoint.position : initialPosition;
            Quaternion face=respawnPoint ? respawnPoint.rotation : transform.rotation;
            float best=Fits(goal) ? (goal-from).sqrMagnitude : float.PositiveInfinity;
            void Consider(LastLightObject stop)
            {
                if (!stop || !stop.isActiveAndEnabled) return;
                float distance=(stop.transform.position-from).sqrMagnitude;
                if (distance>=best || !FindLightLanding(stop,out var at,out var look)) return;
                best=distance;
                goal=at;
                face=look;
            }
            if (forestTowerBeacon && forestTowerBeacon.completed) Consider(forestTowerBeacon);
            if (lakeBeacon && lakeBeacon.completed) Consider(lakeBeacon);
            foreach(var s in posts)
            {
                if(!s.bed || !s.visited || (s.spawn.position-from).sqrMagnitude>=best)continue;
                if(FindLightLanding(s.bed,out var at,out var rotation))
                {best=(at-from).sqrMagnitude;goal=at;face=rotation;}
            }
            foreach(var h in havens) if(h.Lit) Consider(h.seat);
            foreach(var s in watchSites)if(s.brazier.completed)Consider(s.brazier);
            foreach(var lamp in builtLights)
                if(lamp.state.item==Supply.BeaconKit && lamp.root)
                    Consider(lamp.root.GetComponent<LastLightObject>());
            transform.SetPositionAndRotation(goal,face);
            TickWatchfires();
        }
    }
}
