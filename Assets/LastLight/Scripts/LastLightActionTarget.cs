using UnityEngine;
using UnityEngine.Events;

namespace LastLight
{
    internal enum LastLightSurface { Mist, Stone, Metal, Water }

    /// <summary>One resolved strike, built by the player and consumed by whatever it hits.</summary>
    internal struct LastLightStrike
    {
        internal LastLightPlayer attacker;
        internal Vector3 point;
        internal Vector3 normal;
        internal bool critical;
        internal bool plunge;
        internal float damageScale;
        internal float lightDamage;
        internal bool chargedLight;
        // Snapshot the main hand at impact. Bolts keep their own damage regardless of equipment.
        internal Supply hand;
        internal float DamageAgainst(LastLightSurface surface)
        {
            if (lightDamage > 0f) return lightDamage * damageScale;
            bool hard = surface == LastLightSurface.Stone || surface == LastLightSurface.Metal;
            float amount = hand switch
            {
                Supply.Axe => hard ? 16f : 22f,
                Supply.Hammer => hard ? 25f : 16f,
                Supply.Lantern => 12f,
                Supply.GlowShard => 14f,
                Supply.Wood => 6f,
                Supply.Stone => 9f,
                Supply.CampfireKit => 7f,
                Supply.HangingLampKit => 10f,
                Supply.BeaconKit => 11f,
                _ => 4f
            };
            return amount * damageScale;
        }
        internal float knockback;
    }

    [DisallowMultipleComponent]
    public sealed class LastLightActionTarget : MonoBehaviour
    {
        public UnityEvent<LastLightPlayer> onAttack = new UnityEvent<LastLightPlayer>();
        public UnityEvent<LastLightPlayer> onGatherOrBreak = new UnityEvent<LastLightPlayer>();

        // Each enemy already installs one action target. Bind once, never scan the scene per eye.
        private static readonly System.Collections.Generic.List<LastLightActionTarget> threats =
            new System.Collections.Generic.List<LastLightActionTarget>(80);
        private System.Func<bool> hostile;
        internal bool Hostile => isActiveAndEnabled && hostile != null && hostile();

        private void OnEnable()
        {
            if (TryGetComponent<LastLightSunbird>(out var phoenix)) hostile=()=>phoenix && phoenix.Fighting;
            else if (TryGetComponent<LastLightWisp>(out var mist)) hostile = () => mist && !mist.Defeated;
            else if (TryGetComponent<LastLightDrift>(out var drift)) hostile = () => drift && drift.Alive;
            else if (TryGetComponent<LastLightShellback>(out var shell)) hostile = () => shell && !shell.Defeated;
            else if (TryGetComponent<LastLightDuskGuardian>(out var dusk)) hostile = () => dusk && !dusk.Defeated && !dusk.Restored;
            else if (TryGetComponent<LastLightLakeGuard>(out var lake)) hostile = () => lake && !lake.Defeated;
            else if (TryGetComponent<LastLightForestBoss>(out var boss)) hostile = () => boss && !boss.Defeated;
            else if (TryGetComponent<LastLightTideKeeper>(out var tide)) hostile = () => tide && !tide.Defeated;
            else if (TryGetComponent<LastLightAngler>(out var angler)) hostile = () => angler && !angler.Defeated;
            if (hostile != null) threats.Add(this);
        }

        private void OnDisable()
        {
            if (hostile != null) threats.Remove(this);
            hostile = null;
        }

        internal static LastLightActionTarget Nearest(Vector3 observer)
        {
            LastLightActionTarget best = null;
            float nearest = float.PositiveInfinity;
            foreach (var target in threats)
            {
                if (!target || !target.Hostile) continue;
                float squared = (target.transform.position - observer).sqrMagnitude;
                if (squared >= nearest) continue;
                nearest = squared;
                best = target;
            }
            return best;
        }

        internal event System.Action<LastLightStrike> Hit;

        internal void Attack(LastLightStrike strike)
        {
            Hit?.Invoke(strike);
            onAttack.Invoke(strike.attacker);
        }
        internal bool StrikeWithLight(LastLightStrike strike)
        {
            if (!isActiveAndEnabled || Hit == null) return false;
            Hit.Invoke(strike);
            return true;
        }

        internal void GatherOrBreak(LastLightPlayer player) => onGatherOrBreak.Invoke(player);
    }
}
