using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        [Serializable]
        private sealed class LostPack
        {
            public Vector3 at;
            public LastLightInventory.Slot[] slots;
            [NonSerialized] public LastLightObject chest;
        }

        private readonly List<LostPack> lostPacks = new List<LostPack>();
        internal int RecoveryCount => lostPacks.Count;
        internal Vector3 RecoveryAt(int index) => lostPacks[index].at;

        private static bool BoundItem(Supply item) =>
            item == Supply.Lantern || item == Supply.Axe || item == Supply.Hammer;

        private static bool ValidRecoveries(LostPack[] packs)
        {
            if (packs == null) return true; // Pre-v4 save.
            foreach (var pack in packs)
            {
                if (pack == null || !(pack.at.sqrMagnitude < 1e9f) ||
                    !LastLightInventory.ValidSlots(pack.slots, LastLightInventory.SlotCount)) return false;
                bool any = false;
                foreach (var slot in pack.slots)
                {
                    if (BoundItem(slot.Item)) return false;
                    any |= slot.Count > 0;
                }
                if (!any) return false;
            }
            return true;
        }

        private Vector3 RecoveryGround()
        {
            Vector3 foot = transform.position;
            if (controller && controller.enabled) foot.y = controller.bounds.min.y;
            // A deck or bridge takes precedence over the terrain below. Space out repeat falls.
            for (int i = 0; i < 33; i++)
            {
                float angle = i * 2.399963f;
                var p = foot + new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle)) * (1.24f * Mathf.Sqrt(i));
                float nearest = float.MaxValue;
                Vector3 ground = p;
                foreach (var hit in Physics.RaycastAll(p+Vector3.up*.75f,Vector3.down,80f,~0,QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<LastLightActionTarget>() ||
                        hit.collider.GetComponentInParent<LastLightObject>() || hit.normal.y < .66f || hit.distance >= nearest) continue;
                    nearest = hit.distance;
                    ground = hit.point;
                }
                if (nearest == float.MaxValue) continue;
                bool clear = true;
                foreach (var other in lostPacks)
                    if ((other.at-ground).sqrMagnitude < 1.24f*1.24f) { clear=false; break; }
                if (!clear) continue;
                foreach (var c in Physics.OverlapBox(ground+Vector3.up*.42f,new Vector3(.39f,.26f,.32f),
                    Quaternion.identity,~0,QueryTriggerInteraction.Ignore))
                    if (!c.transform.IsChildOf(transform) && !c.GetComponentInParent<LastLightActionTarget>())
                    { clear=false; break; }
                if (clear) return ground;
            }
            // Outside the playable surface, keep the inventory accessible at the tower.
            return (respawnPoint ? respawnPoint.position : initialPosition) + Vector3.right;
        }

        private bool SpawnRecovery(LostPack pack)
        {
            var box = PlaceProp(null,"守灯人的遗物",pack.at,PatrolChestAsset,new Vector2(1.06f,.72f),ref patrolChestMaterial);
            if (!box) return false;
            pack.chest = box.AddComponent<LastLightObject>();
            pack.chest.kind = ObjectKind.Recovery;
            pack.chest.label = "遗物箱";
            if (controller) Physics.IgnoreCollision(controller,box.GetComponent<BoxCollider>());
            return true;
        }

        private void LeaveRecovery()
        {
            if (DebugMode || Inventory.Unlimited) return;
            var keep = Inventory.CaptureSlots();
            var fallen = new LastLightInventory.Slot[keep.Length];
            bool any = false;
            for (int i=0;i<keep.Length;i++)
            {
                if (keep[i].Count == 0 || BoundItem(keep[i].Item)) continue;
                fallen[i] = keep[i];
                keep[i] = default;
                any = true;
            }
            if (!any) return;
            var pack = new LostPack { at=RecoveryGround(), slots=fallen };
            // Commit both halves together only after the interactive prop exists.
            if (!SpawnRecovery(pack)) return;
            lostPacks.Add(pack);
            Inventory.RestoreSlots(keep, Inventory.SavedSelection);
        }

        private void RestoreRecoveries(LostPack[] packs)
        {
            if (packs == null) return;
            foreach (var pack in packs)
            {
                lostPacks.Add(pack);
                if (!SpawnRecovery(pack)) Debug.LogWarning("Recovery chest asset missing; items preserved.");
            }
        }

        private string RecoveryHint(LastLightObject target)
        {
            foreach (var pack in lostPacks) if (pack.chest == target)
            {
                int stacks = 0, glow = 0;
                foreach (var slot in pack.slots)
                {
                    if (slot.Count>0) stacks++;
                    if (slot.Item == Supply.GlowShard) glow += slot.Count;
                }
                return glow>0 ? $"取回 {stacks} 格物品 · 辉光 {glow}" : $"取回 {stacks} 格物品";
            }
            return "已取回";
        }

        internal bool RecoverLostPack(LastLightObject target)
        {
            if (InPassage || !target || target.completed) return false;
            if (Inventory.Unlimited) { SetProgressNotice("退出调试模式后取回"); return true; }
            int index = lostPacks.FindIndex(p=>p.chest==target);
            if (index < 0) return false;
            var slots = lostPacks[index].slots;
            int moved = 0;
            bool remains = false;
            // First replace items in unoccupied original slots, then use the remaining space.
            for (int pass=0;pass<2;pass++)
                for (int i=0;i<slots.Length;i++)
                {
                    if (slots[i].Count==0 || (pass==0 && Inventory[i].Count>0)) continue;
                    moved += Inventory.RecoverSlot(ref slots[i],i);
                    if (pass==1 && slots[i].Count>0) remains=true;
                }
            if (moved==0) { SetProgressNotice("背包已满 · 遗物仍在箱中"); return true; }
            LastLightSfx.PlayAt("chest_open",target.transform.position,.69f);
            if (!remains)
            {
                lostPacks.RemoveAt(index);
                target.completed = true;
                target.GetComponent<Collider>().enabled = false;
                LastLightSfx.PlayAfter("prism_link",.16f,.42f);
                Destroy(target.gameObject,.72f);
            }
            SetProgressNotice(remains ? "已取回部分 · 余物留在箱中" : "已取回全部遗物");
            RequestProgressSave();
            SaveProgress();
            return true;
        }
    }
}
