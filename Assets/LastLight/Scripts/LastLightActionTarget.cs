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
