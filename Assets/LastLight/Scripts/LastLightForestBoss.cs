using UnityEngine;

namespace LastLight
{
    internal sealed class LastLightForestBoss : MonoBehaviour
    {
        private enum Phase { Idle, Windup, Charge, ClawWindup, ClawSwing, AirWindup, Airborne, Recover }
        private float distanceRank;
        private float MaxHealth => Mathf.Round((310f)*(1f+.92f*distanceRank));
        private const float FlightTime = 1.16f;
        private const float LandingRadius = 2.15f;
        private const float WindupTime = 1.05f;
        private const float RecoverTime = 2.15f;
        private const float ChargeSpeed = 12.5f;
        private readonly RaycastHit[] hits = new RaycastHit[12];
        private LastLightPlayer player;
        private Terrain terrain;
        private Transform body;
        private LastLightHitReaction reaction;
        private Material stone;
        private CapsuleCollider hitbox;
        private ParticleSystem impact;
        private Light tell;
        private Vector3 home;
        private Quaternion homeRotation;
        private Vector3 chargeDirection;
        private Vector3 launchPoint;
        private Vector3 landingPoint;
        private LastLightGroundRing landingWarning;
        private int attacks;
        private Phase phase;
        private float health;
        private float phaseEnds;
        private float revealedUntil;
        private float sparkUntil;
        private bool engaged;

        internal bool Defeated { get; private set; }
        internal float CurrentHealth => Mathf.Max(health,0f);
        internal float FullHealth => MaxHealth;

        internal void Initialize(LastLightPlayer owner, Terrain ground, GameObject model, string asset)
        {
            player = owner; distanceRank=owner.DistanceRank(transform.position);
            terrain = ground;
            home = transform.position;
            homeRotation = transform.rotation;
            var pivot = new GameObject("石像姿态");
            body = pivot.transform;
            body.SetParent(transform, false);
            var visual = Instantiate(model, body);
            visual.transform.localRotation = Quaternion.Euler(0f, -45f, 0f);
            var renderers = visual.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            visual.transform.localScale *= 2.32f / bounds.size.y;
            bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            visual.transform.position += transform.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

            stone = new Material(Shader.Find("Standard"));
            stone.mainTexture = Resources.Load<Texture2D>(asset + "albedo");
            stone.SetTexture("_BumpMap", Resources.Load<Texture2D>(asset + "normal"));
            stone.SetFloat("_Glossiness", .18f);
            stone.EnableKeyword("_NORMALMAP");
            stone.EnableKeyword("_EMISSION");
            foreach (var renderer in renderers) renderer.sharedMaterial = stone;

            hitbox = gameObject.AddComponent<CapsuleCollider>();
            hitbox.height = 2.1f;
            hitbox.radius = .57f;
            hitbox.center = Vector3.up * 1.06f;
            gameObject.AddComponent<LastLightActionTarget>().Hit += ReceiveHit;
            impact = LastLightWorldParticles.Create(transform, "石屑");
            landingWarning = new LastLightGroundRing(transform, ground, "扑击落点预警");

            tell = new GameObject("缠灯兽战斗预兆").AddComponent<Light>();
            tell.transform.SetParent(transform, false);
            tell.transform.localPosition = Vector3.up * 1.24f + Vector3.forward * .77f;
            tell.type = LightType.Point;
            tell.range = 2.7f;
            tell.enabled = false;
            reaction = LastLightHitReaction.Bind(body);
            ResetFight();
        }

        internal void ResetFight()
        {
            reaction?.ResetPose();
            if (Defeated) return;
            health = MaxHealth;
            transform.SetPositionAndRotation(home, homeRotation);
            body.localPosition = Vector3.zero;
            body.localRotation = Quaternion.identity;
            engaged = false;
            revealedUntil = sparkUntil = 0f;
            phase = Phase.Idle;
            phaseEnds = 0f;
            attacks = 0;
            landingWarning.Hide();
            tell.enabled = false;
            stone.SetColor("_EmissionColor", Color.black);
        }

        internal void LightFromSide()
        {
            if (!Defeated && Time.time >= revealedUntil) revealedUntil = Time.time + 4.8f;
        }

        private void Update()
        {
            if (Defeated || !player.ForestChallengeOpen || Time.deltaTime <= 0f) return;
            float now = Time.time;
            Vector3 target = player.EncounterTarget;
            Vector3 toward = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
            if (!engaged)
            {
                if (toward.sqrMagnitude > 100f || Mathf.Abs(target.y - transform.position.y) > 3f ||
                    !CanSee(target)) return;
                engaged = true;
            }

            if (Vector3.Distance(player.transform.position, home) > 20f)
            {
                ResetFight();
                return;
            }

            switch (phase)
            {
                case Phase.Idle:
                    if (toward.sqrMagnitude > .04f) Turn(toward);
                    if (toward.magnitude <= 9f && CanSee(target)) SelectAttack(now, target, toward.magnitude);
                    else if (toward.sqrMagnitude > 4f)
                        Move(transform.forward * (Time.deltaTime * 2.8f), false);
                    break;
                case Phase.Windup:
                    if (phaseEnds - now > .3f && toward.sqrMagnitude > .04f) Turn(toward);
                    if (now >= phaseEnds)
                    {
                        chargeDirection = transform.forward;
                        phase = Phase.Charge;
                        phaseEnds = now + .69f;
                    }
                    break;
                case Phase.Charge:
                    if (now >= phaseEnds || !Move(chargeDirection * (Time.deltaTime * ChargeSpeed), true))
                    {
                        if (!engaged) return;
                        Recover(now, RecoverTime);
                    }
                    break;
                case Phase.ClawWindup:
                    if (phaseEnds - now > .22f && toward.sqrMagnitude > .04f) Turn(toward);
                    if (now < phaseEnds) break;
                    phase = Phase.ClawSwing;
                    phaseEnds = now + .29f;
                    if (toward.magnitude <= 2.8f && Mathf.Abs(target.y - transform.position.y - 1f) < 1.35f
                        && Vector3.Dot(toward.normalized, transform.forward) > .43f && CanSee(target))
                        player.TakeDamage((20f)*(1f+.48f*distanceRank));
                    if (!engaged) return;
                    LastLightSfx.PlayAt("swing_heavy", transform.position + transform.forward, .68f);
                    LastLightWorldParticles.Burst(impact, transform.position + transform.forward + Vector3.up * 1.1f,
                        transform.right, false);
                    break;
                case Phase.ClawSwing:
                    if (now >= phaseEnds) Recover(now, .98f);
                    break;
                case Phase.AirWindup:
                    if (now >= phaseEnds)
                    {
                        phase = Phase.Airborne;
                        phaseEnds = now + FlightTime;
                    }
                    break;
                case Phase.Airborne:
                    AdvancePounce(now, target);
                    if (!engaged) return;
                    break;
                case Phase.Recover:
                    if (now >= phaseEnds) phase = Phase.Idle;
                    break;
            }

            AnimatePose(now);
            bool exposed = phase == Phase.Recover || revealedUntil > now;
            tell.enabled = exposed || phase != Phase.Idle;
            tell.color = exposed ? new Color(.30f, .71f, 1f) : new Color(1f, .41f, .12f);
            tell.intensity = exposed ? .95f : .8f + Mathf.Sin(now * 7f) * .17f;
            stone.SetColor("_EmissionColor", sparkUntil > now ? new Color(.40f, .20f, .08f) : Color.black);
        }

        private void SelectAttack(float now, Vector3 target, float distance)
        {
            attacks++;
            if (distance <= 2.6f && attacks % 3 != 0)
            {
                phase = Phase.ClawWindup;
                phaseEnds = now + .59f;
                return;
            }
            if (attacks % 2 == 0 && LockPounce(target))
            {
                phase = Phase.AirWindup;
                phaseEnds = now + .88f;
                Vector3 aim = landingPoint - launchPoint;
                aim.y = 0f;
                transform.rotation = Quaternion.LookRotation(aim);
                landingWarning.Show(landingPoint, LandingRadius, new Color(1f, .53f, .23f, .64f), .085f);
                return;
            }
            phase = Phase.Windup;
            phaseEnds = now + WindupTime;
        }

        private bool LockPounce(Vector3 target)
        {
            launchPoint = transform.position;
            Vector3 step = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(target - launchPoint, Vector3.up), 8.3f);
            if (step.sqrMagnitude < .55f) step = transform.forward * 1.15f;
            int count = Physics.SphereCastNonAlloc(launchPoint + Vector3.up, .53f, step.normalized,
                hits, step.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Transform obstacle = hits[i].transform;
                if (!obstacle.IsChildOf(transform) && !obstacle.IsChildOf(player.transform)) return false;
            }
            landingPoint = LastLightPlayer.ForestGround(terrain, launchPoint + step);
            return (landingPoint - home).sqrMagnitude < 145f && Mathf.Abs(landingPoint.y - launchPoint.y) < 2.3f;
        }

        private void AdvancePounce(float now, Vector3 target)
        {
            float t = 1f - Mathf.Clamp01((phaseEnds - now) / FlightTime);
            float approach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.21f, 1f, t));
            transform.position = Vector3.Lerp(launchPoint, landingPoint, approach)
                + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 3.45f);
            if (now < phaseEnds) return;
            Vector3 delta = target - landingPoint;
            if (new Vector2(delta.x, delta.z).magnitude <= LandingRadius && delta.y < 2.22f
                && delta.y > -.3f && CanSee(target))
                player.TakeDamage((34f)*(1f+.48f*distanceRank));
            if (engaged) Recover(now, 1.72f);
        }

        private void Recover(float now, float duration)
        {
            phase = Phase.Recover;
            phaseEnds = now + duration;
            landingWarning.Hide();
            LastLightWorldParticles.Burst(impact, transform.position + Vector3.up * .15f, Vector3.up, false);
        }

        private void AnimatePose(float now)
        {
            Vector3 pose = Vector3.zero;
            float shift = 0f;
            switch (phase)
            {
                case Phase.Windup: pose.x = Mathf.Lerp(7f, 25f, 1f - (phaseEnds - now) / WindupTime); shift = -.24f; break;
                case Phase.Charge: pose.x = 22f; shift = -.19f; break;
                case Phase.ClawWindup: pose = new Vector3(-12f, -42f, 7f); shift = -.12f; break;
                case Phase.ClawSwing: pose = new Vector3(21f, 53f, -9f); break;
                case Phase.AirWindup: pose.x = 20f; shift = -.36f; break;
                case Phase.Airborne:
                    float t = 1f - Mathf.Clamp01((phaseEnds - now) / FlightTime);
                    pose.x = Mathf.Lerp(-27f, 39f, Mathf.SmoothStep(0f, 1f, t));
                    pose.z = Mathf.Sin(t * Mathf.PI * 2f) * 9f;
                    break;
                case Phase.Recover: pose.x = 24f; shift = -.27f; break;
            }
            float blend = 1f - Mathf.Exp(-Time.deltaTime * 15f);
            body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(pose), blend);
            body.localPosition = Vector3.Lerp(body.localPosition, Vector3.up * shift, blend);
        }

        private void Turn(Vector3 direction)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
                Time.deltaTime * 330f);
        }

        private bool CanSee(Vector3 target)
        {
            Vector3 eye = transform.position + Vector3.up * 1.12f;
            Vector3 toTarget = target - eye;
            int count = Physics.RaycastNonAlloc(eye, toTarget.normalized, hits, toTarget.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Transform obstacle = hits[i].transform;
                if (!obstacle.IsChildOf(transform) && !obstacle.IsChildOf(player.transform)) return false;
            }
            return true;
        }

        private bool Move(Vector3 step, bool charge)
        {
            if (step.sqrMagnitude < .000001f) return true;
            Vector3 start = transform.position;
            Vector3 next = LastLightPlayer.ForestGround(terrain, start + step);
            if (Mathf.Abs(next.y - start.y) > step.magnitude * .83f + .05f ||
                (next - home).sqrMagnitude > 144f) return false;

            int count = Physics.SphereCastNonAlloc(start + Vector3.up * 1.05f, .49f,
                step.normalized, hits, step.magnitude + .10f, ~0, QueryTriggerInteraction.Ignore);
            float closest = float.MaxValue;
            Transform blocker = null;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].transform.IsChildOf(transform) || hits[i].distance >= closest) continue;
                closest = hits[i].distance;
                blocker = hits[i].transform;
            }
            if (blocker)
            {
                if (charge && blocker.IsChildOf(player.transform)) player.TakeDamage((27f)*(1f+.48f*distanceRank));
                return false;
            }

            transform.position = next;
            return true;
        }

        private void ReceiveHit(LastLightStrike strike)
        {
            if (Defeated || !player.ForestChallengeOpen) return;
            LastLightPlayer attacker = strike.attacker;
            float side = Vector3.Dot(transform.forward,
                Vector3.ProjectOnPlane(attacker.transform.position - transform.position, Vector3.up).normalized);
            bool weak = phase == Phase.Recover || revealedUntil > Time.time && side < .42f;
            health -= strike.DamageAgainst(LastLightSurface.Stone) * (weak ? 1.45f : .27f);
            bool killed = health <= 0f;
            sparkUntil = Time.time + (strike.critical ? .32f : .18f);
            if (!killed && phase == Phase.Recover)
            {
                Vector3 away = Vector3.ProjectOnPlane(transform.position - attacker.transform.position, Vector3.up);
                Move(away.normalized * Mathf.Min(.29f, strike.knockback * .055f), false);
            }
            if (!killed) reaction.Kick(strike, weak, weak ? .72f : .32f);
            attacker.ReportHit(strike, LastLightSurface.Stone, weak, killed);
            if (!killed) return;
            SetDefeated();
            attacker.RequestProgressSave();
        }

        internal void SetDefeated(bool restored = false)
        {
            if (Defeated) return;
            Defeated = true;
            landingWarning.Hide();
            transform.position = LastLightPlayer.ForestGround(terrain, transform.position);
            hitbox.enabled = false;
            tell.enabled = false;
            stone.SetColor("_EmissionColor", Color.black);
            reaction?.ResetPose();
            LastLightDeparture.Fade(body,restored,new Color(1f,.58f,.17f));
        }

        private void OnDestroy()
        {
            if (stone) Destroy(stone);
        }
    }
}
