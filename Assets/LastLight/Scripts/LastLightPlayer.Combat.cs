using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private const float CritChance = .22f;
        private const float CritScale = 1.9f;
        private const float PlungeMinHeight = .85f;
        private const float PlungeSpeed = 19f;
        private const float PlungeRadius = 2.7f;
        private const float PlungeScale = 2.3f;
        private const float PlungeKnockback = 9.5f;
        private const float HitstopLight = .045f;
        private const float HitstopHeavy = .085f;
        private const float HitstopKill = .13f;

        private readonly Collider[] plungeHits = new Collider[16];
        private readonly HashSet<LastLightActionTarget> plungeTargets = new HashSet<LastLightActionTarget>();
        private float hitstopUntil;
        private float shakeAmount;
        private float hurtPulse, strikeRecoil;
        private ParticleSystem hitFragments, hitSparks;
        private float combatAudioUntil;
        private int meleeContacts, lightContacts;
        private static readonly string[] LightHits = { "enemy_mist_light", "enemy_stone_light", "enemy_metal_light", "enemy_water_light" };
        private static readonly string[] HeavyHits = { "enemy_mist_heavy", "enemy_stone_heavy", "enemy_metal_heavy", "enemy_water_heavy" };
        internal bool CombatRecent => Time.unscaledTime < combatAudioUntil;
        private bool plunging;
        private bool plungeSpent;
        private bool plungeLanded;
        private ParticleSystem plungeDust;

        internal bool Plunging => plunging;

        /// <summary>Freezes the world for a few frames so a hit lands with weight.</summary>
        internal void Hitstop(float seconds)
        {
            if (paused || seconds <= 0f) return;
            hitstopUntil = Mathf.Max(hitstopUntil, Time.unscaledTime + seconds);
            Time.timeScale = .05f;
        }

        private void UpdateHitstop()
        {
            if (hitstopUntil <= 0f || Time.unscaledTime < hitstopUntil) return;
            hitstopUntil = 0f;
            Time.timeScale = paused ? 0f : 1f;
        }

        internal void Shake(float amount) => shakeAmount = Mathf.Max(shakeAmount, amount);

        private void ApplyShake(float unscaledDt)
        {
            if (!viewShake) return;
            bool headset = stereo || (useHeadTracking && poseValid);
            float strength = paused || headset ? 0f : shakeAmount;
            float t = Time.unscaledTime * 43f;
            viewShake.localPosition = new Vector3(Mathf.Sin(t * 1.3f), Mathf.Sin(t * 1.7f + 1.1f), 0f)
                * (strength * .029f);
            viewShake.localRotation = Quaternion.Euler(new Vector3(Mathf.Sin(t * 1.9f + .4f),
                Mathf.Sin(t * 1.1f + 2.3f), Mathf.Sin(t * 2.3f)) * (strength * .68f));
            float amount = paused ? 0f : hurtPulse;
            if (view.TryGetComponent<LastLightDamageView>(out var screen)) screen.Refresh(amount, headset);
            if (rightEye && rightEye.TryGetComponent<LastLightDamageView>(out var second)) second.Refresh(amount, headset);
            shakeAmount = Mathf.MoveTowards(shakeAmount, 0f, unscaledDt * 3.8f);
            hurtPulse = Mathf.MoveTowards(hurtPulse, 0f, unscaledDt * 1.8f);
            strikeRecoil = Mathf.MoveTowards(strikeRecoil, 0f, unscaledDt * 4.5f);
        }

        private void ReportPlayerHurt(float amount)
        {
            float weight = Mathf.InverseLerp(6f, 34f, amount);
            hurtPulse = Mathf.Max(hurtPulse, Mathf.Lerp(.54f, .98f, weight));
            LastLightSfx.Play("hurt", Mathf.Lerp(.64f, .94f, weight), .11f);
            if (weight > .45f) LastLightSfx.Play("hurt_body", .30f, .09f);
            Shake(Mathf.Lerp(.52f, .95f, weight));
            combatAudioUntil = Time.unscaledTime + 3.0f;
        }

        private void PlayMiss()
        {
            bool heavy = Inventory.MainHand == Supply.Hammer;
            LastLightSfx.Play(heavy ? "swing_heavy" : "swing", heavy ? .56f : .43f);
        }

        private void PlaySurfaceContact(RaycastHit hit)
        {
            string step = FootstepKey(hit);
            string body = step == "step_wood" || step == "step_wood_stairs" ? "build_wood" :
                step == "step_stone" || step == "step_gravel" ? "hit_stone" : "step_grass";
            LastLightSfx.PlayAt(body, hit.point, .38f);
        }

        internal void BeginHarvest(Supply tool)
        {
            if (tool != Supply.Axe && tool != Supply.Hammer) return;
            lastAttackViewAt = float.NegativeInfinity;
            heldItem?.StartWork(tool);
        }

        private LastLightStrike BuildStrike(Vector3 point, Vector3 normal, bool plunge)
        {
            Supply hand = Inventory.MainHand;
            bool critical = Random.value < CritChance;
            float scale = plunge ? PlungeScale : 1f;
            if (critical) scale *= CritScale;
            float knockback = plunge ? PlungeKnockback : hand == Supply.Hammer ? 6.4f : hand == Supply.Axe ? 5.5f : 4.3f;
            if (critical && !plunge) knockback *= 1.6f;
            return new LastLightStrike
            {
                attacker = this,
                hand = hand,
                point = point,
                normal = normal,
                critical = critical,
                plunge = plunge,
                damageScale = scale,
                knockback = knockback
            };
        }

        /// <summary>Called by a target once it has resolved a strike, so feedback matches what actually happened.</summary>
        internal void ReportHit(LastLightStrike strike, LastLightSurface surface, bool weak, bool killed)
        {
            bool ranged = strike.lightDamage > 0f;
            if (ranged) lightContacts++;
            else meleeContacts++;
            bool heavy = strike.critical || strike.plunge || strike.chargedLight || weak || killed;
            string impact = (heavy ? HeavyHits : LightHits)[(int)surface];
            if (ranged)
                LastLightSfx.PlayAfter(impact, BoltFlight(Vector3.Distance(viewMotion.position, strike.point)), heavy ? .90f : .74f, strike.point);
            else
                LastLightSfx.PlayAt(impact, strike.point, heavy ? .88f : .72f, .028f);
            if (!hitFragments) hitFragments = LastLightWorldParticles.Create(transform, "命中碎屑");
            if (!hitSparks) hitSparks = LastLightWorldParticles.CreateImpactSparks(transform);
            LastLightWorldParticles.Strike(hitFragments, hitSparks, strike.point, strike.normal, surface, heavy, killed);
            combatAudioUntil = Time.unscaledTime + 2.8f;
            if (ranged)
            {
                if (heavy) Shake(killed ? .32f : .16f);
                return;
            }
            if (!strike.plunge) lastAttackViewAt = Time.unscaledTime - .135f;
            strikeRecoil = Mathf.Max(strikeRecoil, heavy ? .84f : .51f);
            Hitstop(killed ? HitstopKill : heavy ? HitstopHeavy : HitstopLight);
            Shake(killed ? .95f : heavy ? .65f : .32f);
        }

        private bool TryStartPlunge()
        {
            if (Flying || plunging || plungeSpent || climbing || controller.isGrounded) return false;
            if (HeightAboveGround() < PlungeMinHeight) return false;
            plunging = true;
            verticalSpeed = -PlungeSpeed;
            trackingFall = false;
            LastLightSfx.Play("swing_heavy", .55f);
            return true;
        }

        private void CancelPlunge()
        {
            plunging = false;
        }

        private float HeightAboveGround()
        {
            Vector3 foot = FootPosition();
            return Physics.Raycast(foot + Vector3.up * .1f, Vector3.down, out RaycastHit hit, 12f, ~0,
                QueryTriggerInteraction.Ignore) ? hit.distance - .1f : 0f;
        }

        private Vector3 FootPosition()
            => transform.TransformPoint(controller.center) - Vector3.up * (controller.height * .5f);

        private void ResolvePlunge()
        {
            plunging = false;
            plungeSpent = true;
            plungeLanded = true;
            verticalSpeed = 0f;
            trackingFall = false;

            Vector3 foot = FootPosition();
            int count = Physics.OverlapSphereNonAlloc(foot + Vector3.up * .6f, PlungeRadius, plungeHits, ~0,
                QueryTriggerInteraction.Ignore);
            plungeTargets.Clear();
            int landed = 0;
            for (int i = 0; i < count; i++)
            {
                var target = plungeHits[i].GetComponentInParent<LastLightActionTarget>();
                if (!target || !target.isActiveAndEnabled || !plungeTargets.Add(target)) continue;
                Vector3 point = plungeHits[i].bounds.center;
                Vector3 normal = (point - foot).normalized;
                target.Attack(BuildStrike(point, normal, true));
                landed++;
            }

            PlayFootfall(.79f);
            LastLightSfx.PlayAt("land_body", foot, .64f);
            Shake(landed > 0 ? 1.1f : .6f);
            if (landed > 0) Hitstop(HitstopHeavy);
            if (!plungeDust) plungeDust = LastLightWorldParticles.Create(transform, "下劈尘屑");
            LastLightWorldParticles.Burst(plungeDust, foot + Vector3.up * .05f, Vector3.up, true);
        }
    }
}
