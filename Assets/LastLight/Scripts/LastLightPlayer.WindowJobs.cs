using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {

        // Low / middle / high. Each return visit adds a beat, not a shorter deadline.
        private static readonly int[][] Tunes = { new[]{0,2,1},new[]{2,0,2,1},new[]{1,0,2,1,2} };
        private static readonly string[] BellKeys={"蓝灯","青灯","金灯"};
        private static readonly string[] BellNotes={"glade_note0","glade_note1","glade_note2"};
        private static readonly string[] AwayLines={
            "空船靠岸，舱里盛着半轮月亮。",
            "山上雾散了。你点的灯，像极了那晚的星火。",
            "退潮时，我看见守灯人的影子走过水面。"
        };
        private bool rehearsing, listening;
        private float beatAt, refrainAt=-100, glowAt=-100;
        private int beat, answered;
        private bool CanChime => windowRead && MistCamp.claimed && BellCamp.claimed;

        internal string LetterPropHint(LastLightObject node)
        {
            if(node==windowDesk)return windowSolved?"循光返回塔屋":windowRead?"重读回信":"读桌上的信";
            if(node==windowClock)return !CanChime?"缺少钟舌或曲谱":rehearsing?"听完钟声再回应":listening?"再听一遍":
                windowSolved && playedTonight?"自由试音":"听灯钟 · 播放";
            if(node.kind==ObjectKind.WindowChime)return node.label;
            for(int i=0;i<havenMail.Length;i++) if(node==havenMail[i])
                return replies[i]?"重读家书":havens[i].Lit?"灯下读信":"点亮院里归火";
            return null;
        }

        private void RegisterPostJob(int job)
        {
            if(!patrolRadio)return;
            if (!radioRegistered) { followMain=false; ui.FollowJourney(); }
            radioRegistered=true;
            if (trackedJob<0 && !jobPaid[job]) trackedJob=job;
        }

        internal bool UseLetterProp(LastLightObject node)
        {
            if(!node)return false;
            if(node.kind==ObjectKind.HavenLetter)
            {
                int i=Array.IndexOf(havenMail,node);
                if(i<0)return false;
                if(!havens[i].Lit){SetProgressNotice("归火亮起后再读信");return false;}
                if(!replies[i])
                {
                    if(!Inventory.TryAdd(Supply.GlowShard,1)){SetProgressNotice("留一格收下辉光");return false;}
                    replies[i]=true;
                    RegisterPostJob(LetterJob);
                    if(keepsakes[i])keepsakes[i].SetActive(true);
                    SendLetterGlow(node.transform.position+Vector3.up,viewMotion.position);
                    LastLightSfx.PlayAfter("glade_note"+i,.23f,.48f,node.transform.position);
                    RequestProgressSave();
                }
                LastLightSfx.PlayAt("glade_paper",node.transform.position,.62f);
                SetProgressNotice(AwayLines[i]);
                return true;
            }
            if(!WindowAvailable)return false;
            if(node==windowDesk)
            {
                if(windowSolved)
                {
                    if(!homeBed || CombatRecent){SetProgressNotice("脱离战斗后再返塔");return false;}
                    destinations.Clear();destinations.Add(homeBed);
                    if(!TravelLight(homeBed)){SetProgressNotice("床边没有落脚处");return false;}
                    SetProgressNotice(jobPaid[WindowJob]?"回到塔屋":"回到塔屋 · 电台有回信");
                    return true;
                }
                RegisterPostJob(WindowJob);
                windowRead=true;
                LastLightSfx.PlayAt("glade_paper",node.transform.position,.7f);
                LastLightSfx.PlayAfter("glade_note1",.32f,.34f,node.transform.position);
                SetProgressNotice(CanChime?"曲谱齐了，去听灯钟。":"别吹灭窗下的灯。我循着钟声回家。");
                SendLetterGlow(porch.Center,viewMotion.position);
                RequestProgressSave();
                return true;
            }
            if(node==windowClock)
            {
                if(!CanChime)
                {
                    SetProgressNotice(!windowRead?"先读窗下邮桌的信":!MistCamp.claimed?"曲谱在落信坡的箱里":"钟舌在旧钟场的箱里");
                    return false;
                }
                if(rehearsing)return false;
                StartChimes();
                return true;
            }
            for(int i=0;i<3;i++) if(chimes[i].node==node) return AnswerChime(i);
            return false;
        }

        private void CollectWindowPart(PatrolSite site)
        {
            bool mist=site==MistCamp;
            SetProgressNotice(mist?"曲谱 · 木 2 石 1 辉光 1":"钟舌 · 木 1 石 2 辉光 1");
            LastLightSfx.PlayAfter(mist?"glade_paper":"glade_latch",.18f,.65f,site.center);
            SendLetterGlow(site.chest.transform.position+Vector3.up*.8f,viewMotion.position);
            if(windowRead && !windowSolved)RegisterPostJob(WindowJob);
        }

        private void StartChimes()
        {
            rehearsing=true;listening=false;answered=beat=0;
            beatAt=Time.time+.56f;
            LastLightSfx.PlayAt("glade_clock",windowClock.transform.position,.59f);
            SetProgressNotice("看三盏灯 · 记住亮起的顺序");
        }

        private void SoundChime(int n,float volume)
        {
            var lamp=chimes[n];
            lamp.struck=Time.time;
            LastLightSfx.PlayAt(BellNotes[n],lamp.Center,volume,0);
        }

        private void CancelChimes()
        {
            rehearsing=listening=false;
            beat=answered=0;
        }

        private void ResetWindowEvening()
        {
            CancelChimes();
            if(!windowSolved || !playedTonight)return;
            nextTune=nextTune==1?2:1;
            playedTonight=false;
            RequestProgressSave();
        }

        private bool AnswerChime(int n)
        {
            if(rehearsing)return false;
            SoundChime(n,.77f);
            if(!listening)
            {
                if(!windowSolved)SetProgressNotice(CanChime?"先拨动旁边的座钟":"去钟台看看少了什么");
                return true;
            }
            var score=Tunes[nextTune];
            if(score[answered]!=n)
            {
                LastLightSfx.PlayAfter("glade_clock",.18f,.42f,windowClock.transform.position);
                StartChimes();
                beatAt=Time.time+1.06f;
                SetProgressNotice("钟声错开了 · 再听一次");
                return true;
            }
            if(++answered<score.Length)
            {
                SendLetterGlow(chimes[n].Center,windowClock.transform.position+Vector3.up*1.26f);
                SetProgressNotice($"已应答 {answered}/{score.Length}");
                return true;
            }
            CancelChimes();
            bool first=!windowSolved;
            if (first)
            {
                windowSolved=playedTonight=true;
                LightWindow(false);
                RegisterPostJob(WindowJob);
                SetProgressNotice("回信到了 · 邮桌可直达塔屋");
                RequestProgressSave();
            }
            else if(!playedTonight)
            {
                if (Inventory.TryAdd(Supply.GlowShard,1))
                {
                    playedTonight=true;
                    SetProgressNotice("守夜酬礼 · 辉光 ×1");
                    RequestProgressSave();
                }
                else SetProgressNotice("背包已满 · 腾空后可再奏");
            }
            else SetProgressNotice("钟声传回瞭望塔");
            refrainAt=Time.time;
            LastLightSfx.PlayAfter("prism_link",.16f,.52f,windowClock.transform.position);
            LastLightSfx.PlayAfter("glade_note0",.48f,.38f,chimes[0].Center);
            LastLightSfx.PlayAfter("glade_note2",.72f,.38f,chimes[2].Center);
            return true;
        }

        private void LightWindow(bool loaded)
        {
            clockStart=Time.time;
            foreach(var l in postLamps)WarmPostLamp(l,loaded);
            if(returningFlock)returningFlock.gameObject.SetActive(true);
            if(!loaded)RebuildLightMap();
        }

        private void FreeWindowLight(PatrolSite site)
        {
            var lamp=site==BellCamp?bellLamp:slopeLamp;
            if(lamp==null)return;
            WarmPostLamp(lamp,false);
            LastLightSfx.PlayAt("prism_ember",lamp.Center,.59f);
            SendLetterGlow(site.center+Vector3.up*1.33f,lamp.Center);
        }

        private void GuideCamp(PatrolSite s,out (string completed,string destination,Transform target,string landmark) g)
        {
            string title=MistCamp.claimed?"曲谱已收好":BellCamp.claimed?"钟舌已收好":"窗下的回信";
            if(s.Defeated)g=(title,s==BellCamp?"开箱取回钟舌":"开箱取回曲谱",s.chest.transform,s.name);
            else if(s==BellCamp)g=(title,"蓄光击中伏壳兽，打断窃光",s.shell?s.shell.transform:s.chest.transform,"失声钟场");
            else g=(title,"驱散落信坡的雾灵",s.wisp?s.wisp.transform:s.chest.transform,"落信坡");
        }

        private bool GuideWindow(out (string completed,string destination,Transform target,string landmark) g)
        {
            bool upstairs=(transform.position-ClearAreaCenter).sqrMagnitude<10*10;
            if(windowSolved)
            {
                g=upstairs?("窗下的灯亮了","到电台收回信",patrolRadio.transform,"巡灯电台"):
                    ("窗下的灯亮了","邮桌借光返塔",windowDesk.transform,"窗下邮桌");
                return true;
            }
            if(!windowRead)
            {
                g=("窗下的回信",upstairs?"下楼，读邮桌上的信":"读邮桌上的信",windowDesk.transform,"窗下邮桌");
                return true;
            }
            if(!CanChime)
            {
                bool mist=!MistCamp.claimed && (BellCamp.claimed ||
                    (transform.position-MistCamp.center).sqrMagnitude <= (transform.position-BellCamp.center).sqrMagnitude);
                GuideCamp(mist?MistCamp:BellCamp,out g);return true;
            }
            if(listening)
            {
                int note=Tunes[nextTune][answered];
                g=($"钟声 {answered}/{Tunes[nextTune].Length}","按顺序敲灯 · 可用灯矢",chimes[note].node.transform,BellKeys[note]);
                return true;
            }
            g=("钟舌和曲谱已齐",rehearsing?"看灯，听完再敲":"拨动座钟，听三声",windowClock.transform,"听灯钟");
            return true;
        }

        private bool GuideLetters(out (string completed,string destination,Transform target,string landmark) g)
        {
            g=default;
            if(!LettersAvailable)return false;
            int nearest=-1;float d=float.MaxValue;
            for(int i=0;i<havens.Length;i++)
            {
                if(replies[i])continue;
                float score=(havens[i].at-transform.position).sqrMagnitude;
                if(score<d){d=score;nearest=i;}
            }
            if(nearest<0)return false;
            var h=havens[nearest];
            var marker=h.Lit?havenMail[nearest]:!h.cache.completed?h.cache:h.fire;
            g=($"三盏窗灯 {ReadLetters}/3",h.Lit?"读桌上的信":!h.cache.completed?"取院里的行粮":"点燃院里的归火",marker.transform,h.name);
            return true;
        }

        private void CaptureWindowPost(Action<string,bool> record)
        {
            record("mail.read",windowRead);
            record("mail.chimes",windowSolved);
            record("mail.evening",playedTonight);
            record("mail.tune1",nextTune==1);
            record("mail.tune2",nextTune==2);
            record("mail.tracked",trackedJob==WindowJob);
            record("mail.away",trackedJob==LetterJob);
            for(int i=0;i<3;i++)record("mail."+havens[i].id,replies[i]);
        }

        private void RestoreWindowPost(Dictionary<string,int> world)
        {
            windowRead=world.ContainsKey("mail.read");
            windowSolved=world.ContainsKey("mail.chimes");
            playedTonight=world.ContainsKey("mail.evening");
            nextTune=world.ContainsKey("mail.tune1")?1:world.ContainsKey("mail.tune2")?2:0;
            if(radioRegistered && world.ContainsKey("mail.tracked") && WindowAvailable && !jobPaid[WindowJob])trackedJob=WindowJob;
            if(radioRegistered && world.ContainsKey("mail.away") && LettersAvailable && !jobPaid[LetterJob])trackedJob=LetterJob;
            if(MistCamp.Defeated)WarmPostLamp(slopeLamp,true);
            if(BellCamp.Defeated)WarmPostLamp(bellLamp,true);
            if(windowSolved)LightWindow(true);
            for(int i=0;i<3;i++)
            {
                replies[i]=world.ContainsKey("mail."+havens[i].id);
                if(keepsakes[i])keepsakes[i].SetActive(replies[i]);
            }
        }
    }
}
