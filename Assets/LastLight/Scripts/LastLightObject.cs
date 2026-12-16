using UnityEngine;

namespace LastLight
{
    public enum ObjectKind { Wood, Stone, Camp, Bridge, Tower, Bed, Storage, GuardedSupplies, ForestWard, ForestTowerBeacon, ForestTowerSideLamp, LakeTowerBeacon, HarvestWood, HarvestStone, TrailSupply, ShedReserve, PierRepair, AnglerReward, BuiltLamp, PatrolChest, PatrolBrazier, PatrolRadio, RelayLens, HavenSeat, HavenCache, HavenFire, WayBeacon, Wick, WindowPost, WindowClock, WindowChime, HavenLetter, WatchDesk, Recovery }

    public sealed class LastLightObject : MonoBehaviour
    {
        public ObjectKind kind;
        public string label;
        public GameObject completedVisual;
        public Light beacon;
        public bool completed;
        private LastLightInventory storage;
        private LastLightWisp guard;
        private float nextGather;
        internal bool RepeatableHalo { get; set; }
        internal LastLightDuskGuardian WatchGuard { get; set; }
        internal LastLightObject HaloAfter { get; set; }
        internal int HarvestStage { get; private set; }
        internal string ProgressId { get; set; }

        internal void SetStorage(LastLightInventory inventory) => storage = inventory;
        internal void SetGuard(LastLightWisp defender) => guard = defender;

        private void Start()
        {
            if (kind == ObjectKind.Recovery || kind == ObjectKind.Storage || kind == ObjectKind.PatrolChest || kind == ObjectKind.GuardedSupplies ||
                kind == ObjectKind.ShedReserve || kind == ObjectKind.HavenCache)
                LastLightChest.Attach(this);
            if (kind != ObjectKind.ForestTowerBeacon && kind != ObjectKind.LakeTowerBeacon && kind != ObjectKind.AnglerReward)
                LastLightInteractionHalo.Attach(this);
        }

        internal Color HaloColor
        {
            get
            {
                if (completed && kind != ObjectKind.TrailSupply && !RepeatableHalo) return Color.clear;
                if (WatchGuard && !WatchGuard.Defeated || HaloAfter && !HaloAfter.completed) return Color.clear;
                if (kind==ObjectKind.WatchDesk) return new Color(.94f,.72f,.36f,.48f);
                if (RepeatableHalo || kind == ObjectKind.RelayLens) return new Color(.26f,.88f,1f,.83f);
                switch (kind)
                {
                    case ObjectKind.Bed: return new Color(.37f, .76f, 1f, .85f);
                    case ObjectKind.Recovery: return new Color(.69f,.91f,1f,.95f);
                    case ObjectKind.Storage: return new Color(1f, .68f, .26f, .84f);
                    case ObjectKind.GuardedSupplies:
                        return guard && guard.Defeated ? new Color(1f, .68f, .26f, .9f) : new Color(.71f, .40f, .93f, .87f);
                    case ObjectKind.ForestWard: return new Color(.43f, .96f, .64f, .87f);
                    case ObjectKind.ForestTowerSideLamp: return new Color(.52f, .79f, 1f, .78f);
                    case ObjectKind.LakeTowerBeacon:
                    case ObjectKind.ForestTowerBeacon: return new Color(1f, .66f, .31f, .8f);
                    case ObjectKind.HarvestWood:
                    case ObjectKind.Wood: return new Color(.63f, .83f, .36f, .72f);
                    case ObjectKind.HarvestStone:
                    case ObjectKind.Stone: return new Color(.51f, .69f, .92f, .72f);
                    default: return new Color(1f, .67f, .38f, .68f);
                }
            }
        }

        internal void RestoreChest(bool claimed)
        {
            completed = claimed;
            if (TryGetComponent<LastLightChest>(out var chest)) chest.Restore(claimed);
        }

        public bool Use(LastLightPlayer player)
        {
            if (!TryUse(player)) return false;
            if (completed && TryGetComponent<LastLightChest>(out var chest)) chest.Move(true);
            return true;
        }

        private bool TryUse(LastLightPlayer player)
        {
            if (kind == ObjectKind.WatchDesk) return player.ReadWatchDesk(this);
            if (kind == ObjectKind.HavenSeat || kind == ObjectKind.HavenCache || kind == ObjectKind.HavenFire)
                return player.UseHaven(this);
            if (IsLetterProp) return player.UseLetterProp(this);
            if (kind == ObjectKind.Wick) return player.WarmWick(this);
            if (kind == ObjectKind.WayBeacon) return player.OpenLightRoutes(this);
            if (kind == ObjectKind.TrailSupply) return player.UseTrailSupply(this);
            if (kind == ObjectKind.RelayLens) return player.TurnRelay(this);
            if (completed && kind == ObjectKind.PatrolBrazier) return player.CrossRelay(this);
            if (completed) return false;
            switch (kind)
            {
                case ObjectKind.Recovery:
                    return player.RecoverLostPack(this);
                case ObjectKind.BuiltLamp:
                    return player.RecoverBuiltLight(this);
                case ObjectKind.PatrolChest:
                    return player.UsePatrolChest(this);
                case ObjectKind.PatrolBrazier:
                    return player.UsePatrolBrazier(this);
                case ObjectKind.PatrolRadio:
                    return player.UsePatrolRadio();
                case ObjectKind.Bed:
                    LastLightSfx.PlayAt("build_wood", transform.position, .34f);
                    if (!player.OpenLightRoutes(this)) player.UseTowerBed();
                    return true;
                case ObjectKind.Storage:
                    if (storage == null) return false;
                    LastLightSfx.PlayAt("chest_open", transform.position, .74f);
                    player.OpenStorage(storage, GetComponent<LastLightChest>());
                    return true;
                case ObjectKind.PierRepair:
                    return player.RepairShorePier(this);
                case ObjectKind.AnglerReward:
                    return GetComponent<LastLightAngler>().TakeReward(player);
                case ObjectKind.ShedReserve:
                    if (!player.Inventory.TryAdd(Supply.Wood, 4)) return false;
                    completed = true;
                    LastLightSfx.PlayAt("chest_open", transform.position, .67f);
                    return true;
                case ObjectKind.GuardedSupplies:
                    if (!guard || !guard.Defeated || !player.Inventory.TryAdd(Supply.GlowShard, 2)) return false;
                    LastLightSfx.PlayAt("chest_open", transform.position, .73f);
                    LastLightSfx.Play("pickup", .50f);
                    completed = true;
                    return true;
                case ObjectKind.LakeTowerBeacon:
                    return player.UseLakeTower(this);
                case ObjectKind.ForestTowerBeacon:
                case ObjectKind.ForestTowerSideLamp:
                    return player.UseForestTowerLamp(this);
                case ObjectKind.ForestWard:
                    return player.LightForestWard(this);
                case ObjectKind.HarvestWood:
                    return Harvest(player, Supply.Axe, Supply.Wood, "chop");
                case ObjectKind.HarvestStone:
                    return Harvest(player, Supply.Hammer, Supply.Stone, "hit_stone");
                case ObjectKind.Wood:
                    return Collect(player, Supply.Wood, "拾取木料 +2");
                case ObjectKind.Stone:
                    return Collect(player, Supply.Stone, "拾取石料 +2");
                case ObjectKind.Camp:
                    player.Notify("篝火营地 · 前往林地收集木料，修复溪流桥梁");
                    return true;
                case ObjectKind.Bridge:
                    if (!player.Inventory.TrySpend(4, 0)) { player.Notify("修桥需要 4 木料"); return false; }
                    completedVisual.SetActive(true);
                    completed = true;
                    LastLightSfx.Play("chop", .8f);
                    player.Notify("木桥修复完成 · 可以穿过溪流了");
                    return true;
                case ObjectKind.Tower:
                    if (!player.Inventory.TrySpend(6, 4))
                    { player.Notify("点亮灯塔需要 6 木料和 4 石料"); return false; }
                    completed = true;
                    beacon.enabled = true;
                    LastLightFireSound.Attach(beacon);
                    LastLightSfx.PlayAt("fire_ignite", beacon.transform.position, .76f);
                    completedVisual.SetActive(true);
                    player.towerLit = true;
                    RenderSettings.fogDensity = 0.008f;
                    player.Notify("第一座灯塔已点亮 · 雾谷重获光明");
                    return true;
            }
            return false;
        }

        internal int CaptureGathering() => kind == ObjectKind.ShedReserve ? (completed ? 1 : 0) : HarvestStage;

        internal void RestoreGathering(int stage)
        {
            if (kind == ObjectKind.ShedReserve)
            {
                RestoreChest(stage > 0);
                return;
            }
            HarvestStage = stage;
            completed = stage == 2;
            gameObject.SetActive(!completed);
        }

        internal bool IsLetterProp => kind == ObjectKind.WindowPost || kind == ObjectKind.WindowClock ||
            kind == ObjectKind.WindowChime || kind == ObjectKind.HavenLetter;

        internal string ResourceHint(LastLightPlayer player)
        {
            if (IsLetterProp) return player.LetterPropHint(this);
            switch (kind)
            {
                case ObjectKind.Wick: return "借火 · 光能 12";
                case ObjectKind.HavenFire: return "点亮归火 · 木 2 石 1 辉光 1";
                case ObjectKind.WatchDesk: return player.WatchNotes(this);
                case ObjectKind.HavenSeat: return label + " · 休整";
                case ObjectKind.WayBeacon: return "辉光石灯塔 · 休整与传送";
                case ObjectKind.HavenCache: return "守灯人补给 · 木 2 石 1 辉光 1";
                case ObjectKind.RelayLens: return player.RelayHint(this);
                case ObjectKind.BuiltLamp: return label + " · 互动回收";
                case ObjectKind.PatrolChest:
                case ObjectKind.PatrolBrazier:
                case ObjectKind.PatrolRadio:
                    return player.PatrolObjectHint(this);
                case ObjectKind.HarvestWood:
                    return player.Inventory.MainHand == Supply.Axe ? $"伐木 {HarvestStage}/2" : "采木料 · 请持斧";
                case ObjectKind.HarvestStone:
                    return player.Inventory.MainHand == Supply.Hammer ? $"采石 {HarvestStage}/2" : "采石料 · 请持锤";
                case ObjectKind.TrailSupply:
                    return player.TrailSupplyHint;
                case ObjectKind.PierRepair:
                    return player.PierRepairHint;
                case ObjectKind.AnglerReward:
                    return completed ? "辉光已取走" : "诱灯鱼 · 辉光 ×2";
                case ObjectKind.ShedReserve:
                    return completed ? "工具棚备料已取用" : "工具棚 · 备用木料 ×4";
                default:
                    return null;
            }
        }

        private bool Harvest(LastLightPlayer player, Supply tool, Supply material, string sound)
        {
            if (player.Inventory.MainHand != tool || Time.time < nextGather) return false;
            bool finishing = HarvestStage == 1;
            if (finishing && !player.Inventory.TryAdd(material, 2))
            {
                LastLightSfx.Play("latch", .38f);
                return false;
            }
            nextGather = Time.time + .42f;
            HarvestStage++;
            // Commit loot and completion together so leaving during the stroke cannot pay twice.
            completed = finishing;
            player.BeginHarvest(tool);
            StartCoroutine(HarvestContact(sound, finishing));
            return true;
        }

        private System.Collections.IEnumerator HarvestContact(string sound, bool finishing)
        {
            float due = Time.time + LastLightHeldItem.ContactTime;
            while (Time.time < due) yield return null;
            var contact = TryGetComponent<Collider>(out var surface) ? surface.bounds.center : transform.position;
            LastLightSfx.PlayAt(sound, contact, .72f);
            var chips = LastLightWorldParticles.Create(transform.parent, "采集碎屑");
            if (chips)
            {
                LastLightWorldParticles.Burst(chips, contact, Vector3.up, finishing);
                Destroy(chips.gameObject, 1.2f);
            }
            if (finishing && completed)
            {
                LastLightSfx.Play("pickup", .65f);
                gameObject.SetActive(false);
            }
        }

        private bool Collect(LastLightPlayer player, Supply item, string message)
        {
            if (!player.Inventory.TryAdd(item, 2))
            {
                player.Notify("背包和快捷栏已满");
                return false;
            }
            completed = true;
            gameObject.SetActive(false);
            player.BeginHarvest(player.Inventory.MainHand);
            LastLightSfx.Play("pickup", .8f);
            player.Notify(message);
            return true;
        }

        public string Prompt()
        {
            if (completed) return label + " · 已完成";
            if (kind == ObjectKind.Bridge) return "修复木桥 · 4 木料";
            if (kind == ObjectKind.Tower) return "点亮灯塔 · 6 木料 / 4 石料";
            return label;
        }
    }
}
