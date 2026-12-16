using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private const int MaxSaveBytes = 4 * 1024 * 1024;
        private const int ProgressVersion = 4;
        internal const int ProgressSlots = 5;
        private const string BedCheckpoint = "lookout.bed";
        private const string WispId = "forest.wisp";
        private const string CacheId = "forest.cache";
        private const string WardId = "forest.ward";
        private const string ForestBossId = "forest.boss";
        private const string ForestTowerId = "forest.tower";
        private const string ForestSideLampId = "forest.side-lamp";
        private const string GuideLampId = "forest.guide-lamp";
        private const string LakeGuardId = "lake.guard";
        private const string LakeTowerId = "lake.tower";
        private const string SupplyLampId = "forest.supply-lamp";
        private const string PierId = "lake.pier";
        private const string AnglerId = "lake.angler";
        private const string AnglerRewardId = "lake.angler-reward";

        [Serializable]
        private sealed class ProgressFile
        {
            public int version;
            public string checkpoint;
            public int charts;
            public Vector2[] chartOrigins;
            public string grove;
            public Vector2 mapMark;
            public string markName;
            public string haven;
            public int selected;
            // Old saves default to zero and retain the original mail.* fallback.
            public int commission, lightScars;
            public int heartRank,lightRank,strideRank;
            public bool daybreak;
            public bool mainRoute, deferPin;
            public LastLightInventory.Slot[] pack;
            public LastLightInventory.Slot[] storage;
            public WorldState[] world;
            public BuiltLightState[] lights;
            public LostPack[] recoveries;
        }

        [Serializable]
        private struct WorldState
        {
            public string id;
            public int stage;
        }

        private enum ReadResult { Missing, Valid, Invalid, Future }

        private readonly List<LastLightObject> progressNodes = new List<LastLightObject>();
        private string progressPath;
        private bool progressDirty, progressProtected, recoveredBackup, creatingProgress;
        private int savedPackVersion, savedStorageVersion;
        private float nextSaveAt, progressNoticeUntil;
        private string progressNotice;

        internal string ProgressNotice => Time.unscaledTime < progressNoticeUntil ? progressNotice : null;

        private bool ProgressChanged => progressPath != null && !progressProtected &&
            (progressDirty || savedPackVersion != Inventory.Version || savedStorageVersion != towerStorage.Version);

        private static string ProgressSlotPath(int slot) => Path.Combine(Application.persistentDataPath,
            slot == 0 ? "last-light-progress.json" : $"last-light-progress-{slot + 1}.json");

        private void PrepareProgress()
        {
            if (!TowerStorageAvailable()) return;
            foreach (var node in FindObjectsOfType<LastLightObject>(true))
            {
                if (node.gameObject.scene == gameObject.scene && !string.IsNullOrEmpty(node.ProgressId))
                    progressNodes.Add(node);
            }
        }

        internal string ProgressSlotLabel(int slot, out bool readable, out bool empty)
        {
            string file = ProgressSlotPath(slot);
            if (File.Exists(file + ".delete") && !FinishProgressDeletion(file))
            {
                readable = empty = false;
                return "待完成删除";
            }

            ReadResult main = ReadProgress(file, out _, out _);
            ReadResult backup = main == ReadResult.Valid || main == ReadResult.Future
                ? ReadResult.Missing : ReadProgress(file + ".bak", out _, out _);
            readable = main == ReadResult.Valid || backup == ReadResult.Valid;
            empty = main == ReadResult.Missing && backup == ReadResult.Missing;
            if (empty) return "空档";
            if (!readable)
                return main == ReadResult.Future || backup == ReadResult.Future ? "版本较新" : "无法读取";
            string validPath = main == ReadResult.Valid ? file : file + ".bak";
            return File.GetLastWriteTime(validPath).ToString("MM-dd  HH:mm");
        }

        internal bool StartProgressSlot(int slot, bool resume)
        {
            if (!TowerStorageAvailable() || slot < 0 || slot >= ProgressSlots || progressPath != null) return false;
            ProgressSlotLabel(slot, out bool readable, out bool empty);
            if (resume ? !readable : !empty) return false;

            progressPath = ProgressSlotPath(slot);
            if (resume && LoadProgress()) return true;
            if (!resume)
            {
                creatingProgress = true;
                try { if (SaveProgress()) return true; }
                finally { creatingProgress = false; }
            }
            progressPath = null;
            progressProtected = recoveredBackup = false;
            return false;
        }

        internal bool DeleteProgressSlot(int slot)
        {
            if (slot < 0 || slot >= ProgressSlots || progressPath != null) return false;
            string file = ProgressSlotPath(slot);
            string marker = file + ".delete";
            try
            {
                if (!File.Exists(marker) && !File.Exists(file) && !File.Exists(file + ".bak"))
                    return false;

                // Record confirmation before deleting either copy so backup recovery cannot revive this slot.
                using (var stream = new FileStream(marker, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                    stream.Flush(true);
            }
            catch (Exception error) when (IsProgressIoError(error))
            {
                Debug.LogWarning("Last Light could not mark the save for deletion: " + error.Message);
                return false;
            }
            return FinishProgressDeletion(file);
        }

        private static bool FinishProgressDeletion(string file)
        {
            try
            {
                File.Delete(file + ".bak");
                File.Delete(file);
                File.Delete(file + ".delete");
                return true;
            }
            catch (Exception error) when (IsProgressIoError(error))
            {
                Debug.LogWarning("Last Light could not finish deleting the save: " + error.Message);
                return false;
            }
        }

        private bool LoadProgress()
        {
            ReadResult result = ReadProgress(progressPath, out ProgressFile data, out var world);
            if (result != ReadResult.Valid)
            {
                if (result == ReadResult.Future)
                {
                    ProtectProgress("存档版本较新");
                    return false;
                }

                ReadResult backup = ReadProgress(progressPath + ".bak", out data, out world);
                if (backup != ReadResult.Valid)
                {
                    if (result != ReadResult.Missing || backup != ReadResult.Missing)
                        ProtectProgress(backup == ReadResult.Future ? "存档版本较新" : "存档无法读取");
                    return false;
                }

                recoveredBackup = true;
                RequestProgressSave();
                SetProgressNotice("已从备份恢复");
            }

            Inventory.RestoreSlots(data.pack, data.selected);
            towerStorage.RestoreSlots(data.storage);
            RestoreWorld(world);
            RestoreGrove(data.grove);
            RestoreBuiltLights(data.lights);
            RestoreRecoveries(data.recoveries);
            RestoreBinding(data.haven);
            Daybreak=data.daybreak && FinaleReady;
            RestoreAtlas(data);
            if (data.commission > 0) trackedJob = CanQueue(data.commission-1) ? data.commission-1 : -1;
            followMain = data.mainRoute;
            ui.DeferPin = data.deferPin && HasAtlasMark;
            ranks[0]=Mathf.Clamp(data.heartRank,0,GlowPrices.Length);
            ranks[1]=Mathf.Clamp(data.lightRank,0,GlowPrices.Length);
            ranks[2]=Mathf.Clamp(data.strideRank,0,GlowPrices.Length);
            lightScars = Mathf.Clamp(data.lightScars, 0, MaxScars);
            savedPackVersion = Inventory.Version;
            savedStorageVersion = towerStorage.Version;
            Respawn();
            if(Daybreak)RestoreDay();else if(FinaleReady)SummonSunbird();
            return true;
        }

        private bool TowerStorageAvailable() => towerStorage != null && respawnPoint &&
            respawnPoint.name == "Bedside respawn" && gameObject.scene.name == "LastLight";

        private void ProtectProgress(string message)
        {
            progressProtected = true;
            SetProgressNotice(message);
        }

        private static ReadResult ReadProgress(string file, out ProgressFile data, out Dictionary<string, int> world)
        {
            data = null;
            world = null;
            try
            {
                if (new FileInfo(file).Length > MaxSaveBytes) return ReadResult.Invalid;
                data = JsonUtility.FromJson<ProgressFile>(File.ReadAllText(file));
                if (data == null) return ReadResult.Invalid;
                if (data.version > ProgressVersion) return ReadResult.Future;
                if (!ValidRecoveries(data.recoveries) || !ValidGrove(data.grove) || data.version < 1 || data.checkpoint != BedCheckpoint ||
                    data.selected < 0 || data.selected >= LastLightInventory.HotbarSize ||
                    !LastLightInventory.ValidSlots(data.pack, LastLightInventory.SlotCount) ||
                    !LastLightInventory.ValidSlots(data.storage, StorageSize) || data.world == null || !ValidBuiltLights(data.lights))
                    return ReadResult.Invalid;

                world = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (WorldState entry in data.world)
                {
                    if (string.IsNullOrEmpty(entry.id) || entry.stage < 1 || entry.stage > 2 ||
                        world.ContainsKey(entry.id)) return ReadResult.Invalid;
                    world.Add(entry.id, entry.stage);
                }
                return ReadResult.Valid;
            }
            catch (FileNotFoundException) { return ReadResult.Missing; }
            catch (DirectoryNotFoundException) { return ReadResult.Missing; }
            catch (Exception error) when (IsProgressIoError(error) || error is ArgumentException)
            {
                Debug.LogWarning("Last Light could not read progress: " + error.Message);
                return ReadResult.Invalid;
            }
        }

        private void RestoreWorld(Dictionary<string, int> world)
        {
            if (forestGuard && (world.ContainsKey(WispId) || world.ContainsKey(CacheId)))
                forestGuard.SetDefeated(true);
            if (forestCache) forestCache.RestoreChest(world.ContainsKey(CacheId));
            if (forestWard && world.ContainsKey(WardId)) IgniteForestWard(true);

            if (forestBoss && (world.ContainsKey(ForestBossId) || world.ContainsKey(ForestTowerId)))
                forestBoss.SetDefeated(true);
            if (forestTowerBeacon && world.ContainsKey(ForestTowerId)) IgniteForestTower(true);
            if (forestSideLamp && world.ContainsKey(ForestSideLampId)) BeginTowerLamp(forestSideLamp.beacon, 1.6f, true);
            if (forestTrailLamp && world.ContainsKey(GuideLampId))
            {
                BeginTowerLamp(forestTrailLamp.beacon, 1.7f, true);
                forestTrailLamp.completed = true;
            }

            if (lakeGuard && (world.ContainsKey(LakeGuardId) || world.ContainsKey(LakeTowerId)))
                lakeGuard.SetDefeated(true);
            if (lakeBeacon && world.ContainsKey(LakeTowerId)) IgniteLakeTower(true);
            if (trailSupply && world.ContainsKey(SupplyLampId)) IgniteTrailSupply(true);
            if (pierDeck && world.ContainsKey(PierId)) RestoreShorePier();
            foreach(var s in posts) s.visited=s.bed && world.ContainsKey(s.id);
            RestorePatrolProgress(world);
            RestoreWindowPost(world);
            foreach(var w in wicks) if(w.node && world.ContainsKey("wick."+w.id)) Kindle(w.node,true);
            foreach(var h in havens)
            {
                if(!h.fire) continue;
                h.cache.RestoreChest(world.ContainsKey("haven."+h.id+".cache"));
                if(world.ContainsKey("haven."+h.id+".lit")) IgniteHaven(h,true);
            }
            if (shoreAngler && world.ContainsKey(AnglerId))
                shoreAngler.SetDefeated(world.ContainsKey(AnglerRewardId), true);
            foreach (var node in progressNodes)
                if (world.TryGetValue(node.ProgressId, out int stage)) node.RestoreGathering(stage);
        }

        private ProgressFile CaptureProgress()
        {
            var world = new List<WorldState>();
            void Record(string id, bool done)
            {
                if (done) world.Add(new WorldState { id = id, stage = 1 });
            }

            Record(WispId, forestGuard && forestGuard.Defeated);
            Record(CacheId, forestCache && forestCache.completed);
            Record(WardId, forestWard && forestWard.completed);
            Record(ForestBossId, forestBoss && forestBoss.Defeated);
            Record(ForestTowerId, forestTowerBeacon && forestTowerBeacon.completed);
            Record(ForestSideLampId, forestSideLamp && forestSideLamp.beacon.enabled);
            Record(GuideLampId, forestTrailLamp && forestTrailLamp.completed);
            Record(LakeGuardId, lakeGuard && lakeGuard.Defeated);
            Record(LakeTowerId, lakeBeacon && lakeBeacon.completed);
            Record(SupplyLampId, trailSupply && trailSupply.completed);
            Record(PierId, pierDeck && pierDeck.activeSelf);
            Record(AnglerId, shoreAngler && shoreAngler.Defeated);
            Record(AnglerRewardId, shoreAngler && shoreAngler.RewardClaimed);
            foreach(var s in posts)Record(s.id,s.visited);
            CapturePatrolProgress(Record);
            CaptureWindowPost(Record);
            foreach(var w in wicks) Record("wick."+w.id,w.node && w.node.completed);
            foreach(var h in havens)
            {
                Record("haven."+h.id+".cache",h.cache && h.cache.completed);
                Record("haven."+h.id+".lit",h.Lit);
            }
            foreach (var node in progressNodes)
            {
                int stage = node.CaptureGathering();
                if (stage > 0) world.Add(new WorldState { id = node.ProgressId, stage = stage });
            }

            return new ProgressFile
            {
                version = ProgressVersion,
                grove = groveClear.Count==0?null:Convert.ToBase64String(groveMask),
                checkpoint = BedCheckpoint,
                haven = BoundKey(),
                charts = AtlasLevel, chartOrigins = chartOrigins, mapMark = AtlasMark, markName = AtlasMarkName,
                pack = Inventory.CaptureSlots(),
                storage = towerStorage.CaptureSlots(),
                selected = Inventory.SavedSelection,
                commission = trackedJob+1, mainRoute = followMain, deferPin = ui.DeferPin,
                lightScars = lightScars,
                daybreak=Daybreak,heartRank=ranks[0],lightRank=ranks[1],strideRank=ranks[2],
                world = world.ToArray(),
                recoveries = lostPacks.ToArray(),
                lights = CaptureBuiltLights()
            };
        }

        internal void RequestProgressSave() => progressDirty = true;

        private void AutosaveProgress()
        {
            if (ProgressChanged && Time.unscaledTime >= nextSaveAt) SaveProgress();
        }

        internal bool SaveProgress(bool feedback = false)
        {
            if (progressPath == null || progressProtected)
            {
                if (feedback) SetProgressNotice(progressProtected ? "存档受保护" : "此处无法保存");
                return false;
            }

            string staged = progressPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            nextSaveAt = Time.unscaledTime + .75f;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(progressPath));
                byte[] data = Encoding.UTF8.GetBytes(JsonUtility.ToJson(CaptureProgress()));
                if (data.Length > MaxSaveBytes) throw new IOException("Save size limit reached");
                using (var stream = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(data, 0, data.Length);
                    stream.Flush(true);
                }

                if (!creatingProgress && File.Exists(progressPath))
                    File.Replace(staged, progressPath, recoveredBackup ? null : progressPath + ".bak");
                else
                    File.Move(staged, progressPath);

                savedPackVersion = Inventory.Version;
                savedStorageVersion = towerStorage.Version;
                progressDirty = recoveredBackup = false;
                if (feedback) SetProgressNotice("进度已保存");
                return true;
            }
            catch (Exception error) when (IsProgressIoError(error))
            {
                nextSaveAt = Time.unscaledTime + 5f;
                SetProgressNotice("保存失败");
                Debug.LogWarning("Last Light could not save progress: " + error.Message);
                return false;
            }
            finally
            {
                try { if (File.Exists(staged)) File.Delete(staged); }
                catch (Exception error) when (IsProgressIoError(error)) { Debug.LogWarning(error.Message); }
            }
        }

        private static bool IsProgressIoError(Exception error) => error is IOException || error is UnauthorizedAccessException;

        private void SetProgressNotice(string text)
        {
            progressNotice = text;
            progressNoticeUntil = Time.unscaledTime + 4f;
        }
    }
}
