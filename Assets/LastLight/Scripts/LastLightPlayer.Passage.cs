using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        internal const int ScarCost = 15;
        private const int MaxScars = 3;
        private int lightScars;
        internal int LightCapacity => 100 - lightScars * ScarCost;

        private bool returningToLight, landedInLight;
        private float passageStart;
        internal bool InPassage { get; private set; }
        internal bool Returning => returningToLight;
        internal float PassageDuration => returningToLight ? 3.75f : 2.15f;
        internal float PassageAge => Time.unscaledTime-passageStart;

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
            // Freeze the world, but leave the image sharp and the two eyes aligned.
            paused=true;
            Time.timeScale=0;
            hitstopUntil=0;
            CancelLanternCharge();
            shakeAmount=hurtPulse=strikeRecoil=0;
            UpdateMotionBlur();
            if (fallen)
            {
                Health=0;
                lightScars=Mathf.Min(MaxScars,lightScars+1);
                LightEnergy=Mathf.Min(LightEnergy,LightCapacity);
                RequestProgressSave();
            }
            LastLightSfx.Play(fallen ? "glade_note0" : "prism_ember",.43f,0);
        }

        private void AdvancePassage(float now)
        {
            if (!InPassage) return;
            float age=now-passageStart;
            if (!landedInLight && age >= (returningToLight ? 1.64f : .65f))
            {
                landedInLight=true;
                if (returningToLight) Respawn();
                LastLightSfx.Play(returningToLight ? "prism_cross" : "glade_note1",.39f,0);
            }
            if (age<PassageDuration) return;
            InPassage=false;
            if (returningToLight)
            {
                SetProgressNotice("灯芯受损   ·   光能上限 "+LightCapacity);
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
            foreach(var h in havens) if(h.Lit) Consider(h.seat);
            foreach(var lamp in builtLights)
                if(lamp.state.item==Supply.BeaconKit && lamp.root)
                    Consider(lamp.root.GetComponent<LastLightObject>());
            transform.SetPositionAndRotation(goal,face);
        }
    }
}
