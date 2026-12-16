using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private sealed class Relay
        {
            internal LastLightObject lens;
            internal Vector3 center, goal;
            internal int step;
            internal float started = -10f;
            internal Quaternion from;
            internal Quaternion Facing => Quaternion.Euler(0f, step * 45f, 0f) *
                Quaternion.LookRotation(Vector3.ProjectOnPlane(goal - center, Vector3.up));
            internal bool Locked => step == 0;
            internal bool Turning => Time.time - started < .24f;
        }

        private readonly Relay[] relays = { new Relay { step = 6 }, new Relay { step = 5 } };
        private Material relayMaterial;
        private bool relayPowered;
        private float crossedAt = -10f;
        private LastLightObject EastFire => patrols[6].brazier;
        private LastLightObject SouthFire => patrols[7].brazier;
        private bool HasRelay => relays[0].lens && relays[1].lens && EastFire && SouthFire;
        private bool RelayLoop => HasRelay && relayPowered && relays[0].Locked && relays[1].Locked;
        private bool RelayOpen => RelayLoop && EastFire.completed && SouthFire.completed;

        private void InstallRelays()
        {
            if (!EastFire || !SouthFire) return;
            Vector3 fire = EastFire.beacon.transform.position;
            var group = new GameObject("双驿折光").transform;
            group.SetParent(patrolRoot, false);
            for (int i = 0; i < relays.Length; i++)
            {
                // Surveyed clear spots on opposite sides of the east clearing.
                Vector3 at = ForestGround(patrolTerrain, fire + Quaternion.Euler(0f, i == 0 ? 15f : 90f, 0f) * Vector3.forward * 6f);
                var stand = PlaceProp(group, "旧驿镜座", at, StorageAsset, new Vector2(1.19f,.88f), ref crateMaterial);
                if (!stand) { Destroy(group.gameObject); return; }
                at.y = stand.GetComponent<BoxCollider>().bounds.max.y;
                var lens = PlaceProp(group, i == 0 ? "迎光镜" : "回光镜", at, "LastLightRoutes/Relay/",
                    new Vector2(.79f,.62f), ref relayMaterial);
                if (!lens) { Destroy(group.gameObject); return; }
                var node = relays[i];
                node.lens = lens.AddComponent<LastLightObject>();
                node.lens.kind = ObjectKind.RelayLens;
                node.lens.label = lens.name;
                node.center = at + Vector3.up * lens.GetComponent<BoxCollider>().size.y * .43f;
            }
            relays[0].goal = relays[1].center;
            relays[1].goal = fire + Vector3.up * .26f;
            foreach (var node in relays) node.lens.transform.rotation = node.Facing;
        }

        private void ChargeRelay(LastLightObject lens)
        {
            if (!HasRelay || lens != relays[0].lens || relayPowered || !EastFire.completed) return;
            relayPowered = true;
            LastLightSfx.PlayAfter("prism_link", .21f, .54f, relays[0].center);
            SetProgressNotice("迎光镜已亮 · 将光转向回光镜");
            RequestProgressSave();
        }

        internal bool TurnRelay(LastLightObject lens)
        {
            if (!HasRelay || !relayPowered) return false;
            Relay first = relays[0], node = first.Locked ? relays[1] : first;
            if (lens != node.lens || node.Locked || first.Turning || node.Turning) return false;
            node.from = lens.transform.rotation;
            node.started = Time.time;
            node.step = (node.step + 1) % 8;
            LastLightSfx.PlayAt("prism_turn", node.center, .63f);
            if (node.Locked)
            {
                RefreshRelayHalos();
                LastLightSfx.PlayAfter("prism_link", .22f, .66f, node.goal);
                SetProgressNotice(!RelayLoop ? "回光镜已亮 · 把光送回火盆" :
                    RelayOpen ? "双驿相通 · 在火盆旁借光穿行" : "光已回环 · 点亮南坡驿火");
            }
            RequestProgressSave();
            return true;
        }

        internal string RelayHint(LastLightObject targetLens)
        {
            if (!HasRelay) return null;
            if (!EastFire.completed) return "先点亮东坡驿火";
            if (!relayPowered) return "用蓄光击中迎光镜";
            if (RelayLoop) return RelayOpen ? "双驿相通" : "点亮南坡驿火";
            if (targetLens == relays[0].lens) return relays[0].Locked ? "光已送抵回光镜" : "转向回光镜";
            return relays[0].Locked ? "转向东坡火盆" : "先接通迎光镜";
        }

        private bool TryArrival(PatrolSite site, out Vector3 landing)
        {
            for (int i=0; i<13; i++)
            {
                Vector3 at = site.approach;
                if (i > 0) at += Quaternion.Euler(0, 30f*i, 0)*Vector3.forward*1.65f;
                if (!Walkable(patrolTerrain, at, out Vector3 ground)) continue;
                float rad = controller.radius + .06f;
                if (Physics.CheckCapsule(ground+Vector3.up*(rad+.19f), ground+Vector3.up*(2f-rad),
                    rad, ~0, QueryTriggerInteraction.Ignore)) continue;
                landing = ground + Vector3.up*.07f;
                return true;
            }
            landing = default;
            return false;
        }

        internal bool CrossRelay(LastLightObject source)
        {
            if (source && source.completed && FindPatrol(source)?.court!=null)
                return OpenLightRoutes(source);
            if (!RelayOpen || (source != EastFire && source != SouthFire) || relays[1].Turning ||
                Time.time - crossedAt < 1f || climbing || plunging || paused) return false;
            var destination = source == EastFire ? patrols[7] : patrols[6];
            if (!TryArrival(destination, out Vector3 arrival))
            {
                SetProgressNotice("另一端的落脚处被挡住了");
                return false;
            }
            ResetFlight();
            CancelLanternCharge();
            controller.enabled = false;
            transform.position = arrival;
            verticalSpeed = 0;
            trackingFall = jumpCanClimb = false;
            controller.enabled = true;
            crossedAt = Time.time;
            LastLightSfx.Play("prism_cross", .64f, .01f);
            SetProgressNotice(destination.name);
            return true;
        }

        private bool ShowRelay => HasRelay && EastFire.completed &&
            (transform.position - EastFire.transform.position).sqrMagnitude < 32f*32f;

        private void DrawRelay(LastLightPrism fx)
        {
            var first = relays[0];
            bool live = relayPowered;
            fx.Link(relays[1].goal, first.center, live);
            foreach (var node in relays)
            {
                var tr = node.lens.transform;
                tr.rotation = !node.Turning ? node.Facing : Quaternion.Slerp(node.from, node.Facing,
                    Mathf.SmoothStep(0f, 1f, (Time.time - node.started)/.24f));
                if (!live) break;
                bool connected = node.Locked && !node.Turning;
                Vector3 port = node.center + tr.forward*.405f;
                fx.Link(port, connected ? node.goal : port + tr.forward * 3.15f, connected);
                live = connected;
            }
        }

        private void CaptureRelay(Action<string, bool> record)
        {
            if (!relayPowered) return;
            record("prism.power", true);
            for (int i=0;i<relays.Length;i++) record("prism.turn."+i+"."+relays[i].step, true);
        }

        private void RefreshRelayHalos()
        {
            if (HasRelay) EastFire.RepeatableHalo = SouthFire.RepeatableHalo = RelayOpen;
        }

        private void RestoreRelay(Dictionary<string,int> world)
        {
            if (!HasRelay || !EastFire.completed || !world.ContainsKey("prism.power")) return;
            relayPowered = true;
            for (int i=0;i<relays.Length;i++)
            {
                var node=relays[i];
                for (int k=0;k<8;k++)
                    if (world.ContainsKey("prism.turn."+i+"."+k)) { node.step=k; break; }
                node.lens.transform.rotation = node.Facing;
            }
            RefreshRelayHalos();
        }
    }
}
