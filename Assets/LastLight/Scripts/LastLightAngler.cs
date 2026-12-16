using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LastLight
{
    internal sealed class LastLightAngler : MonoBehaviour
    {
        internal const string Asset = "LastLightEncounters/Anglerfish/";
        private const float TelegraphSeconds = .9f;
        private const float BiteSeconds = .86f;
        private const float RecoverSeconds = 1.4f;
        private enum Phase { Hover, Telegraph, Bite, Recover }

        private LastLightPlayer player;
        private Terrain terrain;
        private Vector3 home, biteStart, biteDirection;
        private float safeBankZ;
        private float health = 70f, phaseStarted, exposedUntil, defeatedAt;
        private bool biteTested, alternate;
        private Phase phase;
        private Transform body;
        private LastLightHitReaction reaction;
        private SkinnedMeshRenderer skin;
        private Light lure;
        private MaterialPropertyBlock surface;
        private ParticleSystem impact, lureGlow;
        private LastLightObject reward;
        private ParticleSystem treasure;
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private readonly AnimationClipPlayable[] motions = new AnimationClipPlayable[3];
        private readonly AnimationClip[] clips = new AnimationClip[3];
        private readonly RaycastHit[] sight = new RaycastHit[8];

        internal bool Defeated { get; private set; }
        internal float CurrentHealth => Mathf.Max(health,0f);
        private float distanceRank;
        internal float FullHealth => Mathf.Round((152f)*(1f+.92f*distanceRank));
        internal bool RewardClaimed => reward && reward.completed;
        internal Vector4 LureLight
        {
            get
            {
                if (Defeated || !lure || lure.intensity <= .2f) return Vector4.zero;
                Vector3 point = lure.transform.position;
                return new Vector4(point.x, point.y, point.z, lure.intensity);
            }
        }
        internal float MistStrength => Defeated ? 1f - Mathf.SmoothStep(0f, 1f, (Time.time - defeatedAt) / 2.2f) : 1f;

        internal bool Initialize(LastLightPlayer owner, Terrain ground, GameObject prefab, float bankZ)
        {
            clips[0] = Resources.Load<AnimationClip>(Asset + "hover");
            clips[1] = Resources.Load<AnimationClip>(Asset + "bite-a");
            clips[2] = Resources.Load<AnimationClip>(Asset + "bite-b");
            if (!clips[0] || !clips[1] || !clips[2]) return false;
            player = owner; distanceRank=owner.DistanceRank(transform.position);
            terrain = ground;
            home = transform.position;
            safeBankZ = bankZ;

            var model = Instantiate(prefab, transform);
            body = model.transform;
            skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!skin) return false;
            Bounds bounds = skin.bounds;
            body.localScale *= 2.32f / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            body.position += transform.position - skin.bounds.center;
            var eye = Array.Find(skin.bones, bone => bone.name == "Bone.008_end_016");
            var marker = new GameObject("诱灯鱼灯须").transform;
            marker.SetParent(eye ? eye : transform, false);
            if (!eye) marker.localPosition = new Vector3(0f, .51f, .68f);
            lure = marker.gameObject.AddComponent<Light>();
            lure.type = LightType.Point;
            lure.range = 3.4f;
            lure.color = new Color(.96f, .69f, .28f);
            lure.intensity = .55f;
            lureGlow = LastLightWorldParticles.Create(marker, "游动假灯");
            if (lureGlow)
            {
                var glow = lureGlow.main;
                glow.loop = true;
                glow.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                glow.scalingMode = ParticleSystemScalingMode.Shape;
                glow.simulationSpace = ParticleSystemSimulationSpace.Local;
                glow.gravityModifier = 0f;
                glow.startSpeed = 0f;
                glow.startSize = .19f;
                glow.startLifetime = .24f;
                glow.startColor = new Color(1f, .77f, .39f, .96f);
                var emission = lureGlow.emission;
                emission.enabled = true;
                emission.rateOverTime = 14f;
                lureGlow.Play();
            }
            surface = new MaterialPropertyBlock();

            var hitbox = gameObject.AddComponent<SphereCollider>();
            hitbox.center = new Vector3(0f, .13f, .18f);
            hitbox.radius = .90f;
            gameObject.AddComponent<LastLightActionTarget>().Hit += ReceiveHit;
            impact = LastLightWorldParticles.Create(transform, "浅滩水光");
            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("Last Light angler bones");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, motions.Length);
            for (int i = 0; i < motions.Length; i++)
            {
                motions[i] = AnimationClipPlayable.Create(graph, clips[i]);
                graph.Connect(motions[i], 0, mixer, i);
            }
            AnimationPlayableOutput.Create(graph, "Angler bones", animator).SetSourcePlayable(mixer);
            graph.Play();
            reaction = LastLightHitReaction.Bind(body);
            ResetFight();
            return true;
        }

        internal void ResetFight()
        {
            reaction?.ResetPose();
            if (Defeated) return;
            phase = Phase.Hover;
            health = FullHealth;
            exposedUntil = 0f;
            transform.position = home;
            SetPose(0, 0f, 0f);
        }

        internal void ExposeByGuideLight()
        {
            if (!Defeated) exposedUntil = Time.time + 4f;
        }

        private void Update()
        {
            if (Defeated || Time.deltaTime <= 0f) return;
            Vector3 target = player.EncounterTarget;
            float distance = Vector3.Distance(target, home);
            if (distance > 25f) return;

            float now = Time.time;
            float elapsed = now - phaseStarted;
            bool close = InShallows(target);
            float reveal = Mathf.Max(
                1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.55f, 2.25f, distance)),
                Mathf.Max(HandLight(player.MainLantern), HandLight(player.OffhandLantern)));
            bool exposed = now < exposedUntil || phase == Phase.Recover;
            skin.enabled = reveal > .08f || exposed || phase != Phase.Hover;
            float pulse = .62f + .35f * Mathf.PerlinNoise(now * 1.35f, .58f);
            float light = phase == Phase.Telegraph || phase == Phase.Bite ? .12f : pulse;
            lure.intensity = exposed ? .27f : light;
            if (lureGlow)
            {
                var emission = lureGlow.emission;
                emission.enabled = light > .2f;
            }
            surface.SetColor("_EmissionColor", new Color(.50f, .49f, .29f) * lure.intensity);
            skin.SetPropertyBlock(surface);

            switch (phase)
            {
                case Phase.Hover:
                    Vector3 patrol = home + new Vector3(Mathf.Sin(now * .7f) * .88f, 0f, Mathf.Cos(now * .7f) * .61f);
                    patrol.y = Floor(patrol) + 1.22f + Mathf.Sin(now * 1.55f) * .12f;
                    SlideToward(patrol, 1.65f);
                    Face(close ? target : home + transform.forward + Vector3.right * Mathf.Sin(now) * .3f);
                    SetPose(0, 0f, 0f);
                    if (close && Vector3.Distance(transform.position, target) < 3.6f && !Blocked(transform.position, target))
                    {
                        phase = Phase.Telegraph;
                        phaseStarted = now;
                    }
                    break;
                case Phase.Telegraph:
                    Face(target);
                    SetPose(0, 0f, 0f);
                    if (elapsed < TelegraphSeconds) break;
                    phase = Phase.Bite;
                    phaseStarted = now;
                    alternate = !alternate;
                    biteStart = transform.position;
                    biteDirection = transform.forward;
                    biteTested = false;
                    break;
                case Phase.Bite:
                    float t = Mathf.Clamp01(elapsed / BiteSeconds);
                    Vector3 lunge = biteStart + biteDirection * (Mathf.Sin(t * Mathf.PI) * 1.63f);
                    lunge = home + Vector3.ClampMagnitude(lunge - home, 2.55f);
                    lunge.z = Mathf.Min(lunge.z, safeBankZ - .5f);
                    lunge.y = Floor(lunge) + 1.22f;
                    SlideToward(lunge, 6.4f);
                    SetPose(alternate ? 1 : 2, BiteClipTime(t), Mathf.Min(t * 9f, 1f));
                    if (!biteTested && t >= .47f)
                    {
                        biteTested = true;
                        Vector3 mouth = transform.position + transform.forward * .78f;
                        LastLightSfx.PlayAt("hit_water", mouth, .67f);
                        LastLightWorldParticles.Burst(impact, mouth, Vector3.up, false);
                        if (close && Vector3.Distance(mouth, target) < 1.35f && !Blocked(mouth, target))
                            player.TakeDamage((18f)*(1f+.48f*distanceRank));
                    }
                    if (t < 1f) break;
                    phase = Phase.Recover;
                    phaseStarted = now;
                    break;
                case Phase.Recover:
                    SetPose(alternate ? 1 : 2, BiteClipTime(1f),
                        1f - Mathf.SmoothStep(0f, 1f, elapsed / .48f));
                    if (elapsed >= RecoverSeconds) phase = Phase.Hover;
                    break;
            }
        }

        private float BiteClipTime(float progress)
        {
            // Source clips close the jaw at different timestamps.
            const float impactProgress = .47f;
            float start = alternate ? 1.66f : .99f;
            float contact = alternate ? 2.76f : 2.36f;
            float end = alternate ? 2.94f : 2.99f;
            return progress <= impactProgress
                ? Mathf.Lerp(start, contact, progress / impactProgress)
                : Mathf.Lerp(contact, end, (progress - impactProgress) / (1f - impactProgress));
        }

        private bool InShallows(Vector3 point) => point.z < safeBankZ &&
            (point - home).sqrMagnitude < 5.4f * 5.4f;

        private float HandLight(Vector4 light)
        {
            if (light.w <= .1f) return 0f;
            float range = Mathf.Min(5f, light.w);
            float distance = Vector3.Distance(transform.position, new Vector3(light.x, light.y, light.z));
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(range * .65f, range, distance));
        }

        private void Face(Vector3 target)
        {
            Vector3 direction = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
            if (direction.sqrMagnitude > .05f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 280f * Time.deltaTime);
        }

        private float Floor(Vector3 point) => terrain.SampleHeight(point) + terrain.transform.position.y;

        private void SlideToward(Vector3 to, float speed)
        {
            var next = Vector3.MoveTowards(transform.position, to, speed * Time.deltaTime);
            if (!Blocked(transform.position, next)) transform.position = next;
        }

        private bool Blocked(Vector3 origin, Vector3 target)
        {
            Vector3 delta = target - origin;
            int count = Physics.RaycastNonAlloc(origin, delta.normalized, sight, delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Transform contact = sight[i].transform;
                if (!contact.IsChildOf(transform) && !contact.IsChildOf(player.transform)) return true;
            }
            return false;
        }

        private void SetPose(int index, float seconds, float weight)
        {
            if (!graph.IsValid()) return;
            motions[0].SetTime(Time.time % clips[0].length);
            for (int i = 0; i < motions.Length; i++)
                mixer.SetInputWeight(i, i == 0 ? 1f - weight : i == index ? weight : 0f);
            if (index > 0) motions[index].SetTime(seconds);
            graph.Evaluate(0f);
        }

        private void ReceiveHit(LastLightStrike strike)
        {
            if (Defeated) return;
            bool open = phase == Phase.Recover || Time.time < exposedUntil;
            bool hitLure = (strike.point - lure.transform.position).sqrMagnitude < .5f * .5f;
            float multiplier = open ? (hitLure ? 1.75f : 1.45f) : .55f;
            health -= strike.DamageAgainst(LastLightSurface.Water) * multiplier;
            if (health > 0f && phase != Phase.Bite)
            {
                Vector3 away = Vector3.ProjectOnPlane(transform.position - strike.attacker.transform.position, Vector3.up);
                Vector3 next = transform.position + away.normalized * Mathf.Min(.46f, strike.knockback * .11f);
                if (InShallows(next) && !Blocked(transform.position, next)) transform.position = next;
            }
            if (health > 0f) reaction.Kick(strike, open, .88f);
            strike.attacker.ReportHit(strike, LastLightSurface.Water, open, health <= 0f);
            if (health > 0f) return;
            SetDefeated(false);
            player.RequestProgressSave();
        }

        internal void SetDefeated(bool claimed, bool restored = false)
        {
            if (Defeated) return;
            Defeated = true;
            defeatedAt = restored ? Time.time - 2.2f : Time.time;
            skin.enabled = true;
            lure.enabled = false;
            if (lureGlow) lureGlow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            surface.SetColor("_EmissionColor", Color.black);
            skin.SetPropertyBlock(surface);
            reaction?.ResetPose();
            if (graph.IsValid()) graph.Stop();
            GetComponent<LastLightActionTarget>().enabled=false;
            var pickup=GetComponent<SphereCollider>();
            pickup.center=Vector3.zero;
            pickup.radius=.43f;
            pickup.enabled=!claimed;
            transform.position = new Vector3(transform.position.x, Floor(transform.position) + .62f, transform.position.z);
            reward = gameObject.AddComponent<LastLightObject>();
            reward.kind = ObjectKind.AnglerReward;
            reward.label = "诱灯鱼留下的辉光";
            reward.completed = claimed;
            LastLightDeparture.Fade(body,restored,new Color(.26f,.96f,.82f));
            if (claimed) return;
            treasure=LastLightWorldParticles.Create(transform,"浅滩余辉");
            if (!treasure) return;
            var main=treasure.main;
            main.loop=true;
            main.playOnAwake=true;
            main.prewarm=true;
            main.maxParticles=22;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.68f,1.2f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(.045f,.19f);
            main.startSize=new ParticleSystem.MinMaxCurve(.064f,.17f);
            main.startColor=new ParticleSystem.MinMaxGradient(new Color(.37f,1f,.91f),new Color(1f,.89f,.42f));
            main.gravityModifier=-.027f;
            var shape=treasure.shape;
            shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.104f;
            var emission=treasure.emission;
            emission.enabled=true;emission.rateOverTime=20;
            treasure.Play();
        }

        internal bool TakeReward(LastLightPlayer from)
        {
            if (Defeated && reward && !RewardClaimed && from.Inventory.TryAdd(Supply.GlowShard, 2))
            {
                reward.completed = true;
                GetComponent<SphereCollider>().enabled=false;
                if (treasure) treasure.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                from.RequestProgressSave();
                LastLightSfx.Play("pickup", .62f);
                return true;
            }
            return false;
        }

        private void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
