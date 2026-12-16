using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private readonly struct RechargeLamp
        {
            public readonly Light lamp;
            public readonly float rate, radius, height;
            public RechargeLamp(Light source, float perSecond, float reach, float vertical)
            {
                lamp = source;
                rate = perSecond;
                radius = reach;
                height = vertical;
            }
        }

        private readonly List<RechargeLamp> rechargeLamps = new List<RechargeLamp>(96);
        internal float RechargePerSecond { get; private set; }
        internal bool RechargeCool { get; private set; }
        internal float RechargePulse => Mathf.Clamp01((rechargeUntil - Time.time) / .32f);
        private float rechargeUntil;

        private void RegisterLamp(Light lamp, float rate = 0f, float radius = 0f, float height = 4f)
        {
            bool cool = lamp.color.b > lamp.color.r;
            if (rate <= 0f) rate = cool ? 3f : 6f;
            if (radius <= 0f) radius = Mathf.Clamp(lamp.range * .75f, 3.5f, 8f);
            rechargeLamps.Add(new RechargeLamp(lamp, rate, radius, height));
        }

        private void RegisterSceneLamps()
        {
            // Called before creatures, hand lights, combat effects and runtime props exist.
            foreach (Light lamp in FindObjectsOfType<Light>(true))
                if (lamp.type == LightType.Point || lamp.type == LightType.Spot)
                    RegisterLamp(lamp);
        }

        private void RefillLightEnergy()
        {
            if (LightEnergy >= LightCapacity) return;
            RechargeCool = false;
            rechargeUntil = Time.time + .86f;
            LightEnergy = LightCapacity;
        }

        private void RechargeFromWorldLight(float delta)
        {
            RechargePerSecond = 0f;
            if (paused || LightEnergy >= LightCapacity || Time.time < lightRecoveryAt || delta <= 0f) return;
            Vector3 position = transform.position;
            float best = HoldingLantern && (Inventory.MainHand == Supply.Lantern && heldItem.Glow > .01f ||
                Inventory.Offhand == Supply.Lantern && offhandItem.Glow > .01f) ? 1.5f : 0f;
            bool cool = false;
            for (int i = rechargeLamps.Count - 1; i >= 0; i--)
            {
                var source = rechargeLamps[i];
                Light lamp = source.lamp;
                if (!lamp) { rechargeLamps.RemoveAt(i); continue; }
                if (source.rate <= best || !lamp.isActiveAndEnabled || lamp.intensity <= .005f || lamp.range <= 0f) continue;
                Vector3 offset = position - lamp.transform.position;
                if (Mathf.Abs(offset.y) > source.height ||
                    offset.x * offset.x + offset.z * offset.z > source.radius * source.radius) continue;
                best = source.rate;
                cool = lamp.color.b > lamp.color.r;
            }
            if (HasRelay && relayPowered && best < 4f &&
                ((position - relays[0].center).sqrMagnitude < 16f ||
                (relays[0].Locked && (position - relays[1].center).sqrMagnitude < 16f)))
            {
                best = 4f;
                cool = true;
            }
            // Two optional gifts. Neither changes the maximum nor bypasses the post-cast delay.
            if(jobPaid[10] && !cool && best>1.5f)best+=2f;
            if(jobPaid[11] && best<5f && TryShunLight(position,out _)){best=5f;cool=true;}
            if (best < 4f && HoldingLantern && NearDew(position))
            {
                best=4f;
                cool=true;
            }
            if(Dueling && HoldingLantern && best<9f){best=9f;cool=false;}
            if (best <= 0f) return;
            RechargePerSecond = best;
            RechargeCool = cool;
            rechargeUntil = Time.time + .32f;
            LightEnergy += best * delta;
        }
    }
}
