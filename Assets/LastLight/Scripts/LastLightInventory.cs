using System;
using UnityEngine;

namespace LastLight
{
    internal enum Supply { Empty, Lantern, Axe, Hammer, Wood, Stone, GlowShard, CampfireKit, HangingLampKit, BeaconKit }

    internal sealed class LastLightInventory
    {
        internal const int HotbarSize = 8;
        internal const int BackpackSize = 24;
        internal const int OffhandIndex = HotbarSize + BackpackSize;
        internal const int SlotCount = OffhandIndex + 1;

        [Serializable]
        internal struct Slot
        {
            [SerializeField] internal Supply Item;
            [SerializeField] internal int Count;
        }

        private readonly Slot[] slots;
        internal int Selected { get; private set; }
        internal int Version { get; private set; }
        internal Slot this[int index] => slots[index];
        internal Supply MainHand => slots[Selected].Item;
        internal Supply Offhand => slots[OffhandIndex].Item;

        internal LastLightInventory(int size)
        {
            slots = new Slot[size];
        }

        internal LastLightInventory() : this(SlotCount)
        {
            slots[0] = new Slot { Item = Supply.Lantern, Count = 1 };
            slots[1] = new Slot { Item = Supply.Axe, Count = 1 };
            slots[2] = new Slot { Item = Supply.Hammer, Count = 1 };
        }

        internal Slot[] CaptureSlots() => (Slot[])slots.Clone();

        internal static bool ValidSlots(Slot[] saved, int size)
        {
            if (saved == null || saved.Length != size) return false;
            foreach (Slot slot in saved)
            {
                if (slot.Item < Supply.Empty || slot.Item > Supply.BeaconKit) return false;
                if (slot.Item == Supply.Empty ? slot.Count != 0 : slot.Count < 1 || slot.Count > Limit(slot.Item))
                    return false;
            }
            return true;
        }

        internal void RestoreSlots(Slot[] saved, int selected = 0)
        {
            Array.Copy(saved, slots, slots.Length);
            Selected = selected;
            Version++;
        }

        internal void Select(int index)
        {
            int next = (index + HotbarSize) % HotbarSize;
            if (Selected == next) return;
            Selected = next;
            Version++;
        }

        internal int Count(Supply item, bool includeOffhand = true)
        {
            int total = 0;
            int end = includeOffhand ? slots.Length : Mathf.Min(slots.Length, OffhandIndex);
            for (int index = 0; index < end; index++)
            {
                Slot slot = slots[index];
                if (slot.Item == item) total += slot.Count;
            }
            return total;
        }

        private static int Limit(Supply item) => item == Supply.Wood || item == Supply.Stone || item == Supply.GlowShard ? 64 : 1;

        internal bool TryAdd(Supply item, int count)
        {
            if (item == Supply.Empty || count <= 0) return false;
            int limit = Limit(item);
            int capacity = 0;
            for (int index = 0; index < OffhandIndex; index++)
            {
                Slot slot = slots[index];
                if (slot.Item == item || slot.Item == Supply.Empty) capacity += limit - slot.Count;
            }
            if (capacity < count) return false;

            count = Fill(item, item, count, limit, 0, OffhandIndex);
            count = Fill(item, Supply.Empty, count, limit, HotbarSize, OffhandIndex);
            Fill(item, Supply.Empty, count, limit, 0, HotbarSize);
            Version++;
            return true;
        }

        private int Fill(Supply item, Supply match, int count, int limit, int start, int end)
        {
            for (int index = start; index < end && count > 0; index++)
            {
                ref Slot slot = ref slots[index];
                if (slot.Item != match) continue;
                int amount = Math.Min(limit - slot.Count, count);
                slot.Item = item;
                slot.Count += amount;
                count -= amount;
            }
            return count;
        }

        internal void Transfer(int from, int to)
        {
            PlaceHeld(from, to, int.MaxValue, true, out _);
        }

        internal int PlaceHeld(int from, int to, int requested, bool allowSwap, out bool swapped,
            LastLightInventory destinationInventory = null)
        {
            swapped = false;
            destinationInventory = destinationInventory ?? this;
            bool sameInventory = destinationInventory == this;
            if ((sameInventory && from == to) || slots[from].Item == Supply.Empty || requested <= 0) return 0;
            ref Slot source = ref slots[from];
            ref Slot destination = ref destinationInventory.slots[to];
            int amount = Math.Min(requested, source.Count);
            if (destination.Item != Supply.Empty && source.Item != destination.Item)
            {
                if (!allowSwap || amount != source.Count) return 0;
                (source, destination) = (destination, source);
                swapped = true;
            }
            else
            {
                amount = Math.Min(amount, Limit(source.Item) - destination.Count);
                if (amount == 0) return 0;
                destination.Item = source.Item;
                destination.Count += amount;
                source.Count -= amount;
                if (source.Count == 0) source = default;
            }
            Version++;
            if (!sameInventory) destinationInventory.Version++;
            return amount;
        }

        internal bool TryAddPatrolReward(int wood, int stone, int glow, Supply kit)
        {
            Slot[] original = CaptureSlots();
            int saved = Version;
            if ((wood <= 0 || TryAdd(Supply.Wood, wood)) && (stone <= 0 || TryAdd(Supply.Stone, stone)) &&
                (glow <= 0 || TryAdd(Supply.GlowShard, glow)) && (kit == Supply.Empty || TryAdd(kit, 1)))
                return true;
            Array.Copy(original, slots, slots.Length);
            Version = saved;
            return false;
        }

        internal bool TryCraft(Supply output, int wood, int stone, int glow)
        {
            Slot[] original = CaptureSlots();
            int version = Version;
            if (!TrySpend(wood, stone, glow)) return false;
            if (TryAdd(output, 1)) return true;

            Array.Copy(original, slots, slots.Length);
            Version = version;
            return false;
        }

        internal bool ConsumeSelected(Supply item)
        {
            ref Slot slot = ref slots[Selected];
            if (slot.Item != item || slot.Count < 1) return false;
            if (--slot.Count == 0) slot = default;
            Version++;
            return true;
        }

        internal bool TrySpend(int wood, int stone, int glow = 0)
        {
            if (wood < 0 || stone < 0 || glow < 0 || Count(Supply.Wood, false) < wood
                || Count(Supply.Stone, false) < stone || Count(Supply.GlowShard, false) < glow) return false;
            Spend(Supply.Wood, wood);
            Spend(Supply.Stone, stone);
            Spend(Supply.GlowShard, glow);
            Version++;
            return true;
        }

        private void Spend(Supply item, int count)
        {
            for (int index = OffhandIndex - 1; index >= 0 && count > 0; index--)
            {
                ref Slot slot = ref slots[index];
                if (slot.Item != item) continue;
                int amount = Math.Min(slot.Count, count);
                slot.Count -= amount;
                count -= amount;
                if (slot.Count == 0) slot = default;
            }
        }
    }

    internal sealed class LastLightOptions
    {
        private const string Prefix = "LastLight.UI.";
        internal const int MotionBlurIndex = 7;
        internal const int CompassIndex = 8;
        internal const int MusicIndex = 9;
        internal const int Count = 10;
        internal const float MaxGuiScale = 1.10f;
        internal readonly string[] Labels = { "视角灵敏度", "准星大小", "主音量", "画质等级", "步行摇晃", "手提灯亮度", "界面大小", "动态模糊", "任务罗盘", "配乐音量" };
        private readonly float[] values = new float[Count];
        internal float Music => values[MusicIndex];
        internal float Look => values[0];
        internal float Crosshair => values[1];
        internal float WalkBob => values[4];
        internal float LanternBrightness => values[5];
        internal float GuiScale => values[6];
        internal bool MotionBlur => values[MotionBlurIndex] > 0f;
        internal bool Compass => values[CompassIndex] > 0f;
        internal float this[int index] => values[index];

        internal LastLightOptions()
        {
            float[] defaults = { 1f, 22f, 1f, QualitySettings.GetQualityLevel(), 0.65f, 1f, 1f, 0f, 1f, .8f };
            for (int index = 0; index < values.Length; index++)
                Set(index, PlayerPrefs.GetFloat(Prefix + index, defaults[index]), false);
        }

        internal float Min(int index)
        {
            switch (index)
            {
                case 0: return 0.25f;
                case 1: return 10f;
                case 6: return 0.75f;
                default: return 0f;
            }
        }
        internal float Max(int index)
        {
            switch (index)
            {
                case 0: return 3f;
                case 1: return 44f;
                case 3: return QualitySettings.names.Length - 1;
                case 5: return 2f;
                case 6: return MaxGuiScale;
                default: return 1f;
            }
        }
        internal float Step(int index) => index == 1 || index == 3 || index == MotionBlurIndex || index == CompassIndex ? 1f : 0.05f;
        internal string Display(int index)
        {
            if (index == 3)
            {
                string name = QualitySettings.names[(int)values[index]];
                string[] english = { "Very Low", "Low", "Medium", "High", "Very High", "Ultra" };
                string[] chinese = { "极低", "低", "中", "高", "很高", "极高" };
                int known = Array.IndexOf(english, name);
                return known >= 0 ? chinese[known] : name;
            }
            if (index == CompassIndex) return Compass ? "开" : "关";
            if (index == MotionBlurIndex) return MotionBlur ? "开" : "关";
            if (index == 1) return values[index].ToString("0");
            return Mathf.RoundToInt(values[index] * 100) + "%";
        }

        internal void Set(int index, float value, bool save = true)
        {
            float step = Step(index);
            values[index] = Mathf.Clamp(Mathf.Round(value / step) * step, Min(index), Max(index));
            if (index == 2) AudioListener.volume = values[index];
            if (index == 3 && QualitySettings.GetQualityLevel() != (int)values[index])
                QualitySettings.SetQualityLevel((int)values[index], true);
            if (save) PlayerPrefs.SetFloat(Prefix + index, values[index]);
        }
    }
}
