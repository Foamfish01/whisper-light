using UnityEngine;

namespace LastLight
{
    // A separate pivot lets the original skeletal animations and boss telegraphs continue underneath.
    internal sealed class LastLightHitReaction : MonoBehaviour
    {
        private Vector3 impulse;
        private float start, strength;
        private const float Duration = .31f;

        internal static LastLightHitReaction Bind(Transform model)
        {
            var pivot = new GameObject("受击动作层").transform;
            pivot.SetParent(model.parent, false);
            model.SetParent(pivot, false);
            var reaction = pivot.gameObject.AddComponent<LastLightHitReaction>();
            reaction.enabled = false;
            return reaction;
        }

        internal void Kick(LastLightStrike strike, bool strong, float response)
        {
            Vector3 away = Vector3.ProjectOnPlane(transform.position - strike.attacker.transform.position, Vector3.up);
            if (away.sqrMagnitude < .001f) away = -strike.normal;
            impulse = transform.parent.InverseTransformDirection(away.normalized);
            strength = response * (strong || strike.critical || strike.chargedLight || strike.plunge ? 1.38f : 1f);
            start = Time.time;
            enabled = true;
        }

        internal void ResetPose()
        {
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            enabled = false;
        }

        private void LateUpdate()
        {
            float t = (Time.time - start) / Duration;
            if (t >= 1f) { ResetPose(); return; }
            float kick = Mathf.Sin(t * 5.8f) * (1f-t) * (1f-t) * 1.6f * strength;
            transform.localPosition = (impulse * .095f + Vector3.up * .032f) * kick;
            transform.localRotation = Quaternion.AngleAxis(13f * kick, Vector3.Cross(Vector3.up, impulse));
        }
    }
}
