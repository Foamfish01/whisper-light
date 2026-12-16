using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private static readonly string[] JobNames = { "巡灯札记", "湖岸补给线", "两处驿火", "双驿折光", "潮声来信", "循光安家", "窗下的回信", "三盏窗灯", "石缝藏灯", "借火渡霜", "衔回朝阳", "风停在灯下", "归途有灯", "雾里听钟", "青火守夜" };
        private static readonly int[] LogSites = { 0, 1, 2 };
        private readonly bool[] jobPaid = new bool[JobNames.Length];
        private bool radioRegistered;
        private int trackedJob = -1;
        private bool followMain;
        internal bool FollowingMain => followMain || trackedJob < 0;
        internal bool HasDeskLetter => !radioRegistered && patrolRadio && WindowAvailable && !windowSolved &&
            forestGuard && !forestGuard.Defeated && !BothTowersLit &&
            (transform.position-ClearAreaCenter).sqrMagnitude<64f;
        private LastLightObject patrolRadio;

        private void InstallPatrolRadio()
        {
            var prop = respawnPoint.parent.Find("SM_Radio_01_234");
            if (!prop || !prop.GetComponent<Collider>() || prop.GetComponent<LastLightObject>()) return;
            patrolRadio = prop.gameObject.AddComponent<LastLightObject>();
            patrolRadio.kind = ObjectKind.PatrolRadio;
            patrolRadio.label = "巡灯电台";
        }

        private PatrolSite FindPatrol(LastLightObject target)
        {
            foreach (var site in patrols)
                if (site.chest == target || site.brazier == target) return site;
            return null;
        }

        internal bool UsePatrolChest(LastLightObject target)
        {
            PatrolSite site = FindPatrol(target);
            if (site == null || site.claimed || !site.Defeated) return false;
            bool windGift=site.species==DuskKind.Wind;
            if (!Inventory.TryAddPatrolReward(site.wood, site.stone, site.glow, windGift ? Supply.CampfireKit : Supply.Empty))
            {
                SetProgressNotice("背包空间不足");
                return false;
            }
            site.claimed = target.completed = true;
            LastLightSfx.PlayAt(site.roaming?"glade_parcel":"chest_open", target.transform.position, .73f);
            SetProgressNotice($"木 {site.wood} · 石 {site.stone} · 辉光 {site.glow}");
            if (windGift) SetProgressNotice("取回篝火 · 在风台旁布灯");
            if (IsWindowPatrol(site)) CollectWindowPart(site);
            RequestProgressSave();
            return true;
        }

        internal bool UsePatrolBrazier(LastLightObject target)
        {
            PatrolSite site = FindPatrol(target);
            if (site == null || !site.Defeated || target.completed) return false;
            if (site.spirit) return KindleDusk(site,false);
            if (!Inventory.TrySpend(2, 1, 1)) return false;
            IgnitePatrolBrazier(target, false);
            RefreshRelayHalos();
            RequestProgressSave();
            return true;
        }

        private static void IgnitePatrolBrazier(LastLightObject target, bool restored)
        {
            target.completed = true;
            target.beacon.GetComponent<LastLightTowerFlame>().Ignite(restored);
        }

        internal string PatrolObjectHint(LastLightObject target)
        {
            if (target && target.kind==ObjectKind.PatrolRadio)
            {
                if (!radioRegistered) return "领取山谷委托";
                if (ReadyJob() >= 0) return "领取委托报酬";
                return trackedJob >= 0 ? JobNames[trackedJob] + " · 任务簿" : "选择委托";
            }
            PatrolSite site = FindPatrol(target);
            if (site == null) return null;
            if (site.spirit)
            {
                if (!site.Defeated) return site.spirit.Hint;
                if (target==site.brazier) return target.completed ? (site.court!=null?WatchService(site):null) : DuskStep(site);
            }
            if (!site.Defeated) return site==BellCamp ? "蓄光打断窃光" : "雾中有守卫";
            if (IsWindowPatrol(site)) return site==BellCamp ? "取回钟舌和灯材" : "取回曲谱和灯材";
            if (target == site.brazier && target.completed)
                return RelayOpen ? (target == EastFire ? "借光去南坡" : "借光去东坡") :
                    target == EastFire && HasRelay ? RelayHint(relays[0].lens) : null;
            if (target == site.brazier) return "添柴点火 · 木 2 石 1 辉光 1";
            return $"木 {site.wood} · 石 {site.stone} · 辉光 {site.glow}";
        }

        internal bool UsePatrolRadio()
        {
            if (!radioRegistered)
            {
                radioRegistered = true;
                if (!CanTrack(trackedJob)) trackedJob = WindowAvailable ? WindowJob : 0;
                followMain = false;
                ui.FollowJourney();
                LastLightSfx.Play("ui_click", .46f);
                RequestProgressSave();
                return true;
            }
            int ready = ReadyJob();
            if (ready >= 0)
            {
                if (ready>=8) return PayDusk(ready);
                Supply kit = ready == WindowJob ? Supply.CampfireKit : ready == LetterJob ? Supply.HangingLampKit : ready == 0 ? Supply.HangingLampKit : ready == 4 ? Supply.CampfireKit : (ready == 2 || ready == 5) ? Supply.BeaconKit : Supply.Empty;
                if (!Inventory.TryAddPatrolReward(ready == 1 ? 5 : 0, ready == 1 ? 4 : 0, ready == 1 ? 3 : ready == 3 ? 4 : ready == WindowJob ? 2 : ready == LetterJob ? 3 : 0, kit))
                {
                    SetProgressNotice("背包空间不足");
                    return false;
                }
                LastLightSfx.Play("pickup", .61f);
                SetProgressNotice(ready == WindowJob ? "收到了回信 · 篝火和辉光 ×2" : ready == LetterJob ? "三家回礼 · 挂灯和辉光 ×3" : ready == 4 ? "获得篝火" : ready == 0 ? "获得挂灯" : ready == 1 ? "获得远行补给" : ready == 3 ? "获得辉光 ×4" : "获得石灯塔");
                SettleCommission(ready);
                return true;
            }
            ui.OpenJournal();
            return true;
        }

        private int PaidCommissions
        {
            get
            {
                int count=0;
                foreach(bool paid in jobPaid)if(paid)count++;
                return count;
            }
        }

        // A radio hand-in is final. A ready objective (e.g. a removable lamp) can still change.
        private void SettleCommission(int job)
        {
            jobPaid[job]=true;
            if(trackedJob==job){trackedJob=-1;followMain=true;}
            RequestProgressSave();
            if(!FinaleReady || sunbird || Daybreak)return;
            TrackMainJourney();
            SummonSunbird();
            SaveProgress();
        }

        private (string completed,string destination,Transform target,string landmark) RemainingCommissions()
        {
            string progress=$"山谷委托  {PaidCommissions}/{jobPaid.Length}";
            if(patrolRadio && (!radioRegistered || ReadyJob()>=0))
                return (progress,radioRegistered?"到巡灯电台领奖":"到巡灯电台登记",NearbyRadio(),"巡灯电台");
            foreach(int job in WindowJobOrder)
                if(GuideFor(job,out var next))
                    return (progress,next.destination,next.target,next.landmark);
            return (progress,"查看任务簿",patrolRadio?NearbyRadio():null,"巡灯电台");
        }

        private bool CanTrack(int job) => radioRegistered && CanQueue(job);

        private bool CanQueue(int job)
        {
            if (!patrolRadio || job < 0 || job >= jobPaid.Length || jobPaid[job]) return false;
            if (job>=8) return DuskAvailable(job);
            if (job == WindowJob) return WindowAvailable;
            if (job == LetterJob) return LettersAvailable;
            if (job == 3) return HasRelay;
            if (job == 4) return patrols[10].chest && patrols[11].chest;
            return true;
        }

        // A change of destination never forfeits the selected commission or its progress.
        internal void TrackMainJourney()
        {
            followMain = true;
            ui.FollowJourney();
            RequestProgressSave();
        }

        internal bool HasCommissionBook => radioRegistered;
        internal static int JournalCount => WindowJobOrder.Length;
        internal int JournalSelection => FollowingMain ? 0 : Array.IndexOf(WindowJobOrder,trackedJob)+1;
        internal string JournalTitle(int row)
        {
            if(row==0) return "主线";
            int id=WindowJobOrder[row-1];
            return JobNames[id]+(jobPaid[id]?"  ·  已结":radioRegistered && CanQueue(id) && JobReady(id)?"  ·  待领":"");
        }

        internal (string title,string next,bool available) JournalPreview(int row)
        {
            if(row==0)
            {
                var main=MainJourney();
                return (main.completed,main.destination,true);
            }
            int id=WindowJobOrder[row-1];
            if(jobPaid[id])return (JobNames[id],"报酬已领取",false);
            if(!GuideFor(id,out var g,true))return (JobNames[id],"暂无可追踪的去处",false);
            return (g.completed,radioRegistered ? g.destination : "登记后  ·  "+g.destination,true);
        }

        internal bool TrackJournal(int row)
        {
            if(row<0 || row>JournalCount) return false;
            if(row==0) { TrackMainJourney(); return true; }
            int id=WindowJobOrder[row-1];
            if(!GuideFor(id,out _))return false;
            trackedJob=id;
            followMain=false;
            ui.FollowJourney();
            RequestProgressSave();
            return true;
        }

        private int ReadyJob()
        {
            if (trackedJob >= 0 && JobReady(trackedJob)) return trackedJob;
            for (int i = 0; i < jobPaid.Length; i++) if (JobReady(i)) return i;
            return -1;
        }

        private bool JobReady(int job)
        {
            if (jobPaid[job]) return false;
            if (job>=8) return DuskComplete(job);
            if (job == WindowJob) return windowSolved;
            if (job == LetterJob) return LettersAvailable && ReadLetters == havens.Length;
            if (job == 5) return LitHomes==havens.Length;
            if (job == 4) return patrols[10].claimed && patrols[11].claimed;
            if (job == 3) return RelayOpen;
            if (job == 0) return LogCount() == LogSites.Length;
            if (job == 1) return pierDeck && pierDeck.activeSelf && patrols[4].claimed && HasShoreLamp();
            return patrols[6].brazier && patrols[6].brazier.completed &&
                patrols[7].brazier && patrols[7].brazier.completed;
        }

        private int LogCount()
        {
            int count = 0;
            foreach (int index in LogSites) if (patrols[index].claimed) count++;
            return count;
        }

        private bool HasShoreLamp()
        {
            if (!patrols[4].chest) return false;
            foreach (var lamp in builtLights)
                if ((lamp.state.position - patrols[4].approach).sqrMagnitude <= 11f * 11f) return true;
            return false;
        }

        internal bool TryPatrolGuide(out (string completed, string destination, Transform target, string landmark) guide)
        {
            return GuideFor(trackedJob,out guide);
        }

        // Previewing a row must never change the selected quest, the map pin or the save.
        private bool GuideFor(int job, out (string completed,string destination,Transform target,string landmark) guide, bool preview=false)
        {
            guide=default;
            if (!CanQueue(job)) return false;
            if (!radioRegistered && !preview)
            {
                guide=(JobNames[job],"到巡灯电台登记",NearbyRadio(),"巡灯电台");
                return true;
            }
            string title = JobNames[job];
            if (job==WindowJob && WindowAvailable) return GuideWindow(out guide);
            if (job==LetterJob && !JobReady(job)) return GuideLetters(out guide);
            if (JobReady(job))
            {
                guide = (title, "到巡灯电台领奖", NearbyRadio(), "巡灯电台");
                return true;
            }

            if (job>=8) return DuskGuide(job,out guide);
            if (job == 5) return GuideHomes(out guide);
            LastLightObject marker;
            string destination;
            if (job == 0)
            {
                PatrolSite site = null;
                foreach (int index in LogSites)
                {
                    if (!patrols[index].claimed && (site == null ||
                            (transform.position - patrols[index].center).sqrMagnitude <
                            (transform.position - site.center).sqrMagnitude)) site = patrols[index];
                }
                if (site == null || !site.chest) return false;
                title += $" {LogCount()}/{LogSites.Length}";
                marker = site.chest;
                destination = site.Defeated ? "取回" + site.name + "札记" : "清理" + site.name + "守卫";
            }
            else if (job == 1)
            {
                PatrolSite west = patrols[4];
                bool boardwalk = pierDeck && pierDeck.activeSelf;
                if (!boardwalk && pierRepairWest)
                {
                    marker = pierRepairWest;
                    destination = "修复浅湾栈桥";
                }
                else
                {
                    marker = west.chest;
                    destination = !west.Defeated ? "击败西岸守卫" : !west.claimed ? "取走西岸物资" : "在西岸补给站旁布灯";
                }
            }
            else if (job == 4)
            {
                var west = patrols[10]; var north = patrols[11];
                var site = west.claimed ? north : north.claimed ? west :
                    (transform.position-west.center).sqrMagnitude < (transform.position-north.center).sqrMagnitude ? west : north;
                marker = site.chest;
                title += west.claimed || north.claimed ? " 1/2" : " 0/2";
                destination = site.Defeated ? "打开" + site.name + "的箱子" : "前往" + site.name + " · 蓄光打断潮声";
            }
            else if (job == 3)
            {
                if (!HasRelay) return false;
                if (!EastFire.completed || RelayLoop)
                {
                    var site = !EastFire.completed ? patrols[6] : patrols[7];
                    marker = site.brazier;
                    destination = site.Defeated ? "点亮" + site.name + "火盆" : "击败" + site.name + "守卫";
                }
                else
                {
                    marker = relays[0].Locked ? relays[1].lens : relays[0].lens;
                    destination = RelayHint(marker);
                }
            }
            else
            {
                PatrolSite east = patrols[6], south = patrols[7];
                bool eastLit = east.brazier && east.brazier.completed;
                bool southLit = south.brazier && south.brazier.completed;
                title += eastLit || southLit ? " 1/2" : " 0/2";
                var site = eastLit ? south : southLit ? east :
                    (transform.position - east.center).sqrMagnitude < (transform.position - south.center).sqrMagnitude ? east : south;
                marker = site.brazier;
                destination = site.Defeated ? "点亮" + site.name : "击败" + site.name + "守卫";
            }
            if (!marker) return false;
            guide = (title, destination, marker.transform, marker.label);
            return true;
        }

        private void CapturePatrolProgress(Action<string, bool> record)
        {
            CaptureRelay(record);
            record("patrol.radio", radioRegistered);
            for (int i = 0; i < jobPaid.Length; i++) record("patrol.job." + i, jobPaid[i]);
            foreach (var site in patrols)
            {
                if (!site.chest) continue;
                record("patrol." + site.id + ".guard", site.radius > 0 && site.Defeated);
                record("patrol." + site.id + ".loot", site.claimed);
                record("patrol." + site.id + ".fire", site.brazier && site.brazier.completed);
            }
        }

        private void RestorePatrolProgress(Dictionary<string, int> world)
        {
            radioRegistered = world.ContainsKey("patrol.radio");
            for (int i = 0; i < jobPaid.Length; i++) jobPaid[i] = world.ContainsKey("patrol.job." + i);
            bool cleared = false;
            foreach (var site in patrols)
            {
                if (!site.chest) continue;
                string key = "patrol." + site.id;
                bool fire = site.brazier && world.ContainsKey(key + ".fire");
                site.claimed = world.ContainsKey(key + ".loot");
                site.chest.RestoreChest(site.claimed);
                if (site.radius > 0 && (fire || site.claimed || world.ContainsKey(key + ".guard")))
                {
                    if (site.wisp) site.wisp.SetDefeated(true);
                    if (site.shell) site.shell.SetDefeated(true);
                    if (site.tide) site.tide.SetDefeated(true);
                    if (site.spirit) site.spirit.SetDefeated(true);
                    cleared = site.cleared = true;
                    if(site.releasedLife)site.releasedLife.SetActive(true);
                }
                if (fire)
                {
                    IgnitePatrolBrazier(site.brazier,true);
                    if (site.spirit) ReleaseDusk(site,true);
                }
            }
            RestoreRelay(world);
            if (cleared) RebuildPatrolClear();
        }
    }
}
