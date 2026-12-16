using UnityEngine;

namespace LastLight
{
    internal readonly struct LightReading
    {
        internal readonly string Name, Detail;
        internal readonly float Health, Maximum;
        internal readonly AtlasKind Icon;
        internal LightReading(string name, string detail, AtlasKind icon=AtlasKind.Camp, float health=0f, float maximum=0f)
        {
            Name=name; Detail=detail; Icon=icon; Health=health; Maximum=maximum;
        }
    }

    public sealed partial class LastLightPlayer
    {
        private const float SightRange = 14f;
        private Collider sightCollider;
        private float nextReading;
        private int sightVersion;
        internal LightReading Reading { get; private set; }
        internal bool SurfaceInSight { get; private set; }
        internal float FocusDepth { get; private set; }

        private void ClearObservation()
        {
            SurfaceInSight=false; Reading=default; sightCollider=null; nextReading=FocusDepth=0;
        }

        // Inspection shares the nearest action ray. It must never extend interaction range.
        private void Observe(RaycastHit hit)
        {
            bool near=hit.collider && hit.distance<=SightRange;
            SurfaceInSight=near;
            FocusDepth=near? hit.distance : 0;
            var chosen=near ? hit.collider:null;
            if(chosen==sightCollider && sightVersion==Inventory.Version && Time.unscaledTime<nextReading && Reading.Icon!=AtlasKind.Star)return;
            sightCollider=chosen;
            sightVersion=Inventory.Version;
            nextReading=Time.unscaledTime+.085f;
            Reading=chosen ? ReadObject(chosen) : default;
            if(Reading.Name==null && ReadWildlife(near ? hit.distance:SightRange,out var visitor,out float depth))
            {
                Reading=visitor; SurfaceInSight=true; FocusDepth=depth;
            }
        }

        private LightReading ReadObject(Collider surface)
        {
            var action=surface.GetComponentInParent<LastLightActionTarget>();
            if(action)
            {
                LightReading Enemy(string title,string desc,float hp,float max)
                {
                    for(int i=0;i<patrols.Length;i++){
                        var p=patrols[i];
                        if(!p.chest || !action.transform.IsChildOf(p.chest.transform.parent))continue;
                        desc="箱中  木 "+p.wood+"  石 "+p.stone+"  辉光 "+p.glow;
                        if(p.species==DuskKind.Wind)desc+="  篝火";
                        break;
                    }
                    return new LightReading(title,desc,AtlasKind.Danger,hp,max);
                }
                if(action.TryGetComponent<LastLightSunbird>(out var flame) && flame.Fighting)
                    return Enemy(LastLightSunbird.Title,flame.Intent,flame.Health,LastLightSunbird.Vitality);
                if(action.TryGetComponent<LastLightAngler>(out var u0) && !u0.Defeated)
                    return Enemy("诱灯鱼", "湖岸 · 辉光 ×2", u0.CurrentHealth, u0.FullHealth);
                if(action.TryGetComponent<LastLightForestBoss>(out var u1) && !u1.Defeated)
                    return Enemy("缠灯兽", "守护林间废塔", u1.CurrentHealth, u1.FullHealth);
                if(action.TryGetComponent<LastLightLakeGuard>(out var u2) && !u2.Defeated)
                    return Enemy("沉钟守卫", "守护湖岸废塔", u2.CurrentHealth, u2.FullHealth);
                if(action.TryGetComponent<LastLightWisp>(out var u3) && !u3.Defeated)
                    return Enemy("雾灵", "驱散附近迷雾", u3.CurrentHealth, u3.FullHealth);
                if(action.TryGetComponent<LastLightShellback>(out var u4) && !u4.Defeated)
                    return Enemy("伏壳兽", "甲壳 · 畏锤击", u4.CurrentHealth, u4.FullHealth);
                if(action.TryGetComponent<LastLightTideKeeper>(out var u5) && !u5.Defeated)
                    return Enemy("潮汐水母", "蓄光打断潮声", u5.CurrentHealth, u5.FullHealth);
                if(action.TryGetComponent<LastLightDuskGuardian>(out var u6) && !u6.Defeated)
                    return Enemy(u6.Title, u6.Hint, u6.CurrentHealth, u6.FullHealth);
                if(action.TryGetComponent<LastLightDrift>(out var drift) && drift.Alive)
                    return new LightReading(drift.Title,drift.Hint+" · 辉光 ×1",AtlasKind.Danger,drift.Health,drift.Life);
            }
            var node=surface.GetComponentInParent<LastLightObject>();
            if(!node)return default;
            bool done=node.completed;
            var symbol=AtlasKind.Camp;
            string titleText=node.label;
            string detail=null;
            switch(node.kind)
            {
                case ObjectKind.HarvestWood: titleText=node.label;detail="木料 ×2  ·  斧  "+node.HarvestStage+"/2";break;
                case ObjectKind.HarvestStone: titleText=node.label;detail="石料 ×2  ·  锤  "+node.HarvestStage+"/2";break;
                case ObjectKind.Wood: titleText="木料";detail="拾取 ×2";break;
                case ObjectKind.Stone: titleText="石料";detail="拾取 ×2";break;
                case ObjectKind.Recovery: detail=RecoveryHint(node);break;
                case ObjectKind.PatrolChest:
                    var site=FindPatrol(node);
                    if(site==null)return default;
                    titleText=site.name+(site.roaming?" · 灯篮":" · 宝箱");
                    detail=site.claimed?"物资已取走":!site.Defeated?"守卫尚在":"木 "+site.wood+"  石 "+site.stone+"  辉光 "+site.glow;
                    if(site.Defeated && !site.claimed && site.species==DuskKind.Wind)detail+="  篝火";
                    break;
                case ObjectKind.Storage: titleText="塔屋储物箱";detail="存放与取出物资";break;
                case ObjectKind.Bed: titleText="瞭望塔的床";detail="休整 · 灯火工坊 · 传送";symbol=AtlasKind.Refuge;break;
                case ObjectKind.PatrolRadio: titleText="巡灯电台";detail=ReadyJob()>=0?"领取委托报酬":"登记与追踪委托";symbol=AtlasKind.Letter;break;
                case ObjectKind.GuardedSupplies: titleText="林路物资箱";detail=done?"物资已取走":"辉光 ×2";break;
                case ObjectKind.HavenFire: titleText="归火";detail=done?"休整 · 灯火工坊 · 传送":"木 2  石 1  辉光 1";symbol=AtlasKind.Refuge;break;
                case ObjectKind.HavenCache: detail=done?"物资已取走":"木 2  石 1  辉光 1";break;
                case ObjectKind.BuiltLamp: symbol=AtlasKind.Lamp;detail="驱雾 · 补光 · 可回收"; break;
                case ObjectKind.AnglerReward: symbol=AtlasKind.Star; detail="辉光 ×2"; break;
                case ObjectKind.Wick: symbol=AtlasKind.Lamp;detail=done?"暖光 · 恢复光能":"借火 · 消耗 12 光能";break;
                case ObjectKind.PatrolBrazier: symbol=AtlasKind.Lamp;detail=node.ResourceHint(this)??"恢复光能";break;
                case ObjectKind.ForestWard: symbol=AtlasKind.Lamp;detail=done?"林路已明":"提灯驱雾";break;
                case ObjectKind.ForestTowerBeacon:
                    symbol=AtlasKind.Tower;
                    detail=done?"灯塔已亮":forestBoss && forestBoss.Defeated?"点灯 · 习得引光":"击败缠灯兽后点灯";
                    break;
                case ObjectKind.LakeTowerBeacon:
                    symbol=AtlasKind.Tower;
                    detail=done?"灯塔已亮":lakeGuard && lakeGuard.Defeated?"点灯 · 习得光盾":"击败沉钟守卫后点灯";
                    break;
                case ObjectKind.ForestTowerSideLamp:
                    symbol=AtlasKind.Lamp;
                    detail=node.beacon && node.beacon.enabled?"灯火已燃":guideLightLearned?"引光点灯":"提灯点燃";
                    break;
                case ObjectKind.WindowPost: case ObjectKind.WindowChime: case ObjectKind.WindowClock:
                case ObjectKind.HavenLetter: symbol=AtlasKind.Letter;detail=node.ResourceHint(this);break;
                default: detail=node.ResourceHint(this)??node.Prompt();break;
            }
            if(string.IsNullOrWhiteSpace(titleText))titleText="林间遗物";
            return new LightReading(titleText,detail==titleText?"":detail,symbol);
        }
    }
}
