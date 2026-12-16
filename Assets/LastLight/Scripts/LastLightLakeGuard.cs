using UnityEngine;

namespace LastLight
{
    internal sealed class LastLightLakeGuard : MonoBehaviour
    {
        private enum State { Dormant, Windup, Wave, Vulnerable }
        private const float Warning = 1.24f;
        private const float Range = 11f;
        private LastLightPlayer player;
        private Transform visual;
        private LastLightHitReaction reaction;
        private Collider hitbox;
        private State state;
        private float end, health, waveRadius, exposedUntil;
        private bool handledWave;
        private LastLightGroundRing ring;
        private Light glow;
        private AudioSource toll;
        private AudioClip bell;
        private readonly RaycastHit[] sightHits = new RaycastHit[10];

        internal bool Defeated { get; private set; }
        internal float CurrentHealth => Mathf.Max(health,0f);
        private float distanceRank;
        internal float FullHealth => Mathf.Round((270f)*(1f+.92f*distanceRank));
        internal bool Vulnerable => state == State.Vulnerable || Time.time < exposedUntil;

        internal void Initialize(LastLightPlayer owner, Terrain ground)
        {
            player = owner; distanceRank=owner.DistanceRank(transform.position);
            Transform model = transform.GetChild(0);
            visual = new GameObject("守卫动作枢轴").transform;
            visual.SetParent(transform, false);
            model.SetParent(visual, true);
            hitbox = GetComponent<Collider>();
            gameObject.AddComponent<LastLightActionTarget>().Hit += ReceiveHit;
            ring = new LastLightGroundRing(transform, ground, "湖岸冲击波");
            glow = new GameObject("沉钟光芒").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0f, 1.45f, -.56f);
            glow.type = LightType.Point;
            glow.range = 5.7f;
            toll = gameObject.AddComponent<AudioSource>();
            toll.playOnAwake = false;
            toll.spatialBlend = .88f;
            toll.minDistance = 2.4f;
            toll.maxDistance = 24f;
            toll.volume = .50f;
            reaction = LastLightHitReaction.Bind(visual);
            ResetFight();
        }

        internal void ResetFight()
        {
            reaction?.ResetPose();
            if (Defeated) return;
            state = State.Dormant;
            health = FullHealth;
            exposedUntil = waveRadius = 0f;
            ring.Hide();
            glow.enabled = false;
            visual.localRotation = Quaternion.identity;
        }

        internal void ExposeByGuideLight()
        {
            if (!Defeated) exposedUntil = Time.time + 4f;
        }

        private void Update()
        {
            if (Defeated || Time.deltaTime <= 0f) return;
            Vector3 target = player.EncounterTarget;
            Vector3 offset = target - transform.position;
            float distance = new Vector2(offset.x, offset.z).magnitude;
            if (distance > 23f || Mathf.Abs(offset.y) > 8f)
            {
                if (state != State.Dormant) ResetFight();
                return;
            }

            float now = Time.time;
            switch (state)
            {
                case State.Dormant:
                    if (distance <= 10.6f && !Blocked(target))
                    {
                        BeginWindup(now);
                    }
                    break;
                case State.Windup:
                    float charge = 1f - Mathf.Clamp01((end - now) / Warning);
                    ring.Show(transform.position, .9f + charge * 1.35f,
                        new Color(.37f, .76f, 1f, .26f + charge * .33f), .125f);
                    if (now >= end)
                    {
                        state = State.Wave;
                        waveRadius = .65f;
                        handledWave = false;
                        var warningBell = Bell();
                        if (warningBell) toll.PlayOneShot(warningBell, .85f);
                    }
                    break;
                case State.Wave:
                    AdvanceWave(distance, now);
                    break;
                case State.Vulnerable:
                    if (now >= end) BeginWindup(now);
                    break;
            }

            bool open = Vulnerable;
            glow.enabled = state != State.Dormant || open;
            glow.color = open ? new Color(1f, .76f, .42f) : new Color(.29f, .71f, 1f);
            glow.intensity = open ? 1.5f : .7f + Mathf.Sin(now * 7.5f) * .26f;
            var pose = Quaternion.Euler(state == State.Wave ? 12f : state == State.Windup ? -13f : 0f,
                0f, state == State.Vulnerable ? -12f : 0f);
            visual.localRotation = Quaternion.Slerp(visual.localRotation, pose, Time.deltaTime * 8f);
        }

        private void BeginWindup(float now)
        {
            state = State.Windup;
            end = now + Warning;
            var attackBell = Bell();
            if (attackBell) toll.PlayOneShot(attackBell, .36f);
        }

        private void AdvanceWave(float distance, float now)
        {
            float previous = waveRadius;
            waveRadius = Mathf.Min(Range, waveRadius + Time.deltaTime * 8.8f);
            ring.Show(transform.position, waveRadius, new Color(.39f, .74f, 1f, .68f), .18f);
            if (!handledWave && distance >= previous - .53f && distance <= waveRadius + .45f)
            {
                handledWave = true;
                if (player.NearWaveSurface(out Vector3 floor) && !Blocked(floor + Vector3.up * .55f))
                    player.TakeDamage((28f)*(1f+.48f*distanceRank));
                if (state == State.Dormant) return;
            }

            if (waveRadius < Range) return;
            ring.Hide();
            state = State.Vulnerable;
            end = now + 2.25f;
        }

        private bool Blocked(Vector3 target)
        {
            Vector3 origin = transform.position + Vector3.up * .96f;
            Vector3 delta = target - origin;
            int count = Physics.RaycastNonAlloc(origin, delta.normalized, sightHits, delta.magnitude,
                ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var item = sightHits[i].transform;
                if (!item.IsChildOf(transform) && !item.IsChildOf(player.transform)
                    && !(sightHits[i].collider is TerrainCollider)) return true;
            }
            return false;
        }

        private void ReceiveHit(LastLightStrike strike)
        {
            if (Defeated) return;
            if (state == State.Dormant) BeginWindup(Time.time);
            bool weak = Vulnerable;
            LastLightPlayer attacker = strike.attacker;
            health -= strike.DamageAgainst(LastLightSurface.Metal) * (weak ? 1.40f : .22f);
            bool killed = health <= 0f;
            if (health > 0f) reaction.Kick(strike, weak, weak ? .54f : .26f);
            attacker.ReportHit(strike, weak ? LastLightSurface.Stone : LastLightSurface.Metal, weak, killed);
            if (!killed) return;
            SetDefeated();
            attacker.RequestProgressSave();
        }

        internal void SetDefeated(bool restored = false)
        {
            if (Defeated) return;
            Defeated = true;
            hitbox.enabled = false;
            ring.Hide();
            glow.enabled = false;
            toll.Stop();
            reaction?.ResetPose();
            LastLightDeparture.Fade(visual,restored,new Color(.26f,.86f,1f));
        }

        private AudioClip Bell() => bell ? bell : bell = LastLightSfx.Clip("tower_bell");
    }
}
