using UnityEngine;

namespace LastLight
{
    internal sealed class LastLightTideKeeper : MonoBehaviour
    {
        private LastLightPlayer player;
        private LastLightWildRig body;
        private LastLightGroundRing ring;
        private Vector3 home;
        private float next, warning, ripple, health, flash;
        private bool spent;
        internal bool Defeated { get; private set; }
        internal float CurrentHealth => Mathf.Max(health,0f);
        private float distanceRank;
        internal float FullHealth => Mathf.Round((105f)*(1f+1.05f*distanceRank));
        internal float DefeatedAt { get; private set; }

        internal bool Initialize(LastLightPlayer owner, Terrain ground)
        {
            player = owner; distanceRank=owner.DistanceRank(transform.position);
            transform.position += Vector3.up*1.38f;
            home = transform.position;
            body = gameObject.AddComponent<LastLightWildRig>();
            if (!body.Load("LastLightForestLife/Jellyfish/",2.42f,true)) return false;
            var hitbox = gameObject.AddComponent<CapsuleCollider>();
            hitbox.radius = .63f;
            hitbox.height = 1.94f;
            gameObject.AddComponent<LastLightActionTarget>().Hit += Receive;
            ring = new LastLightGroundRing(transform,ground,"潮汐纹");
            ResetFight();
            return true;
        }

        internal void ResetFight()
        {
            if (Defeated) return;
            health = FullHealth;
            warning = ripple = flash = 0f;
            next = Time.time + 1f;
            transform.position = home;
            ring.Hide();
            body.Tint(new Color(.82f,.27f,.65f,.85f));
        }

        private bool InSight(Vector3 eye)
        {
            return !Physics.Linecast(transform.position,eye,out var hit,~0,QueryTriggerInteraction.Ignore)
                || hit.transform.IsChildOf(player.transform);
        }

        private void Update() => Advance(Time.deltaTime);
        private void Advance(float dt)
        {
            if (!player || Defeated || dt <= 0f) return;
            Vector3 eye = player.EncounterTarget;
            Vector3 offset = eye - home;
            if (offset.sqrMagnitude > 36f*36f)
            {
                if (warning > 0 || ripple > 0) { warning = ripple = 0; ring.Hide(); }
                return;
            }
            float now = Time.time;
            float distance = new Vector2(offset.x,offset.z).magnitude;
            float pulse = Mathf.Sin(now*2.5f + home.x);
            transform.position = home + Vector3.up*(.14f*pulse) + Vector3.right*(.16f*Mathf.Cos(now*1.1f));
            if (now >= next && warning <= 0 && ripple <= 0 && distance < 7.4f && Mathf.Abs(offset.y)<2.6f && InSight(eye))
            {
                warning = now + 1.12f;
                LastLightSfx.PlayAt("prism_rise",home,.45f);
            }
            float wind = warning > 0 ? 1f-Mathf.Clamp01((warning-now)/1.12f) : 0;
            body.Sample(dt*(1f-wind*.77f));
            body.Tint(now < flash ? Color.white : Color.Lerp(new Color(.87f,.23f,.61f,.87f),
                new Color(1f,.38f,.07f,.48f),wind));
            if (warning > 0)
            {
                ring.Show(home, Mathf.Lerp(2.4f,.55f,wind),new Color(1f,.49f,.12f,.83f),.055f);
                if (now >= warning)
                {
                    warning = 0; ripple = now; spent = false;
                    LastLightSfx.PlayAt("prism_cross",home,.55f);
                }
            }
            if (ripple <= 0) return;
            float r = (now-ripple)*7f;
            ring.Show(home,r,new Color(.8f,.57f,1f,Mathf.Clamp01(8f-r)),.12f);
            if (!spent && distance <= r+.34f && distance <= 7.5f)
            {
                spent = true;
                float ground = LastLightPlayer.ForestGround(Terrain.activeTerrain,player.transform.position).y;
                if (Mathf.Abs(offset.y) < 2.6f && player.transform.position.y-ground < .48f && InSight(eye))
                    player.TakeDamage((14f)*(1f+.48f*distanceRank));
            }
            if (r >= 8f) { ring.Hide(); ripple = 0; next = now+2.35f; }
        }

        private void Receive(LastLightStrike hit)
        {
            if (Defeated) return;
            bool interrupt = warning > 0 && hit.chargedLight;
            if (interrupt) { warning = 0; next = Time.time+2.5f; ring.Hide(); }
            health -= hit.DamageAgainst(LastLightSurface.Water)*(interrupt ? 1.35f : 1f);
            flash = Time.time+.14f;
            hit.attacker.ReportHit(hit,LastLightSurface.Water,interrupt,health<=0);
            if (health > 0) { body.Kick(hit); return; }
            SetDefeated(false);
            player.RequestProgressSave();
        }

        internal void SetDefeated(bool restored)
        {
            if (Defeated) return;
            Defeated = true;
            if (!restored) LastLightDeparture.Scatter(transform.position,new Color(.53f,.88f,1f));
            DefeatedAt = Time.time - (restored ? 3f : 0);
            ring.Hide();
            gameObject.SetActive(false);
        }
    }
}