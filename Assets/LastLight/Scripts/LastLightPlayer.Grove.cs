using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private const int GroveWidth=128, GroveStride=26;
        private const float GroveRadius=6.8f;
        private readonly byte[] groveMask=new byte[GroveWidth*GroveWidth/8];
        private readonly List<Vector3> groveClear=new List<Vector3>();
        private readonly LastLightDrift[] driftPool=new LastLightDrift[6];
        private float nextGroveScan, nextGroveReveal;
        private bool drawGrove, dewNearby, dewInside;
        private Vector3 dewGround;
        private float nextDewChime;
        private Vector3 DewCenter => dewGround + Vector3.up * 1.05f;
        private bool NearDew(Vector3 feet)
        {
            Vector3 d=feet-dewGround;
            return dewNearby && Mathf.Abs(d.y)<2.5f && d.x*d.x+d.z*d.z<3.6f*3.6f;
        }

        // Only the closest clearing needs a visible spring. Adjacent cells are at least
        // 12.48 m apart, so two 3.6 m recharge zones can never overlap.
        private void FindDew(Vector3 viewer,Vector2Int cell)
        {
            float best=19f*19f;
            dewNearby=false;
            if(groveClear.Count==0)return;
            for(int iz=cell.y-1;iz<=cell.y+1;iz++)
            for(int ix=cell.x-1;ix<=cell.x+1;ix++)
            {
                if(ix<0 || iz<0 || ix>=GroveWidth || iz>=GroveWidth)continue;
                int id=iz*GroveWidth+ix;
                if(!QuietCell(id) || !GrovePoint(id,out var point))continue;
                float d=(point-viewer).sqrMagnitude;
                if(d>=best)continue;
                best=d;dewNearby=true;dewGround=point;
            }
            bool inside=HoldingLantern && NearDew(viewer);
            if(inside && !dewInside && Time.time>=nextDewChime)
            {
                nextDewChime=Time.time+9f;
                LastLightSfx.PlayAt("glade_note2",DewCenter,.28f);
                LastLightSfx.PlayAfter("glade_note1",.24f,.15f,DewCenter);
            }
            dewInside=inside;
        }


        private bool QuietCell(int id) => (groveMask[id>>3] & (1<<(id&7)))!=0;
        private static bool ValidGrove(string bits)
        {
            if(string.IsNullOrEmpty(bits))return true;
            try{return Convert.FromBase64String(bits).Length==GroveWidth*GroveWidth/8;}
            catch(FormatException){return false;}
        }
        private void RestoreGrove(string bits)
        {
            if(string.IsNullOrEmpty(bits))return;
            Convert.FromBase64String(bits).CopyTo(groveMask,0);
            groveClear.Clear();
            for(int i=0;i<GroveWidth*GroveWidth;i++)
                if(QuietCell(i) && GrovePoint(i,out var spot))groveClear.Add(spot);
            if(groveClear.Count>0)RebuildPatrolClear();
        }

        // Stable sampling, independent of player position, object pooling and save slot.
        private bool GrovePoint(int id,out Vector3 point)
        {
            point=default;
            if(!patrolTerrain)return false;
            var tile=new Vector2Int(id%GroveWidth,id/GroveWidth);
            uint hash=HabitatSeed(tile);
            var data=patrolTerrain.terrainData;
            var pos=new Vector3((tile.x+.24f+(hash&255)*(.52f/255))*GroveStride,0,
                                (tile.y+.24f+((hash>>8)&255)*(.52f/255))*GroveStride);
            float x=pos.x/data.size.x,z=pos.z/data.size.z;
            if(x>=1 || z>=1 || data.GetSteepness(x,z)>38)return false;
            point=ForestGround(patrolTerrain,patrolTerrain.transform.position+pos);
            return point.y>64.35f;
        }

        private bool RoomForDrift(int cell,Vector3 point)
        {
            if(HabitatDistance(ClearAreaCenter,point)<22f)return false;
            foreach(var h in havens)if(h.fire && HabitatDistance(point,h.at)<17f)return false;
            foreach(var s in patrols)
                if(s.chest && HabitatDistance(s.center,point)<Mathf.Max(10.5f,s.radius+.8f))return false;
            if(forestTowerBeacon && HabitatDistance(point,forestTowerBeacon.transform.position)<18f)return false;
            if(lakeBeacon && HabitatDistance(point,lakeBeacon.transform.position)<18f)return false;
            foreach(var unit in driftPool)if(unit && unit.gameObject.activeSelf && unit.Cell==cell)return false;
            return !Physics.CheckSphere(point+Vector3.up*1.33f,.93f,~0,QueryTriggerInteraction.Ignore);
        }

        private void TickGrove()
        {
            if(!forestEcology || !patrolTerrain || paused || Time.timeScale<=0)return;
            TickVisitors();
            float now=Time.time;
            if(nextGroveReveal>0 && now>=nextGroveReveal){nextGroveReveal=0;RebuildPatrolClear();}
            if(now<nextGroveScan)return;
            nextGroveScan=now+.38f;
            var viewer=transform.position;
            foreach(var unit in driftPool)
                if(unit && unit.gameObject.activeSelf && (unit.Home-viewer).sqrMagnitude>41*41)unit.Sleep();
            var local=viewer-patrolTerrain.transform.position;
            var cell=new Vector2Int(Mathf.FloorToInt(local.x/GroveStride),Mathf.FloorToInt(local.z/GroveStride));
            int index=0;
            for(int ring=0;ring<=2;ring++)
            for(int z=-ring;z<=ring;z++)
            for(int x=-ring;x<=ring;x++)
            {
                if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=ring)continue;
                while(index<driftPool.Length && driftPool[index] && driftPool[index].gameObject.activeSelf)index++;
                if(index>=driftPool.Length)break;
                int cx=cell.x+x, cz=cell.y+z;
                if(cx<0 || cz<0 || cx>=GroveWidth || cz>=GroveWidth)continue;
                int id=cz*GroveWidth+cx;
                if(QuietCell(id) || !GrovePoint(id,out var home))continue;
                float d=(home-viewer).sqrMagnitude;
                if(d>34*34 || d<6*6 || !RoomForDrift(id,home))continue;
                if(!driftPool[index]){
                    var root=new GameObject("噬露灵");
                    root.transform.SetParent(forestEcology,false);
                    driftPool[index]=root.AddComponent<LastLightDrift>();
                    driftPool[index].Prepare(this,patrolTerrain);
                }
                driftPool[index++].Occupy(id,home);
            }
            FindDew(viewer,cell);
            drawGrove=dewNearby;
            foreach(var unit in driftPool)if(unit && unit.gameObject.activeSelf && (unit.Home-viewer).sqrMagnitude<19*19)drawGrove=true;
            VisitWildlife(viewer);
        }

        internal void FreeGrove(LastLightDrift unit)
        {
            int id=unit.Cell;
            if(QuietCell(id))return;
            groveMask[id>>3]|=(byte)(1<<(id&7));
            groveClear.Add(unit.Home);
            nextDewChime=Mathf.Max(nextDewChime,Time.time+3f);
            if(nextGroveReveal<=0)nextGroveReveal=Time.time+.9f;
            bool stored=Inventory.TryAdd(Supply.GlowShard,1);
            if(!stored)LightEnergy+=16;
            SetProgressNotice(stored?"辉光 ×1":"背包已满 · 露光回流");
            LastLightSfx.PlayAt("glade_note1",unit.transform.position,.47f);
            LastLightSfx.PlayAfter("glade_note2",.21f,.28f,unit.Home);
            SendLetterGlow(unit.transform.position,viewMotion.position+viewMotion.forward*.91f);
            RequestProgressSave();
        }
    }
}
