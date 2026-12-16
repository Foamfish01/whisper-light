using UnityEngine;

namespace LastLight
{
    internal sealed class LastLightWisp : MonoBehaviour
    {
        private float distanceRank;
        private float MaxHealth => Mathf.Round((109f)*(1f+1.05f*distanceRank));
        private const float HoverHeight = 1.03f;
        private const float AttackRange = 1.52f;
        private const float AttackWindup = 0.66f;
        private const float LungeDuration = .22f;
        private const float Leash = 11f;
        private readonly Material[] palette = new Material[3];
        private readonly RaycastHit[] motionHits = new RaycastHit[10];
        private Vector3 knockback;
        private float staggerUntil;
        private LastLightPlayer player;
        private Terrain terrain;
        private Transform body;
        private LastLightHitReaction reaction;
        private Collider hitbox;
        private Vector3 home;
        private float health;
        private float strikeAt;
        private float cooldownUntil;
        private float lungeUntil;
        private float flashUntil;
        private float revealedUntil;
        private bool pursuing, roamer;
        private float roamPhase, nextRetreatSound;
        internal void PatrolArc(float phase) { roamer=true; roamPhase=phase; }
        private bool critFlash;

        internal bool Defeated { get; private set; }
        internal float CurrentHealth => Mathf.Max(health,0f);
        internal float FullHealth => MaxHealth;
        internal float DefeatedAt { get; private set; }

        internal void Initialize(LastLightPlayer owner, Terrain ground, GameObject source)
        {
            player = owner; distanceRank=owner.DistanceRank(transform.position);
            terrain = ground;
            home = transform.position;
            body = Instantiate(source, transform).transform;
            body.localScale *= .92f;
            body.name = "Wisp Soul";
            var shader = Resources.Load<Shader>("LastLightMoonlit");
            if (!shader) shader=Shader.Find("Standard");
            if (shader)
            {
                bool violet=Mathf.Sin(home.x*.13f+home.z*.29f)<-.15f;
                Color soul=violet ? new Color(.48f,.32f,1f) : new Color(.08f,.84f,.87f);
                palette[0]=CreateMaterial(shader,violet ? new Color(.22f,.15f,.45f) : new Color(.066f,.275f,.375f),soul*.064f);
                palette[1]=CreateMaterial(shader,violet ? new Color(.084f,.06f,.18f) : new Color(.038f,.077f,.165f),soul*.014f);
                palette[2]=CreateMaterial(shader,new Color(1,.67f,.36f),new Color(.72f,.24f,.045f));
                if(palette[0].HasProperty("_Aura"))
                    for(int i=0;i<palette.Length;i++)
                    {
                        palette[i].SetColor("_Edge",i==2 ? new Color(1,.56f,.16f) : soul);
                        palette[i].SetFloat("_Aura",i==0 ? .72f : .23f);
                    }
                foreach (Renderer mesh in body.GetComponentsInChildren<Renderer>())
                {
                    Material[] materials = mesh.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        string key = materials[i] ? materials[i].name : "";
                        int slot = key.Contains("WispShadow") ? 1 : key.Contains("WispPink") ? 2 : 0;
                        materials[i] = palette[slot];
                    }
                    mesh.sharedMaterials = materials;
                }
            }

            var capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.radius = .34f;
            capsule.height = .95f;
            hitbox = capsule;
            var combat = gameObject.AddComponent<LastLightActionTarget>();
            combat.Hit += ReceiveHit;
            reaction = LastLightHitReaction.Bind(body);
            ResetFight();
        }

        private static Material CreateMaterial(Shader shader, Color color, Color emission)
        {
            var material = new Material(shader) { color = color };
            if(material.HasProperty("_Glossiness"))material.SetFloat("_Glossiness", .19f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
            return material;
        }

        internal void ResetFight()
        {
            reaction?.ResetPose();
            if (Defeated) return;
            health = MaxHealth;
            transform.position = home;
            strikeAt = cooldownUntil = lungeUntil = flashUntil = staggerUntil = 0f;
            knockback = Vector3.zero;
            revealedUntil = 0f;
            pursuing = false;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (Defeated || !player || dt <= 0f) return;

            if (!pursuing && (player.transform.position-home).sqrMagnitude > 28f*28f) return;
            float now = Time.time;
            Vector3 target = player.EncounterTarget;
            Vector3 toward = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
            float distance = toward.magnitude;
            float heightDelta = Mathf.Abs(target.y - transform.position.y);
            bool visible = heightDelta <= 1.9f && ClearToPlayer(target);
            if (distance < (roamer?5.6f:6.8f) && visible) pursuing = true;
            Vector3 fromHome = Vector3.ProjectOnPlane(transform.position - home, Vector3.up);
            float leash=roamer?6.9f:Leash;
            if (distance > leash || fromHome.magnitude > leash || heightDelta > 3f)
            {
                pursuing = false;
                strikeAt = 0f;
            }

            float charge = strikeAt > 0f ? 1f - Mathf.Clamp01((strikeAt - now) / AttackWindup) : 0f;
            float lunge = now < lungeUntil ? Mathf.Sin(Mathf.PI * (lungeUntil - now) / LungeDuration) : 0f;
            body.localPosition = Vector3.up * (Mathf.Sin(now * 3.9f) * .095f)
                + Vector3.forward * (lunge * .42f - charge * .22f);
            body.localRotation = Quaternion.Euler(charge * -13f + lunge * 24f, 0f, 0f);
            SetGlow(now);
            if (knockback.sqrMagnitude > .0001f)
            {
                if (Advance(knockback * dt)) knockback = Vector3.MoveTowards(knockback, Vector3.zero, 14f * dt);
                else knockback = Vector3.zero;
                return;
            }
            if (now < staggerUntil) return;
            if(roamer && player.TryShunLight(transform.position,out var away))
            {
                pursuing=false;
                strikeAt=lungeUntil=0;
                cooldownUntil=now+.54f;
                if(now>=nextRetreatSound)
                {
                    nextRetreatSound=now+6f;
                    LastLightSfx.PlayAt("glade_wings",transform.position,.43f,.14f);
                }
                if (fromHome.sqrMagnitude<6.7f*6.7f || Vector3.Dot(away,fromHome)<0f)
                {
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(away),320*dt);
                    Advance(away.normalized*(2.42f*dt));
                }
                return;
            }
            if (strikeAt > 0f)
            {
                if (now < strikeAt) return;
                strikeAt = 0f;
                lungeUntil = now + LungeDuration;
                cooldownUntil = now + 1.1f;
                LastLightSfx.PlayAt("swing", transform.position, .45f);
                if (distance <= AttackRange + .18f && visible)
                    player.TakeDamage((18f)*(1f+.48f*distanceRank));
                return;
            }

            if (pursuing && toward.sqrMagnitude > .0001f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(toward), 360f * dt);
                if (distance <= AttackRange)
                {
                    if (visible && now >= cooldownUntil) strikeAt = now + AttackWindup;
                    return;
                }
                // Without line of sight, follow only inside the original resource clearing.
                Advance(Vector3.ClampMagnitude(toward, 2.1f * dt));
            }
            else if (roamer)
            {
                float phase=now*.52f+roamPhase;
                var aim=new Vector3(Mathf.Sin(phase)*1.28f,0,Mathf.Cos(phase*.68f)*1.62f)-fromHome;
                if(aim.sqrMagnitude>.012f) {
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(aim),115*dt);
                    Advance(Vector3.ClampMagnitude(aim,dt*.94f));
                }
            }
            else if (fromHome.sqrMagnitude > .01f) Advance(Vector3.ClampMagnitude(-fromHome, 1.8f * dt));
        }

        private bool Advance(Vector3 displacement)
        {
            float distance = displacement.magnitude;
            if (distance < .0001f) return true;
            Vector3 direction = displacement / distance;
            int count = Physics.SphereCastNonAlloc(transform.position, .31f, direction, motionHits, distance + .035f,
                ~0, QueryTriggerInteraction.Ignore);
            if (count == motionHits.Length) return false;
            float step = distance;
            for (int i = 0; i < count; i++)
            {
                var hit = motionHits[i];
                if (!hit.collider.transform.IsChildOf(transform)) step = Mathf.Min(step, Mathf.Max(0f, hit.distance - .035f));
            }
            Vector3 destination = transform.position + direction * step;
            destination.y = GroundHeight(terrain, destination) + HoverHeight;
            if (Mathf.Abs(destination.y - transform.position.y) > .35f) return false;
            transform.position = destination;
            return step >= distance - .001f;
        }

        private bool ClearToPlayer(Vector3 target)
        {
            Vector3 delta = target - transform.position;
            return !Physics.Raycast(transform.position, delta.normalized, out RaycastHit hit, delta.magnitude,
                ~0, QueryTriggerInteraction.Ignore) || hit.collider.transform.IsChildOf(player.transform);
        }

        internal void RevealByLight() => revealedUntil = Time.time + 5f;

        private void SetGlow(float now)
        {
            if (!palette[0]) return;
            float warn=strikeAt>0f ? 1-Mathf.Clamp01((strikeAt-now)/AttackWindup) : 0;
            var state=new Vector4(warn,Mathf.Clamp01((revealedUntil-now)*3),Mathf.Clamp01((flashUntil-now)*(critFlash ? 6:4)),0);
            if(palette[0].HasProperty("_State"))
                foreach(var part in palette) part.SetVector("_State",state);
            else palette[0].SetColor("_EmissionColor",strikeAt>0 ? new Color(.9f,.38f,.11f) : new Color(.05f,.27f,.32f));
        }

        private void ReceiveHit(LastLightStrike strike)
        {
            if (Defeated) return;
            LastLightPlayer attacker = strike.attacker;
            if (strike.chargedLight) RevealByLight();
            bool revealed = Time.time < revealedUntil;
            health -= strike.DamageAgainst(LastLightSurface.Mist) * (revealed ? 1.45f : 1f);
            bool killed = health <= 0f;
            float now = Time.time;
            critFlash = strike.critical;
            flashUntil = now + (strike.critical ? .34f : .2f);
            staggerUntil = now + (strike.critical ? .32f : .18f);
            cooldownUntil = Mathf.Max(cooldownUntil, now + .29f);
            strikeAt = lungeUntil = 0f;
            Vector3 away = Vector3.ProjectOnPlane(transform.position - attacker.transform.position, Vector3.up).normalized;
            knockback = away * strike.knockback;
            pursuing = true;
            if (health > 0f) reaction.Kick(strike, revealed, 1f);
            attacker.ReportHit(strike, LastLightSurface.Mist, revealed, killed);
            if (!killed) return;
            SetDefeated();
            attacker.RequestProgressSave();
        }

        internal void SetDefeated(bool restored = false)
        {
            if (Defeated) return;
            Defeated = true;
            if (!restored) LastLightDeparture.Scatter(transform.position,new Color(.53f,.88f,1f));
            DefeatedAt = restored ? Time.time - 2.2f : Time.time;
            hitbox.enabled = false;
            body.gameObject.SetActive(false);
        }

        internal static Vector3 HoverPosition(Terrain ground, Vector3 point)
        {
            point.y = GroundHeight(ground, point) + HoverHeight;
            return point;
        }

        private static float GroundHeight(Terrain ground, Vector3 point) => ground.SampleHeight(point) + ground.transform.position.y;

        private void OnDestroy()
        {
            foreach (Material material in palette)
                if (material) Destroy(material);
        }
    }
}
