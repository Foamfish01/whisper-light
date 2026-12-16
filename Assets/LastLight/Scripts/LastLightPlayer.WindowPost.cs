using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {

        private const int WindowJob = 6, LetterJob = 7;
        private static readonly int[] WindowJobOrder = {WindowJob,0,8,9,10,11,1,2,3,4,5,LetterJob,12,13,14};
        private const string LetterAssets = "LastLightRoutes/Letters/";
        private const string CounterAsset = "LastLightRoutes/Table/";
        private const string CopperAsset = "LastLightEquipment/lantern/";
        private Material paperMat, clockMat, binocularMat, basketMat, stoolMat, windowGlass, oakMat, freightMat;
        private MaterialPropertyBlock postTint;
        private static readonly int PostEmission = Shader.PropertyToID("_EmissionColor");
        private LastLightObject windowDesk, windowClock;
        private readonly LastLightObject[] havenMail = new LastLightObject[3];
        private readonly bool[] replies = new bool[3];
        private readonly GameObject[] keepsakes = new GameObject[3];
        private readonly List<PostLamp> postLamps = new List<PostLamp>(10);
        private readonly PostLamp[] chimes = new PostLamp[3];
        private PostLamp porch, slopeLamp, bellLamp;
        private Transform postRoot, returningFlock, minuteHand, hourHand;
        private Quaternion minuteRest, hourRest;
        private float clockStart;
        private PatrolSite MistCamp => patrols[20];
        private PatrolSite BellCamp => patrols[21];
        private bool IsWindowPatrol(PatrolSite s) => s==MistCamp || s==BellCamp;
        private bool WindowAvailable => windowDesk && windowClock && MistCamp.chest && BellCamp.chest &&
            chimes[0]!=null && chimes[1]!=null && chimes[2]!=null;
        private bool LettersAvailable => havenMail[0] && havenMail[1] && havenMail[2];
        private int ReadLetters => (replies[0]?1:0)+(replies[1]?1:0)+(replies[2]?1:0);
        private bool windowRead, windowSolved, playedTonight;
        private int nextTune;
        private sealed class PostLamp
        {
            internal LastLightObject node;
            internal Light light;
            internal Renderer[] glass;
            internal bool path, warm, animating;
            internal float lightWeight=1f, intensity;
            internal float struck = -100f, kindled = -100f;
            internal Color note;
            internal Vector3 Center => light.transform.position;
        }

        private static LastLightObject TagPost(GameObject prop,ObjectKind kind,string label)
        {
            if (!prop) return null;
            var note=prop.AddComponent<LastLightObject>();
            note.kind=kind; note.label=label; note.RepeatableHalo=true;
            return note;
        }

        // All tabletop ornaments share the host's interaction collider. This also
        // keeps the narrow edges of the journal and clock usable with a controller.
        private GameObject Tabletop(GameObject table,string title,string path,float dx,float dz,
            float width,float height,ref Material mat,float yaw=0)
        {
            if(!table)return null;
            var top=table.GetComponent<BoxCollider>();
            var point=top.center+new Vector3(dx,top.size.y*.5f+.003f,dz);
            var detail=PlaceProp(table.transform,title,point,path,new Vector2(width,height),ref mat);
            if(!detail)return null;
            detail.transform.localRotation=Quaternion.Euler(0,yaw,0);
            // This clock ships with a separate glass shell. The shared opaque
            // prop material hides the dial unless the original glazing is isolated.
            if(path==LetterAssets+"Clock/")
                foreach(var r in detail.GetComponentsInChildren<Renderer>(true))
                    if(r.name.IndexOf("glass",StringComparison.OrdinalIgnoreCase)>=0)r.enabled=false;
            if(!postRoot || !table.transform.IsChildOf(postRoot))
                fieldProps.AddRange(detail.GetComponentsInChildren<Renderer>());
            return detail;
        }

        private GameObject YardProp(string label,string asset,float x,float z,float width,float height,
            ref Material mat,float turn=0)
        {
            var p=ForestGround(patrolTerrain,new Vector3(x,0,z));
            var obj=PlaceProp(postRoot,label,p,asset,new Vector2(width,height),ref mat);
            if (!obj) return null;
            obj.transform.localRotation=Quaternion.Euler(0,turn,0);
            var box=obj.GetComponent<BoxCollider>();
            float bottom=p.y;
            for (int j=0;j<4;j++)
            {
                var foot=box.center+new Vector3((j%2==0?1:-1)*box.size.x*.42f,0,(j<2?1:-1)*box.size.z*.42f);
                bottom=Mathf.Min(bottom,ForestGround(patrolTerrain,obj.transform.TransformPoint(foot)).y);
            }
            obj.transform.position+=Vector3.up*(bottom-p.y-.018f);
            return obj;
        }

        private PostLamp PostLight(GameObject stand,string title,Color hue,float dx=0,int key=-1)
        {
            var lamp=Tabletop(stand,title,CopperAsset,dx,0,key>=0?.56f:.39f,key>=0?.77f:.61f,ref windowGlass);
            if (!lamp) return null;
            windowGlass.SetTexture("_EmissionMap", Resources.Load<Texture2D>(CopperAsset+"glass-emission"));
            windowGlass.EnableKeyword("_EMISSION");
            var pos=lamp.GetComponent<BoxCollider>().bounds.center;
            var light=AddTowerLight(lamp.transform,pos,hue,5.1f,3f,3.6f);
            light.shadows=LightShadows.None;
            light.renderMode=LightRenderMode.Auto;
            light.intensity=.8f;
            var entry=new PostLamp { light=light,glass=lamp.GetComponentsInChildren<MeshRenderer>(),
                path=key<0,note=hue };
            if (key>=0) {
                entry.node=TagPost(stand,ObjectKind.WindowChime,title);
                chimes[key]=entry;
            }
            else entry.node=stand.GetComponent<LastLightObject>();
            postLamps.Add(entry);
            PaintPostLamp(entry,0);
            return entry;
        }

        private void PaintPostLamp(PostLamp l,float accent)
        {
            var tint=l.warm && l.path ? new Color(1f,.52f,.15f) : l.note;
            if (accent>0) tint=Color.Lerp(tint,Color.Lerp(tint,Color.white,.42f),accent);
            l.light.color=tint;
            l.intensity=l.path ? (l.warm?1.24f:.65f)+accent*1.15f :
                (l.warm?.63f:.44f)+accent*.74f;
            l.light.intensity=l.intensity*l.lightWeight;
            l.animating=accent>0;
            postTint.SetColor(PostEmission,tint*((l.warm?2.8f:1.55f)+accent*5.6f));
            foreach(var r in l.glass)r.SetPropertyBlock(postTint);
        }

        private void WarmPostLamp(PostLamp lamp,bool restored)
        {
            if (lamp==null || lamp.warm) return;
            lamp.warm=true;
            lamp.kindled=restored?-100:Time.time;
            lamp.light.range=lamp.path?6.7f:4.2f;
            rechargeLamps.RemoveAll(s=>s.lamp==lamp.light);
            PaintPostLamp(lamp,0f);
            RegisterLamp(lamp.light,7f,4.9f);
        }

        private void PlaceHavenLetter(Haven h,GameObject table)
        {
            int i=Array.IndexOf(havens,h);
            if(i<0 || !table)return;
            var page=Tabletop(table,"守灯人的信",LetterAssets+"Atlas/",-.32f,.025f,.35f,.18f,ref paperMat,-16f);
            if(!page)return;
            havenMail[i]=TagPost(table,ObjectKind.HavenLetter,h.name+"来信");
            if(i==0) Tabletop(table,"拾贝篮",LetterAssets+"Basket/",.34f,0,.34f,.28f,ref basketMat);
            if(i==1) Tabletop(table,"观星镜",LetterAssets+"Scope/",.34f,0,.35f,.23f,ref binocularMat,32);
            if(i==2) Tabletop(table,"潮汐钟",LetterAssets+"Clock/",.34f,0,.31f,.42f,ref clockMat,0);
        }

        private void InstallWindowPost()
        {
            if(!patrolRoot || !patrolTerrain || !MistCamp.chest || !BellCamp.chest) return;
            postTint=new MaterialPropertyBlock();
            postRoot=new GameObject("瞭望塔下 · 灯邮").transform;
            postRoot.SetParent(patrolRoot,false);
            var cold=new Color(.22f,.79f,1f);
            var desk=YardProp("窗下邮桌",CounterAsset,1350.7f,1683.6f,1.72f,1.04f,ref tableMat,68);
            windowDesk=TagPost(desk,ObjectKind.WindowPost,"窗下邮桌");
            Tabletop(desk,"未寄出的回信",LetterAssets+"Atlas/",-.18f,.02f,.55f,.18f,ref paperMat,-9);
            porch=PostLight(desk,"邮差的灯",cold,.44f);
            YardProp("收信人的椅子",LetterAssets+"Stool/",1349.56f,1683.21f,.57f,.57f,ref stoolMat,23);
            YardProp("回信篮",LetterAssets+"Basket/",1350.44f,1684.92f,.82f,.62f,ref basketMat,-14);
            var parcel=YardProp("灯邮行李",LetterAssets+"Freight/",1349.22f,1685.26f,1.22f,.85f,ref freightMat,-32);
            Tabletop(parcel,"寻路镜",LetterAssets+"Scope/",0,0,.47f,.33f,ref binocularMat,12);
            var clock=YardProp("三音钟台",CounterAsset,1353.24f,1673.12f,1.39f,.96f,ref tableMat);
            windowClock=TagPost(clock,ObjectKind.WindowClock,"听灯钟");
            var dial=Tabletop(clock,"听灯钟",LetterAssets+"Clock/",0,0,.72f,.78f,ref clockMat);
            if(dial) foreach(var bone in dial.GetComponentsInChildren<Transform>(true))
            {
                if(bone.name=="def_minutes"){minuteHand=bone;minuteRest=bone.localRotation;}
                if(bone.name=="def_hour"){hourHand=bone;hourRest=bone.localRotation;}
            }
            YardProp("调律师的木凳",LetterAssets+"Stool/",1352.13f,1673.24f,.55f,.55f,ref stoolMat,-16);
            var blue=YardProp("低音灯座",LetterAssets+"Oak/",1354.84f,1671.93f,.82f,.89f,ref oakMat,16);
            var jade=YardProp("中音灯座",LetterAssets+"Oak/",1356.24f,1671.37f,1f,1.08f,ref oakMat,-8);
            var gold=YardProp("高音灯座",LetterAssets+"Oak/",1357.64f,1671.93f,.9f,1f,ref oakMat,-24);
            PostLight(blue,"蓝灯 · 低音",new Color(.16f,.48f,1f),0,0);
            PostLight(jade,"青灯 · 中音",new Color(.12f,1f,.55f),0,1);
            PostLight(gold,"金灯 · 高音",new Color(1f,.60f,.085f),0,2);
            YardProp("候信长椅","LastLightRoutes/Bench/",1358.76f,1675.25f,1.95f,.98f,ref benchMat,48);
            var ledge=YardProp("纪念架",CounterAsset,1356.36f,1676.82f,1.64f,.98f,ref tableMat);
            keepsakes[0]=Tabletop(ledge,"泊光的礼物",LetterAssets+"Basket/",-.46f,0,.36f,.36f,ref basketMat);
            keepsakes[1]=Tabletop(ledge,"拾星的礼物",LetterAssets+"Scope/",0,0,.38f,.28f,ref binocularMat,18);
            keepsakes[2]=Tabletop(ledge,"映潮的礼物",LetterAssets+"Clock/",.45f,0,.33f,.38f,ref clockMat);
            for(int i=0;i<3;i++) if(keepsakes[i])keepsakes[i].SetActive(false);

            var slope=YardProp("落信坡 · 分拣台",CounterAsset,1331.55f,1684.34f,1.53f,1f,ref tableMat,-12);
            slopeLamp=PostLight(slope,"分拣台灯",cold,-.37f);
            Tabletop(slope,"邮差藤篮",LetterAssets+"Basket/",.32f,0,.51f,.42f,ref basketMat,22);
            YardProp("邮差长椅","LastLightRoutes/Bench/",1329.90f,1682.28f,1.94f,.96f,ref benchMat,78);
            YardProp("封好的邮包",LetterAssets+"Freight/",1331.21f,1680.19f,1.25f,.9f,ref freightMat,19);
            var repair=YardProp("旧钟工坊",CounterAsset,1332.42f,1666.62f,1.55f,1f,ref tableMat,25f);
            bellLamp=PostLight(repair,"钟匠的灯",cold,.40f);
            Tabletop(repair,"报时钟",LetterAssets+"Clock/",-.24f,0,.60f,.55f,ref clockMat,0);
            var tools=YardProp("修钟木箱",LetterAssets+"Freight/",1336.94f,1663.18f,1.19f,.84f,ref freightMat,32f);
            Tabletop(tools,"铜件盒","LastLightRoutes/Toolbox/",0,0,.67f,.48f,ref shedToolbox,-5);
            YardProp("钟匠的木凳",LetterAssets+"Stool/",1331.25f,1666.48f,.54f,.61f,ref stoolMat,24);
            siphonRing=new LastLightGroundRing(postRoot,patrolTerrain,"失声钟场 · 窃光预警");

            foreach (var pos in new[]{new Vector3(1343.7f,0,1672.2f),new Vector3(1342.1f,0,1680.8f)}) {
                var marker=YardProp("归途灯座",LetterAssets+"Oak/",pos.x,pos.z,.7f,.89f,ref oakMat);
                PostLight(marker,"归途灯",cold);
            }
            fieldProps.AddRange(postRoot.GetComponentsInChildren<Renderer>(true));
            AddFieldNode("post.mist",new Vector3(1335,0,1685),true,0);
            AddFieldNode("post.ridge",new Vector3(1330,0,1680),false,0);
            AddFieldNode("post.bell",new Vector3(1338,0,1663),false,1);
            AddFieldNode("post.return",new Vector3(1332,0,1671),true,1);
            returningFlock=new GameObject("回信 · 归家萤群").transform;
            returningFlock.SetParent(postRoot,false);
            returningFlock.position=ForestGround(patrolTerrain,new Vector3(1356.3f,0,1673.7f));
            AddWoodlandCreature(returningFlock,patrolTerrain,new Vector3(.35f,0,.2f),2.75f,true,.38f);
            AddWoodlandCreature(returningFlock,patrolTerrain,new Vector3(-.91f,0,1.21f),4.31f,false,.33f);
            AddWoodlandMotes(returningFlock);
            returningFlock.gameObject.SetActive(false);
            RefreshFieldProps();
        }

        private void DisposeWindowPost()
        {
            if(oakMat)Destroy(oakMat);
            if(freightMat)Destroy(freightMat);
            if(paperMat)Destroy(paperMat);
            if(clockMat)Destroy(clockMat);
            if(binocularMat)Destroy(binocularMat);
            if(basketMat)Destroy(basketMat);
            if(stoolMat)Destroy(stoolMat);
            if(windowGlass)Destroy(windowGlass);
        }
    }
}
