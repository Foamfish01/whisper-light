using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        // Each pair may be finished in either order. Identifiers for previously shipped jobs stay unchanged.
        private const int FirstDusk=27;
        private static readonly int[][] DuskTrails={new[]{27,28},new[]{29,30},new[]{31},new[]{32},new[]{39,40},new[]{41,42},new[]{43,44}};
        private bool duskVisible;

        private void TickDusk()
        {
            duskVisible=false;
            for(int i=FirstDusk;i<patrols.Length;i++)
            {
                var site=patrols[i];
                if(!site.spirit)continue;
                float sq=(site.center-transform.position).sqrMagnitude;
                site.spirit.Near(sq<(site.spirit.AwakeNearby?48*48:41*41));
                duskVisible|=sq<29*29 && (site.spirit.AwakeNearby || site.brazier && !site.brazier.completed || site.court!=null && Time.time-site.court.ignited<2.3f);
            }
        }

        private void DrawDusk(LastLightPrism fx)
        {
            for(int i=FirstDusk;i<patrols.Length;i++)
            {
                var site=patrols[i];
                if(!site.spirit || (site.center-transform.position).sqrMagnitude>29*29)continue;
                site.spirit.Draw(fx);
                if(site.court!=null && site.brazier && site.brazier.completed)
                {
                    var c=site.court;
                    float age=Time.time-c.ignited;
                    if(age<2.3f)
                    {
                        var tip=c.pool.transform.position;
                        fx.PostFlight(site.brazier.beacon.transform.position,tip,Mathf.Clamp01((age-.2f)/1.16f),false);
                        if(age>1f)fx.PostChord(tip,WatchGold,Mathf.Clamp01((age-1f)/1.3f),false);
                        if(age>1.12f && c.desk && DuskComplete(WatchJob(site)))
                            fx.PostFlight(tip,c.desk.transform.position+Vector3.up,Mathf.Clamp01((age-1.12f)/1.14f),false);
                    }
                    continue;
                }
                if(!site.claimed || !site.brazier || site.brazier.completed)continue;
                Vector3 from=site.chest.transform.position+Vector3.up*.84f;
                Vector3 to=site.brazier.beacon.transform.position;
                float t=Mathf.Repeat(Time.time*.49f,1);
                fx.PostFlight(from,to,t,false);
                fx.PostMotes(to,false,i);
            }
        }

        private bool DuskAvailable(int job)
        {
            if(job<8 || job>=8+DuskTrails.Length)return false;
            foreach(int i in DuskTrails[job-8])
                if(!patrols[i].chest || !patrols[i].brazier || !patrols[i].spirit)return false;
            return true;
        }

        private bool DuskComplete(int job)
        {
            if(!DuskAvailable(job))return false;
            foreach(int i in DuskTrails[job-8])if(!patrols[i].brazier.completed)return false;
            return true;
        }

        private bool Sheltered(PatrolSite site)
        {
            foreach(var lamp in builtLights)
                if(lamp.root && (lamp.state.position-site.brazier.transform.position).sqrMagnitude<=36f)return true;
            return false;
        }

        private string DuskStep(PatrolSite site)
        {
            if(!site.claimed)return site.species==DuskKind.Dawn ? "开箱取回火种" : site.species==DuskKind.Wind ? "开箱取回篝火" : "打开守卫的宝箱";
            if(site.species==DuskKind.Frost)return "蓄光击中冰封火盆";
            if(site.species==DuskKind.Wind)return Sheltered(site)?"点亮风台":"火盆六米内布灯";
            return site.species==DuskKind.Dawn ? "持灯送火种入巢":"持灯唤醒石火盆";
        }

        private bool DuskGuide(int job,out (string completed,string destination,Transform target,string landmark) guide)
        {
            guide=default;
            if(!DuskAvailable(job))return false;
            PatrolSite chosen=null;
            int done=0;
            var list=DuskTrails[job-8];
            foreach(int i in list)
            {
                var site=patrols[i];
                if(site.brazier.completed){done++;continue;}
                if(chosen==null || (site.center-transform.position).sqrMagnitude<(chosen.center-transform.position).sqrMagnitude)
                    chosen=site;
            }
            if(chosen==null)return false;
            string name=JobNames[job]+(list.Length>1 ? "  "+done+"/"+list.Length : "");
            bool far=(chosen.center-transform.position).sqrMagnitude>19*19;
            string step=far?"前往"+chosen.name:!chosen.Defeated?chosen.spirit.Hint:DuskStep(chosen);
            Transform target=!chosen.Defeated?chosen.spirit.transform:chosen.claimed?chosen.brazier.transform:chosen.chest.transform;
            guide=(name,step,target,far?chosen.name:!chosen.Defeated?chosen.spirit.Title:chosen.claimed?"火盆":"宝箱");
            return true;
        }

        private bool KindleDusk(PatrolSite site,bool bolt)
        {
            if(!site.brazier || site.brazier.completed || !site.Defeated)return false;
            bool attuned=site.species==DuskKind.Frost ?
                bolt || TryShunLight(site.brazier.transform.position,out _):
                site.species==DuskKind.Wind ? Sheltered(site) : HoldingLantern;
            if(!site.claimed || !attuned)
            {
                SetProgressNotice(DuskStep(site));
                return false;
            }
            IgnitePatrolBrazier(site.brazier,false);
            ReleaseDusk(site,false);
            RequestProgressSave();
            return true;
        }

        private void ReleaseDusk(PatrolSite site,bool restored)
        {
            KindleCourt(site,restored);
            WarmMill(site,restored);
            bool wing=site.species==DuskKind.Dawn || site.species==DuskKind.Wind;
            if(wing)site.spirit.Release();
            if(restored)return;
            var lamp=site.brazier.beacon.transform.position;
            SendLetterGlow(site.chest.transform.position+Vector3.up*.8f,lamp);
            LastLightSfx.PlayAfter(wing?"glade_wings":"glade_note1",.22f,.53f,lamp);
            LastLightSfx.PlayAfter("prism_link",.56f,.39f,lamp);
            SetProgressNotice(wing?site.spirit.Title+"已归巢":site.name+"的灯亮了");
        }

        private bool PayDusk(int job)
        {
            if(!JobReady(job))return false;
            Supply gift=job>=12 ? (job==12 ? Supply.HangingLampKit : job==13 ? Supply.CampfireKit : Supply.BeaconKit)
                : job==8?Supply.HangingLampKit:job==9?Supply.CampfireKit:Supply.Empty;
            int shards=job>=12?4:job==8||job==9?2:3;
            if(!Inventory.TryAddPatrolReward(0,0,shards,gift)){SetProgressNotice("背包空间不足");return false;}
            string giftName=job>=12 ? (job==12?"挂灯":job==13?"篝火":"石灯塔")
                : job==8?"挂灯":job==9?"篝火":job==10?"余温 · 暖灯回能加快":"风息 · 余辉可以回能";
            SetProgressNotice(giftName+" · 辉光 ×"+shards);
            LastLightSfx.Play("glade_note1",.56f);
            LastLightSfx.PlayAfter("glade_note2",.17f,.48f);
            SettleCommission(job);
            return true;
        }
    }
}
