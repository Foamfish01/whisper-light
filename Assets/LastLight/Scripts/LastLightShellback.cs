using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LastLight
{
    internal sealed class LastLightShellback : MonoBehaviour
    {
        private enum Pace { Idle, Windup, Leap, Exposed }
        private LastLightPlayer player;
        private Terrain terrain;
        private Transform body;
        private LastLightHitReaction reaction;
        private Vector3 hitVelocity;
        private CapsuleCollider hitbox;
        private Material shellIris;
        private float sparkTime;
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private readonly AnimationClipPlayable[] motion = new AnimationClipPlayable[3];
        private readonly AnimationClip[] clips = new AnimationClip[3];
        private readonly RaycastHit[] blocking = new RaycastHit[12];
        private LastLightGroundRing warning;
        private Vector3 home, leapStart, landing;
        private Pace state;
        private float health, stateAt, cooldown, guideUntil;
        private bool dealt;
        private const float LeapTime = .42f, WindupTime = .72f, RecoverTime = 1.40f;

        internal bool Defeated { get; private set; }
        internal float CurrentHealth => Mathf.Max(health,0f);
        private float distanceRank;
        internal float FullHealth => Mathf.Round((Variant > 0 ? 122f : 96f)*(1f+1.05f*distanceRank));
        internal float DefeatedAt { get; private set; }

        internal bool Initialize(LastLightPlayer owner, Terrain ground, GameObject prefab, AnimationClip idle,
            AnimationClip run, AnimationClip jump, int variant)
        {
            if (!prefab || !idle || !run || !jump) return false;
            player = owner; distanceRank=owner.DistanceRank(transform.position);
            terrain = ground;
            home = transform.position;
            Variant = variant;
            body = new GameObject("伏壳兽原始模型").transform;
            body.SetParent(transform, false);
            GameObject model = Instantiate(prefab, body);
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!skin) return false;
            var silk=Resources.Load<Shader>("LastLightMoonlit");
            if (silk && skin.sharedMaterial)
            {
                shellIris=new Material(silk){mainTexture=skin.sharedMaterial.mainTexture};
                shellIris.SetColor("_Edge",variant>0 ? new Color(.98f,.41f,.17f) : new Color(.18f,.8f,.64f));
                shellIris.SetColor("_Color",new Color(1.24f,1.22f,1.16f));
                shellIris.SetFloat("_Smooth",.39f);
                shellIris.SetFloat("_Aura",.27f);
                skin.sharedMaterial=shellIris;
            }
            Bounds bounds = skin.bounds;
            float span = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            model.transform.localScale *= (variant > 0 ? 1.90f : 1.58f) / Mathf.Max(.01f, span);
            bounds = skin.bounds;
            model.transform.position += transform.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("Shellback source animation");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, 3);
            clips[0] = idle; clips[1] = run; clips[2] = jump;
            for (int i = 0; i < motion.Length; i++)
            {
                motion[i] = AnimationClipPlayable.Create(graph, clips[i]);
                graph.Connect(motion[i], 0, mixer, i);
            }
            AnimationPlayableOutput.Create(graph, "Shellback", animator).SetSourcePlayable(mixer);
            graph.Play();
            hitbox = gameObject.AddComponent<CapsuleCollider>();
            hitbox.center = Vector3.up * .42f;
            hitbox.height = .90f;
            hitbox.radius = .38f;
            gameObject.AddComponent<LastLightActionTarget>().Hit += ReceiveHit;
            warning = new LastLightGroundRing(transform, ground, "伏壳兽扑击预警");
            reaction = LastLightHitReaction.Bind(body);
            ResetFight();
            return true;
        }

        private int Variant { get; set; }
        internal bool ExposeByGuideLight()
        {
            if (Defeated) return false;
            guideUntil = Time.time + 3.0f;
            return true;
        }

        internal void ResetFight()
        {
            reaction?.ResetPose();
            hitVelocity = Vector3.zero;
            if (Defeated) return;
            health = FullHealth;
            state = Pace.Idle;
            cooldown = stateAt = guideUntil = 0f;
            body.localPosition = Vector3.zero;
            transform.position = home;
            warning.Hide();
            Pose(0, 0f, 0f);
        }

        private void Update()
        {
            if (Defeated || Time.deltaTime <= 0f) return;
            float now = Time.time;
            Vector3 target = player.EncounterTarget;
            if ((target - home).sqrMagnitude > 33f * 33f)
            {
                if (state != Pace.Idle || (transform.position - home).sqrMagnitude > .08f) ResetFight();
                return;
            }
            if(shellIris) shellIris.SetVector("_State",new Vector4(
                state==Pace.Windup ? Mathf.Clamp01((now-stateAt)/WindupTime) : 0,
                state==Pace.Exposed || guideUntil>now ? 1:0, Mathf.Clamp01((sparkTime-now)*5f),0));
            Vector3 toward = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
            float distance = toward.magnitude;
            if (state != Pace.Idle && (Mathf.Abs(target.y - transform.position.y) > 3f ||
                (target - home).sqrMagnitude > 15f * 15f))
            {
                ResetFight();
                return;
            }

            if (hitVelocity.sqrMagnitude > .001f)
            {
                float dt = Mathf.Min(.05f, Time.deltaTime);
                Slide(hitVelocity * dt);
                hitVelocity = Vector3.MoveTowards(hitVelocity, Vector3.zero, 15f * dt);
                return;
            }

            switch (state)
            {
                case Pace.Idle:
                    if ((target - home).sqrMagnitude < 9f * 9f && distance > .10f && Clear(target))
                    {
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toward), 280f * Time.deltaTime);
                        if (distance < 4.2f && now >= cooldown)
                        {
                            leapStart = transform.position;
                            landing = LastLightPlayer.ForestGround(terrain, leapStart + toward.normalized * Mathf.Min(distance + .30f, 3.7f));
                            state = Pace.Windup;
                            stateAt = now;
                        }
                        else if (distance > 3.0f)
                        {
                            Slide(toward.normalized * (1.75f * Time.deltaTime));
                            Pose(1, now, 1f);
                            return;
                        }
                    }
                    else if ((transform.position - home).sqrMagnitude > .08f)
                    {
                        Vector3 returnStep = Vector3.ProjectOnPlane(home - transform.position, Vector3.up);
                        Slide(Vector3.ClampMagnitude(returnStep, 1.35f * Time.deltaTime));
                    }
                    Pose(0, now, 1f);
                    break;
                case Pace.Windup:
                    float t = Mathf.Clamp01((now - stateAt) / WindupTime);
                    warning.Show(landing, 1.04f, Color.Lerp(new Color(.78f,.44f,.16f,.42f), new Color(1f,.37f,.11f,.94f), t), .044f);
                    Pose(0, now, .5f);
                    if (t < 1f) return;
                    state = Pace.Leap;
                    dealt = false;
                    stateAt = now;
                    LastLightSfx.PlayAt("swing_heavy", transform.position, .52f);
                    break;
                case Pace.Leap:
                    float leap = Mathf.Clamp01((now - stateAt) / LeapTime);
                    Vector3 leapPoint = Vector3.Lerp(leapStart, landing, leap);
                    Slide(Vector3.ProjectOnPlane(leapPoint - transform.position, Vector3.up));
                    body.localPosition = Vector3.up * (Mathf.Sin(leap * Mathf.PI) * .44f);
                    Pose(2, leap, 0f);
                    if (!dealt && leap >= .62f && (player.EncounterTarget - transform.position - Vector3.up * .38f).sqrMagnitude < 1.30f * 1.30f &&
                        Clear(player.EncounterTarget))
                    {
                        dealt = true;
                        player.TakeDamage((Variant > 0 ? 18f : 14f)*(1f+.48f*distanceRank));
                    }
                    if (leap < 1f) return;
                    body.localPosition = Vector3.zero;
                    warning.Hide();
                    state = Pace.Exposed;
                    stateAt = now;
                    break;
                case Pace.Exposed:
                    Pose(0, now, .36f);
                    if (now - stateAt >= RecoverTime)
                    {
                        state = Pace.Idle;
                        cooldown = now + .65f;
                    }
                    break;
            }
        }

        private bool Clear(Vector3 target)
        {
            Vector3 eye = transform.position + Vector3.up * .48f;
            Vector3 delta = target - eye;
            return !Physics.Raycast(eye, delta.normalized, out RaycastHit hit, delta.magnitude, ~0,
                QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(player.transform);
        }

        private void Slide(Vector3 step)
        {
            float length = step.magnitude;
            if (length <= .001f) return;
            int count = Physics.SphereCastNonAlloc(transform.position + Vector3.up * .46f, .31f,
                step / length, blocking, length + .035f, ~0, QueryTriggerInteraction.Ignore);
            if (count == blocking.Length) return;
            for (int i = 0; i < count; i++)
                if (!blocking[i].transform.IsChildOf(transform))
                    length = Mathf.Min(length, Mathf.Max(0f, blocking[i].distance - .035f));
            Vector3 next = LastLightPlayer.ForestGround(terrain, transform.position + step.normalized * length);
            if (Mathf.Abs(next.y - transform.position.y) < .38f) transform.position = next;
        }

        private void Pose(int mode, float phase, float speed)
        {
            if (!graph.IsValid()) return;
            for (int i = 0; i < motion.Length; i++) mixer.SetInputWeight(i, i == mode ? 1f : 0f);
            motion[mode].SetTime(mode == 2 ? phase * clips[mode].length :
                Mathf.Repeat(phase * speed, Mathf.Max(.01f, clips[mode].length)));
            graph.Evaluate(0);
        }

        private void ReceiveHit(LastLightStrike strike)
        {
            if (Defeated) return;
            sparkTime=Time.time+.16f;
            if (strike.chargedLight) {
                guideUntil = Mathf.Max(guideUntil, Time.time + 1.8f);
                player.BreakBellDrain(this);
            }
            bool open = state == Pace.Exposed || Time.time < guideUntil;
            bool crush = strike.lightDamage <= 0f && strike.hand == Supply.Hammer;
            health -= strike.DamageAgainst(LastLightSurface.Stone) * (open ? 1.5f : crush ? .91f : .59f);
            bool killed = health <= 0f;
            if (!killed && (state == Pace.Idle || state == Pace.Exposed))
            {
                Vector3 away = Vector3.ProjectOnPlane(transform.position - strike.attacker.transform.position, Vector3.up);
                hitVelocity = away.normalized * Mathf.Min(4.2f, strike.knockback * (open ? 1f : .56f));
            }
            if (!killed) reaction.Kick(strike, open, .8f);
            strike.attacker.ReportHit(strike, LastLightSurface.Stone, open, killed);
            if (!killed) return;
            SetDefeated(false);
            player.RequestProgressSave();
        }

        internal void SetDefeated(bool loaded)
        {
            if (Defeated) return;
            Defeated = true;
            if (!loaded) LastLightDeparture.Scatter(transform.position + Vector3.up*.45f,new Color(.53f,.88f,1f));
            DefeatedAt = loaded ? Time.time - 3f : Time.time;
            warning.Hide();
            hitbox.enabled = false;
            body.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (shellIris) Destroy(shellIris);
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
