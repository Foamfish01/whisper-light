using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private static readonly int[] GlowPrices={2,3,4,6,8};
        private readonly int[] ranks=new int[3];
        internal int Rank(int stat)=>ranks[stat];
        internal int GlowCost(int stat)=>ranks[stat]>=GlowPrices.Length?0:GlowPrices[ranks[stat]];
        internal int MaxHealth=>100+20*ranks[0];
        internal int MaxLight=>100+20*ranks[1];
        internal float SprintDuration=>6f+1.2f*ranks[2];

        internal bool Upgrade(int stat,out string message)
        {
            if(stat<0 || stat>=ranks.Length || InPassage || progressPath==null || progressProtected)
            { message="暂时无法保存";return false; }
            int cost=GlowCost(stat);
            if(cost==0){message="已臻圆满";return false;}
            var bag=Inventory.CaptureSlots();
            int held=Inventory.SavedSelection;
            if(!Inventory.TrySpend(0,0,cost)){message="随身辉光不足";return false;}
            ranks[stat]++;
            if(!SaveProgress())
            {
                ranks[stat]--;
                Inventory.RestoreSlots(bag,held);
                message="保存失败，辉光已退还";return false;
            }
            // Keep injury and fatigue deficits. Buying a rank never repairs a damaged wick.
            if(stat==0)health=Mathf.Min(MaxHealth,health+20);
            if(stat==1)lightEnergy=Mathf.Min(MaxLight-lightScars*ScarCost,lightEnergy+20);
            if(stat==2)sprintSeconds=Mathf.Min(SprintDuration,sprintSeconds+1.2f);
            LastLightSfx.Play("prism_link",.52f);
            LastLightSfx.PlayAfter("glade_note2",.18f,.46f,head.position);
            message="";return true;
        }

        // Cache at the spawn point. Following a player across the map never changes existing HP.
        internal float DistanceRank(Vector3 home)
        {
            Vector3 delta=home-ClearAreaCenter;
            return Mathf.Clamp01(Mathf.Sqrt(delta.x*delta.x+delta.z*delta.z)/800f);
        }
    }
}
