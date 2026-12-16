using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private const int GroveWidth=128, GroveStride=26;
        private const int GroveCells=GroveWidth*GroveWidth;
        private const float GroveRadius=8.2f;
        private readonly byte[] groveMask=new byte[GroveCells/4];
        private readonly List<Vector3> groveClear=new List<Vector3>();
        private readonly LastLightDrift[] driftPool=new LastLightDrift[10];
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

        // Only the nearest cleared cell needs a visible spring.
        private void FindDew(Vector3 viewer,Vector2Int cell)
        {
            float best=19f*19f;
            dewNearby=false;
            if(groveClear.Count==0)return;
            for(int iz=cell.y-1;iz<=cell.y+1;iz++)
            for(int ix=cell.x-1;ix<=cell.x+1;ix++)
            {
                if(ix<0 || iz<0 || ix>=GroveWidth || iz>=GroveWidth)continue;
                for(int lane=0;lane<2;lane++)
                {
                    int id=iz*GroveWidth+ix+lane*GroveCells;
                    if(!QuietCell(id) || !GrovePoint(id,out var point))continue;
                    float d=(point-viewer).sqrMagnitude;
                    if(d>=best)continue;
                    best=d;dewNearby=true;dewGround=point;
                }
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
            try{int n=Convert.FromBase64String(bits).Length;return n==GroveCells/8 || n==GroveCells/4;}
            catch(FormatException){return false;}
        }
        private void RestoreGrove(string bits)
        {
            Array.Clear(groveMask,0,groveMask.Length);
            groveClear.Clear();
            if(string.IsNullOrEmpty(bits))return;
            Convert.FromBase64String(bits).CopyTo(groveMask,0);
            for(int i=0;i<GroveCells*2;i++)
                if(QuietCell(i) && GrovePoint(i,out var spot))groveClear.Add(spot);
            if(groveClear.Count>0)RebuildPatrolClear();
        }

        // Stable sampling, independent of player position, object pooling and save slot.
        private bool GrovePoint(int id,out Vector3 point)
        {
            point=default;
            if(!patrolTerrain)return false;
            var tile=new Vector2Int(id%GroveWidth,(id%GroveCells)/GroveWidth);
            uint hash=HabitatSeed(tile);
            var data=patrolTerrain.terrainData;
            var pos=new Vector3((tile.x+.24f+(hash&255)*(.52f/255))*GroveStride,0,
                                (tile.y+.24f+((hash>>8)&255)*(.52f/255))*GroveStride);
            if(id>=GroveCells)
            {
                // Extra encounters sit near the corners of the old grid. Keep old cell IDs stable.
                if((hash>>16)%4==0)return false;
                pos=new Vector3((tile.x+.94f)*GroveStride,0,(tile.y+.94f)*GroveStride);
            }
            float x=pos.x/data.size.x,z=pos.z/data.size.z;
            if(x>=1 || z>=1 || data.GetSteepness(x,z)>38)return false;
            point=ForestGround(patrolTerrain,patrolTerrain.transform.position+pos);
            return point.y>64.35f;
        }

        private bool RoomForDrift(int cell,Vector3 point)
        {
            if(HabitatDistance(ClearAreaCenter,point)<22f)return false;
            if(sunbird && !Daybreak && HabitatDistance(sunbird.Nest,point)<24f)return false;
            foreach(var post in posts)if(post.room && HabitatDistance(point,post.at)<23f)return false;
            foreach(var w in wicks)if(w.node && w.node.completed && HabitatDistance(point,w.node.transform.position)<11f)return false;
            foreach(var h in havens)if(h.fire && HabitatDistance(point,h.at)<17f)return false;
            foreach(var s in patrols)
                if(s.chest && HabitatDistance(s.center,point)<(s.Defeated && s.radius>0?5f:Mathf.Max(10.5f,s.radius+.8f)))return false;
            if(forestTowerBeacon && HabitatDistance(point,forestTowerBeacon.transform.position)<18f)return false;
            if(lakeBeacon && HabitatDistance(point,lakeBeacon.transform.position)<18f)return false;
            foreach(var unit in driftPool)if(unit && unit.gameObject.activeSelf && (unit.Cell==cell || (unit.Home-point).sqrMagnitude<10*10))return false;
            return !Physics.CheckSphere(point+Vector3.up*1.33f,.93f,~0,QueryTriggerInteraction.Ignore);
        }

        private float nextEcho;
        private int recentEcho=-1;
        // A weak visitor can return to an already cleansed plot without repainting its fog.
        private void TryEcho(Vector3 viewer,int free,float now)
        {
            if(now<nextEcho || free>=driftPool.Length || DisturbedBySun)return;
            nextEcho=now+4f;
            int active=0;
            foreach(var unit in driftPool)if(unit && unit.Alive && unit.Echo)active++;
            if(active>=2)return;
            Vector3 local=viewer-patrolTerrain.transform.position;
            var cell=new Vector2Int(Mathf.FloorToInt(local.x/GroveStride),Mathf.FloorToInt(local.z/GroveStride));
            int candidate=-1, seen=0;
            Vector3 place=default;
            for(int z=cell.y-2;z<=cell.y+2;z++)
            for(int x=cell.x-2;x<=cell.x+2;x++)
            for(int i=0;i<2;i++)
            {
                if(x<0||z<0||x>=GroveWidth||z>=GroveWidth)continue;
                int id=z*GroveWidth+x+i*GroveCells;
                if(!GrovePoint(id,out var at))continue;
                float d=(viewer-at).sqrMagnitude;
                if(d<9f*9f||d>34f*34f)continue;
                if(!Daybreak && !QuietCell(id) && !OpenLand(at))continue;
                if(!RoomForDrift(id,at) || id==recentEcho && candidate>=0)continue;
                if(UnityEngine.Random.Range(0,++seen)==0 || candidate==recentEcho){candidate=id;place=at;}
            }
            if(candidate<0)return;
            GetDrift(free).ReturnToGrove(candidate,place);
            recentEcho=candidate;
            nextEcho=now+UnityEngine.Random.Range(24f,41f);
        }
        private bool OpenLand(Vector3 at)
        {
            var p=at-patrolTerrain.transform.position;var s=patrolTerrain.terrainData.size;
            return PatrolClearMap && PatrolClearMap.GetPixelBilinear(p.x/s.x,p.z/s.z).r>.48f ||
                BuiltLightMap && BuiltLightMap.GetPixelBilinear(p.x/s.x,p.z/s.z).r>.48f;
        }
        private LastLightDrift GetDrift(int index)
        {
            if(!driftPool[index]){
                var root=new GameObject("林间山灵");
                root.transform.SetParent(forestEcology,false);
                driftPool[index]=root.AddComponent<LastLightDrift>();
                driftPool[index].Prepare(this,patrolTerrain);
            }
            return driftPool[index];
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
                if(unit && unit.gameObject.activeSelf && (unit.Home-viewer).sqrMagnitude>44*44)unit.Sleep();
            var local=viewer-patrolTerrain.transform.position;
            var cell=new Vector2Int(Mathf.FloorToInt(local.x/GroveStride),Mathf.FloorToInt(local.z/GroveStride));
            int index=0;
            for(int ring=0;!Daybreak && ring<=2;ring++)
            for(int lane=0;lane<2;lane++)
            for(int z=-ring;z<=ring;z++)
            for(int x=-ring;x<=ring;x++)
            {
                if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=ring)continue;
                while(index<driftPool.Length && driftPool[index] && driftPool[index].gameObject.activeSelf)index++;
                if(index>=driftPool.Length)break;
                int cx=cell.x+x, cz=cell.y+z;
                if(cx<0 || cz<0 || cx>=GroveWidth || cz>=GroveWidth)continue;
                int id=cz*GroveWidth+cx+lane*GroveCells;
                if(QuietCell(id) || !GrovePoint(id,out var home))continue;
                float d=(home-viewer).sqrMagnitude;
                if(d>37*37 || d<6*6 || OpenLand(home) || !RoomForDrift(id,home))continue;
                GetDrift(index++).Occupy(id,home);
            }
            while(index<driftPool.Length && driftPool[index] && driftPool[index].gameObject.activeSelf)index++;
            TryEcho(viewer,index,now);
            FindDew(viewer,cell);
            drawGrove=dewNearby;
            foreach(var unit in driftPool)if(unit && unit.gameObject.activeSelf && (unit.Home-viewer).sqrMagnitude<19*19)drawGrove=true;
            VisitWildlife(viewer);
        }

        internal void FreeGrove(LastLightDrift unit)
        {
            int id=unit.Cell;
            if(!unit.Echo)
            {
                if(QuietCell(id))return;
                groveMask[id>>3]|=(byte)(1<<(id&7));
                groveClear.Add(unit.Home);
                nextDewChime=Mathf.Max(nextDewChime,Time.time+3f);
                if(nextGroveReveal<=0)nextGroveReveal=Time.time+.72f;
            }
            nextEcho=Mathf.Max(nextEcho,Time.time+UnityEngine.Random.Range(16f,26f));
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
