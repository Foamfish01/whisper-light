using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private const float ChargeSeconds = .68f;
        private const float LightRange = 23f;
        private const float AfterglowSeconds = 5.5f;
        private float keyLightDown = -1f, padLightDown = -1f;
        private float nextLanternShot, lightRecoveryAt, reflectedLightUntil;
        private LastLightPrism prism;
        private float shotAt = -100f, shotFlight;
        private LastLightHeldItem shotHand;
        private Vector3 shotFrom, shotTo, shotNormal;
        private bool shotCharged, shotReflected, shotHit;

        private bool HoldingLantern => Inventory.MainHand == Supply.Lantern || Inventory.Offhand == Supply.Lantern;
        internal bool LightReboundReady => Time.time < reflectedLightUntil;
        internal float LanternCharge
        {
            get
            {
                if (!HoldingLantern) return 0f;
                float began = keyLightDown >= 0f ? keyLightDown :
                    padLightDown >= 0f ? padLightDown : gestureDown;
                return began < 0f ? 0f : Mathf.Clamp01((Time.unscaledTime - began) / ChargeSeconds);
            }
        }

        // A press has exactly one owner. A lantern in the off hand never
        // steals the right trigger from tools or normal interactions.
        private bool rightTriggerCharging;
        private int triggerSlot;
        private static bool RightTriggerDown(float pressure, bool held) => pressure > (held ? .09f : .22f);
        private bool RouteRightTrigger(bool pressed, bool held, float now)
        {
            if (rightTriggerCharging)
            {
                if (Inventory.MainHand != Supply.Lantern || Inventory.Selected != triggerSlot || !held)
                {
                    bool release = !held && Inventory.MainHand == Supply.Lantern && Inventory.Selected == triggerSlot;
                    float duration = now - padLightDown;
                    rightTriggerCharging = false;
                    padLightDown = -1f;
                    if (release) CastLanternBolt(duration >= ChargeSeconds);
                }
                return false;
            }
            if (!pressed) return false;
            if (Inventory.MainHand != Supply.Lantern) return true;
            if (keyLightDown < 0f && padLightDown < 0f)
            {
                ResetGesture(true);
                rightTriggerCharging = true;
                triggerSlot = Inventory.Selected;
                padLightDown = now;
            }
            return false;
        }

        private void UpdateLanternCombat()
        {
            float now = Time.unscaledTime;
            if (gesturesEnabled && (Input.GetKeyDown(KeyCode.G) || Input.GetKeyDown(KeyCode.JoystickButton2)))
                ResetGesture(true);
            if (Input.GetKeyDown(KeyCode.G) && padLightDown < 0f) keyLightDown = now;
            if (Input.GetKeyDown(KeyCode.JoystickButton2) && padLightDown < 0f && keyLightDown < 0f) padLightDown = now;
            if (Application.isFocused) PollGesture();
            if (keyLightDown >= 0f && !Input.GetKey(KeyCode.G))
            {
                float held = now - keyLightDown;
                keyLightDown = -1f;
                CastLanternBolt(held >= ChargeSeconds);
            }
            if (!rightTriggerCharging && padLightDown >= 0f && !Input.GetKey(KeyCode.JoystickButton2))
            {
                float held = now - padLightDown;
                padLightDown = -1f;
                CastLanternBolt(held >= ChargeSeconds);
            }

            RechargeFromWorldLight(Time.deltaTime);
        }

        private AudioSource chargingVoice;
        private bool winding, fullChime;

        private void UpdateChargeAudio(float charge)
        {
            if (charge < .115f || paused)
            {
                if (winding && chargingVoice) chargingVoice.Stop();
                winding = fullChime = false;
                return;
            }
            if (!winding)
            {
                if (!chargingVoice)
                {
                    chargingVoice = viewMotion.gameObject.AddComponent<AudioSource>();
                    chargingVoice.playOnAwake = false;
                    chargingVoice.spatialBlend = 0f;
                    chargingVoice.clip = LastLightSfx.Clip("prism_rise");
                    chargingVoice.volume = .39f;
                }
                chargingVoice.Play();
                chargingVoice.time = charge * ChargeSeconds;
                winding = true;
            }
            if (charge >= 1f && !fullChime && (LightReboundReady || LightEnergy >= 24f))
            {
                LastLightSfx.Play("prism_full", .39f, 0f);
                fullChime = true;
            }
        }

        private void CancelLanternCharge()
        {
            ResetGesture(true);
            rightTriggerCharging = false;
            keyLightDown = padLightDown = -1f;
            UpdateChargeAudio(0f);
        }

        private void SpendLanternEnergy(float amount)
        {
            if (DebugMode) return;
            LightEnergy -= amount;
            RechargePerSecond = rechargeUntil = 0f;
            lightRecoveryAt = Time.time + 1.5f;
        }

        private bool CastLanternBolt(bool charged)
        {
            if (paused || Time.time < nextLanternShot) return false;
            if (!HoldingLantern) { SetProgressNotice("手持提灯才能施放灯矢"); return false; }
            bool reflected = LightReboundReady;
            float cost = charged ? 24f : 12f;
            if (!reflected && LightEnergy < cost) { SetProgressNotice("光能不足 · 可到已点亮的灯旁恢复"); return false; }

            if (reflected) reflectedLightUntil = 0f;
            SpendLanternEnergy(reflected ? 0f : cost);
            nextLanternShot = Time.time + (charged ? .81f : .45f);
            Vector3 origin = viewMotion.position;
            Vector3 direction = viewMotion.forward;
            Vector3 end = origin + direction * LightRange;
            Vector3 normal = -direction;
            int count = Physics.RaycastNonAlloc(origin, direction, aimHits, LightRange, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit nearest = default;
            for (int index = 0; index < count; index++)
            {
                RaycastHit candidate = aimHits[index];
                if (candidate.collider.transform.IsChildOf(transform)) continue;
                if (!nearest.collider || candidate.distance < nearest.distance) nearest = candidate;
            }

            int contactsBefore = lightContacts;
            if (nearest.collider)
            {
                end = nearest.point;
                normal = nearest.normal;
                var lens = nearest.collider.GetComponentInParent<LastLightObject>();
                if (charged)
                {
                    ChargeRelay(lens);
                    if (lens && lens.kind==ObjectKind.PatrolBrazier)
                    {
                        var camp=FindPatrol(lens);
                        if (camp!=null && camp.species==DuskKind.Frost) KindleDusk(camp,true);
                    }
                }
                if (lens && lens.kind==ObjectKind.WindowChime) UseLetterProp(lens);
                if (nearest.collider.GetComponentInParent<LastLightActionTarget>() is LastLightActionTarget enemy)
                {
                    enemy.StrikeWithLight(new LastLightStrike
                    {
                        attacker = this, point = end, normal = normal, damageScale = 1f,
                        lightDamage = (charged ? 30f : 16f) + (reflected ? 10f : 0f),
                        chargedLight = charged, critical = reflected, knockback = charged ? 3.1f : 1.7f
                    });
                }
            }

            combatAudioUntil = Time.unscaledTime + 2.8f;
            UpdateChargeAudio(0f);
            LastLightSfx.Play("prism_launch", charged ? .66f : .48f, .015f);
            LastLightSfx.PlayAfter("prism_trail", .026f, charged ? .52f : .35f);
            if (nearest.collider)
            {
                float delay = BoltFlight(nearest.distance);
                if (lightContacts == contactsBefore) LastLightSfx.PlayAfter("prism_hit", delay, charged ? .64f : .47f, end);
                if (charged) LastLightSfx.PlayAfter("prism_ember", delay + .10f, .38f, end);
            }
            DrawLanternBolt(origin, direction, end, normal, charged, reflected, nearest.collider);
            return true;
        }

        private static float BoltFlight(float distance) => Mathf.Clamp(distance * .012f, .065f, .135f);

        private void DrawLanternBolt(Vector3 origin, Vector3 direction, Vector3 end, Vector3 normal,
            bool charged, bool reflected, bool touchedSurface)
        {
            float distance = Vector3.Distance(origin, end);
            shotFlight = BoltFlight(distance);
            shotHand = HoldingLantern && distance > 1.2f ? (Inventory.MainHand == Supply.Lantern ? heldItem : offhandItem) : null;
            float side = Inventory.MainHand == Supply.Lantern ? 1f : -1f;
            shotFrom = origin + direction*Mathf.Min(.47f, distance*.4f) +
                (viewMotion.right*side*.265f - viewMotion.up*.213f)*Mathf.Min(1f,distance);
            shotTo = end;
            shotNormal = normal;
            shotAt = Time.time;
            shotHit = touchedSurface;
            shotCharged = charged;
            shotReflected = reflected;

            if (charged && touchedSurface)
                AddAfterglow(end + normal * .24f + Vector3.up * .30f, reflected);
        }

        private void UpdateBoltVisual()
        {
            float age = Time.time - shotAt;
            float charge = LanternCharge;
            int activeGlows = UpdateAfterglows();
            float shield = shieldUntil - Time.time;
            float blockAge = Time.time - lastBlockAt;
            bool guarding = shield > 0f || blockAge < .49f;
            bool crossing = Time.time - crossedAt < .65f;
            bool drawRelay = ShowRelay;
            bool window = ShowWindowMagic;
            if (prism == null && !sunbird && !drawGrove && !duskVisible && !window && !drawRelay && !crossing && !guarding && age > .74f + shotFlight && charge <= 0f && activeGlows == 0) return;
            if (prism == null) prism = new LastLightPrism();
            prism.Begin(viewMotion,Time.time);
            if (drawRelay) DrawRelay(prism);
            if (window) DrawWindowMagic(prism);
            if (duskVisible) DrawDusk(prism);
            if(sunbird && sunbird.gameObject.activeInHierarchy)sunbird.Paint(prism);
            if(SeeingDawn)prism.SunReturn(DawnOrigin,DawnAge);
            if(drawGrove)
            {
                foreach(var unit in driftPool)if(unit)unit.Draw(prism);
                if(dewNearby)prism.DewSpring(DewCenter,dewInside && RechargeCool && RechargePerSecond==4f);
            }
            if (crossing) prism.Cross(viewMotion.position + viewMotion.forward * 1.5f, Time.time - crossedAt);
            if (guarding)
                prism.Guard(viewMotion.position + viewMotion.forward * 1.34f, shield, blockAge);
            if (charge > 0f)
            {
                var hand = Inventory.MainHand == Supply.Lantern ? heldItem : offhandItem;
                prism.Focus(viewMotion.position + viewMotion.forward*1.5f, hand.LightPosition, charge, LightReboundReady);
            }
            if (age <= .74f + shotFlight)
            {
                if (shotHand != null && age <= .14f)
                    shotFrom = shotHand.LightPosition;
                prism.Shot(shotFrom, shotTo, shotNormal, age, shotFlight, shotCharged, shotReflected, shotHit);
            }
            for (int i = 0; i < activeGlows; i++)
            {
                var glow = afterglows[i];
                float remaining = glow.until - Time.time;
                prism.Ember(glow.lamp.transform.position, AfterglowSeconds - remaining,
                    Mathf.Clamp01(remaining * .83f), glow.reflected);
            }
            prism.End();
        }

        private void ResetLanternCombat()
        {
            CancelLanternCharge();
            reflectedLightUntil = nextLanternShot = lightRecoveryAt = RechargePerSecond = rechargeUntil = 0f;
            for (int i = 0; i < glowCount; i++) afterglows[i].until = 0f;
            shotAt = lastBlockAt = crossedAt = -100f;
            UpdateBoltVisual();
        }

        private void DisposeLanternCombat()
        {
            foreach (var glow in afterglows)
                if (glow.lamp) Destroy(glow.lamp.gameObject);
            prism?.Dispose();
        }
    }
}
