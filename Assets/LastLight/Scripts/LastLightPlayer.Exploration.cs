using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private sealed class PatrolSite
        {
            internal string id, name;
            internal Vector3 preferred, center, approach;
            internal float radius;
            internal int wood, stone, glow, theme;
            internal bool armored, fire, cleared, claimed, roaming;
            internal GameObject releasedLife;
            internal LastLightForestDrifter butterfly;
            internal bool visited;
            internal float nextVisit, giveAt;
            internal LastLightObject chest, brazier;
            internal LastLightWisp wisp;
            internal LastLightShellback shell;
            internal LastLightTideKeeper tide;
            internal DuskKind species;
            internal WatchCourt court;
            internal int lodge=-1;
            internal WatchCourt mill;
            internal LastLightDuskGuardian spirit;
            internal bool Defeated => radius <= 0f || wisp && wisp.Defeated || shell && shell.Defeated || tide && tide.Defeated || spirit && spirit.Defeated;
            internal float DefeatedAt => wisp ? wisp.DefeatedAt : shell ? shell.DefeatedAt : tide ? tide.DefeatedAt : spirit ? spirit.DefeatedAt : -100f;

            internal PatrolSite(string id, string name, float x, float z, float radius,
                int theme, int wood, int stone, int glow, bool armored = false, bool fire = false, DuskKind species = DuskKind.None, WatchCourt court = null)
            {
                this.id = id; this.name = name;
                roaming=id.StartsWith("roam-",System.StringComparison.Ordinal); preferred = new Vector3(x, 0f, z);
                this.radius = radius; this.theme = theme; this.wood = wood; this.stone = stone;
                this.glow = glow; this.armored = armored; this.fire = fire; this.species=species; this.court=court;
            }
        }

        private readonly PatrolSite[] patrols =
        {
            new PatrolSite("north-sign", "北坡巡灯台", 1379.60f, 1724.20f, 12.5f, 0, 4, 1, 2),
            new PatrolSite("birch-cache", "东林失物营", 1391.60f, 1748.40f, 14, 1, 3, 2, 2, true),
            new PatrolSite("quarry", "北脊旧采石场", 1331.60f, 1772.40f, 16, 2, 1, 6, 2, true),
            new PatrolSite("cold-gully", "西谷断石坳", 1305, 1766, 13, 2, 2, 4, 2),
            new PatrolSite("west-bank", "西岸补给站", 1259.60f, 1686.40f, 14.5f, 0, 4, 3, 2),
            new PatrolSite("reed-hollow", "湖湾石滩", 1260, 1712, 12, 1, 2, 3, 3, true),
            new PatrolSite("east-rest", "东坡旧驿", 1431.20f, 1639.80f, 13, 1, 4, 2, 2, false, true),
            new PatrolSite("south-rest", "南坡旧驿", 1343.40f, 1648.00f, 15, 2, 3, 3, 2, true, true),
            new PatrolSite("hidden-timber", "树根旁的旧箱", 1441.80f, 1672.40f, 0, 1, 3, 1, 1),
            new PatrolSite("hidden-stone", "崖角的旅人箱", 1304.80f, 1649.00f, 0, 2, 1, 3, 1),
            new PatrolSite("tide-west", "回声浅滩", 1248f, 1738f, 12, 3, 1, 2, 3),
            new PatrolSite("tide-north", "北湾沉灯滩", 1276f, 1742f, 13, 3, 2, 1, 3),
            new PatrolSite("charcoal", "炭工旧营", 1413.85f, 1610f, 13, 1, 5, 1, 2, true),
            new PatrolSite("slate", "斜岩哨所", 1290.8f, 1722f, 12, 2, 1, 5, 2, true),
            new PatrolSite("ridge", "山脊行囊", 1382.21f, 1699.79f, 0, 0, 2, 1, 1),
            new PatrolSite("low-bank", "旧船坞补给", 1444f, 1610f, 0, 0, 1, 2, 1),
            new PatrolSite("ridge-lens", "松岭余晖", 1178,1846,15,1,4,2,3,true),
            new PatrolSite("west-glint", "西岸白烛", 1106,1642,13,3,2,2,3),
            new PatrolSite("south-lens", "渡口遗光", 1200.52f,1376.52f,14,2,2,5,3,true),
            new PatrolSite("salt-halo", "盐湾灯影", 1346,1354,14,3,2,3,3),
            // Existing patrol indices and IDs are used by saves and the radio.
            new PatrolSite("post-mist", "落信坡", 1333,1682,8.6f,0,2,1,1),
            new PatrolSite("post-bell", "失声钟场", 1335,1665,7.6f,2,1,2,1,true),
            new PatrolSite("roam-fork","斜枝岔口",1340,1676,5.1f,0,1,0,1),
            new PatrolSite("roam-still","静风谷",1320,1674,6.4f,0,1,1,1),
            new PatrolSite("roam-knoll","南坡石脊",1324,1658,6.3f,1,0,2,1,true),
            new PatrolSite("roam-post","旧邮路",1320,1693,6.4f,0,2,0,1),
            new PatrolSite("roam-star","星屑坡",1345,1714,6.5f,0,0,1,1),
            // Append only. The first 27 entries include the original relay, mail and roaming routes.
            new PatrolSite("amber-slip","塔西滑坡",1296,1696,9,2,3,2,1,false,true,DuskKind.Rune),
            new PatrolSite("amber-crag","松脂岩阶",1460,1585,13,2,3,3,2,false,true,DuskKind.Rune),
            new PatrolSite("thaw-sand","薄冰汀",1260,1770,12,0,2,2,2,false,true,DuskKind.Frost),
            new PatrolSite("thaw-inlet","白露河口",1210,1810,14,0,2,3,2,false,true,DuskKind.Frost),
            new PatrolSite("sun-scar","栖日坡",1405,1485,19,1,4,3,4,false,true,DuskKind.Dawn),
            new PatrolSite("wind-shelf","悬风岭",1190,2040,20,2,3,5,4,false,true,DuskKind.Wind),
            new PatrolSite("rune-east","东岭旧矿径",1500,1650,12,2,2,4,2,false,false,DuskKind.Rune),
            new PatrolSite("frost-reed","苇湾浅冰",1195,1725,12,0,3,1,2,false,false,DuskKind.Frost),
            new PatrolSite("rune-salt","南滩石脊",1255,1380,13,2,2,4,2,false,false,DuskKind.Rune),
            new PatrolSite("frost-copse","沉蓝林",1080,1655,13,1,3,1,3,false,false,DuskKind.Frost),
            new PatrolSite("frost-rise","雾凇台",1500,1505,12,1,3,2,2,false,false,DuskKind.Frost),
            new PatrolSite("rune-stairs","北岭碎阶",1185,1925,12,2,3,3,2,false,false,DuskKind.Rune),
            // Append-only IDs. The requested position is the base of the building, not the chest.
            new PatrolSite("watch-antler","鹿角树屋",1495,1590,19,1,6,2,4,false,true,DuskKind.Dawn,
                new WatchCourt(0,"Antler",13,9.6f,168,2,"赤翎巡林者","避开折返焰痕")),
            new PatrolSite("watch-cloister","落星回廊",1160,1285,25,2,2,6,5,false,true,DuskKind.Wind,
                new WatchCourt(1,"Cloister",12,12,0,7,"回廊风主","留意回卷的风环")),
            new PatrolSite("watch-hearth","苔灯木舍",1185,1770,19,1,5,2,4,false,true,DuskKind.Rune,
                new WatchCourt(2,"Hearth",16,10.6f,0,1,"负灯岩翁","石拳落下后再躲一次")),
            new PatrolSite("watch-chantry","雾钟堂",950,1845,23,2,2,5,5,false,true,DuskKind.Frost,
                new WatchCourt(3,"Chantry",22,11,180,6,"寒钟司祭","霜圈会再追一次")),
            new PatrolSite("watch-lintel","守夜石门",1825,1620,20,2,2,6,4,false,true,DuskKind.Rune,
                new WatchCourt(4,"Lintel",11,8,0,4,"金锁门卫","石拳蓄力时破甲")),
            new PatrolSite("watch-azure","苍晶塔",1805,1880,24,0,3,4,6,false,true,DuskKind.Wind,
                new WatchCourt(5,"Azure",21,13,0,1,"青穹翼王","跃过风环再躲落雷")),
            new PatrolSite("stock-0","西岭护灯场",915,1615,14,1,4,4,3,false,true,DuskKind.Rune),
            new PatrolSite("stock-1","南岬护灯场",1260,1055,14,2,4,4,3,false,true,DuskKind.Frost),
            new PatrolSite("stock-2","东川护灯场",1850,1585,14,1,4,4,3,false,true,DuskKind.Dawn),
            new PatrolSite("stock-3","北松护灯场",1750,1940,14,2,4,4,3,false,true,DuskKind.Wind),
            new PatrolSite("stock-4","白露护灯场",1180,1975,14,1,4,4,3,false,true,DuskKind.Rune),
            new PatrolSite("stock-5","云顶护灯场",765,2005,14,2,4,4,3,false,true,DuskKind.Frost),
            new PatrolSite("lodge-0","北坡伐木棚",1260,1880,16,1,5,2,3,false,true,DuskKind.Rune) { lodge=0 },
            new PatrolSite("lodge-1","东滩石关",1745,1800,16,2,2,5,3,false,true,DuskKind.Frost) { lodge=4 },
            new PatrolSite("lodge-2","盐路猎舍",1120,1335,16,1,5,2,3,false,true,DuskKind.Dawn) { lodge=2 },
            new PatrolSite("lodge-3","南溪树屋",1375,1415,16,2,2,5,3,false,true,DuskKind.Wind) { lodge=1 },
            new PatrolSite("lodge-4","杉间木场",1135,1695,16,1,5,2,3,false,true,DuskKind.Rune) { lodge=0 },
            new PatrolSite("lodge-5","断岭石关",1040,1885,16,2,2,5,3,false,true,DuskKind.Frost) { lodge=4 },
            new PatrolSite("lodge-6","落潮石棚",1435,1355,16,1,5,2,3,false,true,DuskKind.Dawn) { lodge=0 },
            new PatrolSite("lodge-7","雪线猎舍",1620,2035,16,2,2,5,3,false,true,DuskKind.Wind) { lodge=2 },
            new PatrolSite("lodge-8","赤峡树屋",890,1355,16,1,5,2,3,false,true,DuskKind.Rune) { lodge=1 },
            new PatrolSite("lodge-9","雁回木场",1035,2060,16,2,2,5,3,false,true,DuskKind.Frost) { lodge=0 },
            new PatrolSite("lodge-10","天脊石关",1595,2150,16,1,5,2,3,false,true,DuskKind.Dawn) { lodge=4 },
        };

        private const int PatrolMaskSize = 1024;
        private const string PatrolChestAsset = "LastLightRoutes/PatrolChest/";
        private Transform patrolRoot;
        private Terrain patrolTerrain;
        private Material patrolChestMaterial;
        private Texture2D patrolClearMap;
        private byte[] patrolPixels;
        private float nextPatrolCheck;
        internal Texture2D PatrolClearMap => patrolClearMap;

        private void InstallExploration()
        {
            if (!TowerStorageAvailable() || !Terrain.activeTerrain) return;
            patrolTerrain = Terrain.activeTerrain;
            var grove=patrolTerrain.terrainData.treeInstances;
            var wisp = Resources.Load<GameObject>("LastLightEncounters/WispSoul/model");
            const string shellPath = "LastLightEncounters/Shellback/";
            var shell = Resources.Load<GameObject>(shellPath + "model");
            var shellIdle = Resources.Load<AnimationClip>(shellPath + "idle");
            var shellRun = Resources.Load<AnimationClip>(shellPath + "run");
            var shellLeap = Resources.Load<AnimationClip>(shellPath + "jump");
            if (!wisp) return;
            patrolRoot = new GameObject("雾谷探索据点").transform;
            foreach (var site in patrols)
            {
                Vector3 center, toward;
                if(site.lodge>=0)
                {
                    // Keep outworks out of the story circuit and its job numbers.
                    bool cabin=site.lodge==0;
                    site.mill=new WatchCourt(-1,"",cabin?6f:site.lodge==4?9f:11f,cabin?7f:9f,site.lodge==1?168:0,0,"","");
                    site.court=site.mill;
                    bool located=LocateCourt(site,grove,out center,out toward);
                    site.court=null;
                    if(!located){Debug.LogWarning("野外工场缺少空地 "+site.name);continue;}
                }
                else if (site.court!=null)
                {
                    if(!LocateCourt(site,grove,out center,out toward)) { Debug.LogWarning("无法安放地标 "+site.name); continue; }
                }
                else if (IsWindowPatrol(site) || site.roaming)
                {
                    if (!Walkable(patrolTerrain,site.preferred,out center)) continue;
                    toward = site==BellCamp ? new Vector3(.58f,0,.815f).normalized : Vector3.right;
                }
                else if (!FindPatrolSite(site.preferred, out center, out toward)) continue;
                var root = new GameObject(site.name).transform;
                root.SetParent(patrolRoot, false);
                root.SetPositionAndRotation(center, Quaternion.LookRotation(toward));
                site.center = center;
                site.approach = ForestGround(patrolTerrain, center + toward * 4.3f);
                Vector3 side = Vector3.Cross(Vector3.up, toward);
                Vector3 cache = ForestGround(patrolTerrain, center - toward * 1.25f + side * .45f);
                var chest = site.roaming
                    ? PlaceProp(root,site.name+" · 灯篮",root.InverseTransformPoint(cache)-Vector3.up*.076f,
                        LetterAssets+"Freight/",new Vector2(1.10f,.92f),ref freightMat)
                    : PlaceProp(root, site.name + "宝箱", root.InverseTransformPoint(cache), PatrolChestAsset,
                        new Vector2(1.46f, .89f), ref patrolChestMaterial);
                if (!chest) { Destroy(root.gameObject); continue; }
                if (site.roaming)
                {
                    var lid=chest.GetComponent<BoxCollider>();
                    var basket=PlaceProp(chest.transform,"遗失的灯篮",lid.center+Vector3.up*lid.size.y*.5f,
                        LetterAssets+"Basket/",new Vector2(.79f,.56f),ref basketMat);
                    if (basket) basket.transform.localRotation=Quaternion.Euler(0,13f,0);
                }
                site.chest = chest.AddComponent<LastLightObject>();
                site.chest.kind = ObjectKind.PatrolChest;
                site.chest.label = site.name + (site.roaming?"灯篮":"宝箱");

                if (site.radius > 0f)
                {
                    Vector3 guardPoint = ForestGround(patrolTerrain, center + toward * 1.55f - side * .75f);
                    var guard = new GameObject(site.name + (site.armored ? "伏壳兽" : "雾灵"));
                    guard.transform.SetParent(root, false);
                    guard.transform.position = guardPoint;
                    if (site.species!=DuskKind.None)
                    {
                        site.spirit=guard.AddComponent<LastLightDuskGuardian>();
                        if(site.court!=null) site.spirit.AssignWatch(site.court.index,site.court.title,site.court.hint);
                        site.spirit.Initialize(this,patrolTerrain,site.species);
                        guard.name=site.name+" · "+site.spirit.Title;
                    }
                    else if (site.theme == 3)
                    {
                        guard.name = site.name + "潮汐水母";
                        site.tide = guard.AddComponent<LastLightTideKeeper>();
                        if (!site.tide.Initialize(this, patrolTerrain))
                        {
                            Destroy(guard);
                            var alternate = new GameObject(site.name + "雾灵");
                            alternate.transform.SetParent(root, false);
                            alternate.transform.position = LastLightWisp.HoverPosition(patrolTerrain, guardPoint);
                            site.wisp = alternate.AddComponent<LastLightWisp>();
                            site.wisp.Initialize(this, patrolTerrain, wisp);
                        }
                    }
                    else if (site.armored && shell && shellIdle && shellRun && shellLeap)
                    {
                        site.shell = guard.AddComponent<LastLightShellback>();
                        if (!site.shell.Initialize(this, patrolTerrain, shell, shellIdle, shellRun, shellLeap, site.theme == 2 ? 1 : 0))
                        {
                            Destroy(root.gameObject);
                            site.chest = null;
                            continue;
                        }
                    }
                    else
                    {
                        guard.transform.position = LastLightWisp.HoverPosition(patrolTerrain, guardPoint);
                        site.wisp = guard.AddComponent<LastLightWisp>();
                        site.wisp.Initialize(this, patrolTerrain, wisp);
                    }

                    if(site.roaming) {
                        if(site.wisp)site.wisp.PatrolArc(site.center.x*.094f);
                        site.releasedLife=new GameObject(site.name+" · 雾后蓝蝶");
                        var nest=site.releasedLife.transform;
                        nest.SetParent(root,false);
                        nest.position=cache;
                        AddWoodlandCreature(nest,patrolTerrain,new Vector3(.41f,0,.32f),site.center.z*.17f,false,.42f);
                        AddWoodlandMotes(nest);
                        site.butterfly=nest.GetComponentInChildren<LastLightForestDrifter>();
                        site.releasedLife.SetActive(false);
                        continue;
                    }
                    if (IsWindowPatrol(site)) continue; // Dedicated mail and clock props are placed after the roads.
                    if (site.fire) PlacePatrolBrazier(root, site, SupportedPatrolPoint(
                        center + side * 3.05f, center + side * 2.10f));
                    if (site.court!=null || site.mill!=null) continue;
                    AddPatrolLandmark(root, site, SupportedPatrolPoint(
                        center - side * 3.45f - toward * 1.9f, center - side * 2.45f - toward * 1.28f));
                    if (Walkable(patrolTerrain, center - toward * 4.70f + side * 2.85f, out Vector3 supply))
                        PlaceProp(root, "遗落的补给木箱", root.InverseTransformPoint(supply),
                            StorageAsset, new Vector2(1.15f, .79f), ref crateMaterial);
                }
            }
            InstallFieldPockets();
            InstallPatrolRadio();
            InstallRelays();
        }

        private bool FindPatrolSite(Vector3 preference, out Vector3 site, out Vector3 approach)
        {
            Vector3 toward = Vector3.ProjectOnPlane(ClearAreaCenter - preference, Vector3.up).normalized;
            for (int i = 0; i < 57; i++)
            {
                float radius = i == 0 ? 0f : 2.1f + (i - 1) / 8 * 2.35f;
                Vector3 candidate = preference + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * radius;
                if (!Walkable(patrolTerrain, candidate, out site) || site.y < 64f) continue;
                if ((forestCache && (forestCache.transform.position - site).sqrMagnitude < 18f * 18f) ||
                    (lakeBeacon && (lakeBeacon.transform.position - site).sqrMagnitude < 18f * 18f)) continue;
                bool overlaps = false;
                foreach (var existing in patrols)
                    if (existing.chest && (existing.center - site).sqrMagnitude < 22f * 22f) { overlaps = true; break; }
                if (overlaps) continue;

                for (int route = 0; route < 8; route++)
                {
                    approach = Quaternion.Euler(0, 45f * route, 0) * toward;
                    Vector3 side = Vector3.Cross(Vector3.up, approach);
                    if (!Walkable(patrolTerrain, site + approach * 1.55f - side * .75f, out Vector3 guard) ||
                        !Walkable(patrolTerrain, site - approach * 1.25f + side * .45f, out var box) ||
                        !Walkable(patrolTerrain, site + approach * 2.9f, out Vector3 inner) ||
                        !Walkable(patrolTerrain, site + approach * 3.55f, out Vector3 mid) ||
                        !Walkable(patrolTerrain, site + approach * 4.3f, out Vector3 path) ||
                        Mathf.Abs(path.y - mid.y) > .38f || Mathf.Abs(mid.y - inner.y) > .38f ||
                        !Walkable(patrolTerrain, site + approach * 7f, out _) ||
                        Mathf.Abs(path.y - site.y) > 1.2f || Mathf.Abs(guard.y - box.y) > .85f) continue;
                    return true;
                }
            }

            site = approach = default;
            return false;
        }

        private Vector3 SupportedPatrolPoint(Vector3 wider, Vector3 fallback)
            => Walkable(patrolTerrain, wider, out Vector3 supported) ? supported : fallback;

        private void AddPatrolLandmark(Transform root, PatrolSite site, Vector3 candidate)
        {
            if (!Walkable(patrolTerrain, candidate, out Vector3 point)) return;
            if (site.theme == 2)
                PlaceProp(root, "散落的采石料", root.InverseTransformPoint(point),
                    "LastLightGathering/LooseStone/", new Vector2(1.55f, .95f), ref looseStone);
            else if (site.theme == 1)
                PlaceProp(root, "弃置的运货箱", root.InverseTransformPoint(point), StorageAsset,
                    new Vector2(.98f, .75f), ref crateMaterial);
            else
                PlaceProp(root, "巡灯工具箱", root.InverseTransformPoint(point), "LastLightRoutes/Toolbox/",
                    new Vector2(.62f, .46f), ref shedToolbox);
        }

        private void PlacePatrolBrazier(Transform root, PatrolSite site, Vector3 point)
        {
            point = ForestGround(patrolTerrain, point);
            var prop = PlaceProp(root, site.name + "火盆", root.InverseTransformPoint(point),
                ForestTowerAsset + "IronBrazier/", new Vector2(1.42f, 1.02f), ref towerLampMaterial);
            if (!prop) return;
            site.brazier = prop.AddComponent<LastLightObject>();
            site.brazier.kind = ObjectKind.PatrolBrazier;
            site.brazier.label = site.name + "火盆";
            site.brazier.beacon = AddTowerLight(prop.transform, BrazierFirePosition(prop), new Color(1f, .68f, .38f), site.court==null?10f:6.8f, 10f, 6.2f);
            var flame = site.brazier.beacon.gameObject.AddComponent<LastLightTowerFlame>();
            flame.Initialize(site.brazier.beacon, site.court==null?1.65f:.63f);
        }

        private void TickExploration()
        {
            if (!patrolRoot || Time.unscaledTime < nextPatrolCheck) return;
            nextPatrolCheck = Time.unscaledTime + .30f;
            RefreshFieldProps();
            TickWatchfires();
            TickPosts();
            TickDusk();
            bool update = false;
            foreach (var site in patrols)
            {
                if (site.radius <= 0f || !site.chest || site.cleared || !site.Defeated) continue;
                if (Time.time - site.DefeatedAt < 1.5f) continue;
                site.cleared = true;
                if (IsWindowPatrol(site)) FreeWindowLight(site);
                if (site.releasedLife) {
                    site.releasedLife.SetActive(true);
                    LastLightSfx.PlayAt("glade_wings",site.center+Vector3.up,.54f);
                    SendLetterGlow(site.center+Vector3.up*1.5f,site.chest.transform.position+Vector3.up*.65f);
                }
                update = true;
            }
            if (update) { RebuildPatrolClear(); RequestProgressSave(); }
        }

        internal void GetPatrolVolumes(Vector3 camera, Vector4[] volumes, float[] strengths)
        {
            System.Array.Clear(volumes, 0, volumes.Length);
            System.Array.Clear(strengths, 0, strengths.Length);
            foreach (var site in patrols)
            {
                if (!site.chest || site.radius <= 0f) continue;
                float strength = site.Defeated ? 1f - Mathf.SmoothStep(0f, 1f, (Time.time - site.DefeatedAt) / 2.3f) : 1f;
                if (strength <= .002f || (site.center - camera).sqrMagnitude > 165f * 165f) continue;
                PlaceVolume(site.center,site.radius,strength);
            }
            foreach(var unit in driftPool)
                if(unit && unit.gameObject.activeSelf && unit.Mist>.002f)PlaceVolume(unit.Home,GroveRadius,unit.Mist);

            void PlaceVolume(Vector3 location,float radius,float strength)
            {
                Vector3 center=location+Vector3.up*1.35f;
                for (int i = 0; i < volumes.Length; i++)
                {
                    var other = new Vector3(volumes[i].x, volumes[i].y, volumes[i].z);
                    if (volumes[i].w > 0 && (other - camera).sqrMagnitude <= (center - camera).sqrMagnitude) continue;
                    for (int j = volumes.Length - 1; j > i; j--) { volumes[j] = volumes[j - 1]; strengths[j] = strengths[j - 1]; }
                    volumes[i] = new Vector4(center.x, center.y, center.z, radius);
                    strengths[i] = strength;
                    break;
                }
            }
        }

        private void RebuildPatrolClear()
        {
            if (!patrolTerrain) return;
            if (!patrolClearMap)
            {
                patrolPixels = new byte[PatrolMaskSize * PatrolMaskSize];
                patrolClearMap = new Texture2D(PatrolMaskSize, PatrolMaskSize, TextureFormat.R8, false, true)
                    { name = "探索据点退雾", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            }
            System.Array.Clear(patrolPixels, 0, patrolPixels.Length);
            Vector3 origin = patrolTerrain.transform.position;
            Vector3 size = patrolTerrain.terrainData.size;
            float perX = size.x / PatrolMaskSize, perZ = size.z / PatrolMaskSize;
            foreach (var site in patrols)
            {
                if (site.radius<=0 || !site.chest || (!site.cleared && !site.Defeated)) continue;
                Paint(site.center,site.radius*1.24f);
            }
            foreach(var spot in groveClear)Paint(spot,GroveRadius*1.33f);

            void Paint(Vector3 center,float radius)
            {
                Vector3 p = center - origin;
                int minX = Mathf.Max(0, Mathf.FloorToInt((p.x - radius) / perX));
                int maxX = Mathf.Min(PatrolMaskSize - 1, Mathf.CeilToInt((p.x + radius) / perX));
                int minZ = Mathf.Max(0, Mathf.FloorToInt((p.z - radius) / perZ));
                int maxZ = Mathf.Min(PatrolMaskSize - 1, Mathf.CeilToInt((p.z + radius) / perZ));
                for (int z = minZ; z <= maxZ; z++)
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = (x + .5f) * perX - p.x, dz = (z + .5f) * perZ - p.z;
                    float edge = Mathf.InverseLerp(radius * .58f, radius, Mathf.Sqrt(dx * dx + dz * dz));
                    byte clear = (byte)Mathf.RoundToInt((1f - Mathf.SmoothStep(0, 1, edge)) * 255f);
                    int index = z * PatrolMaskSize + x;
                    if (clear > patrolPixels[index]) patrolPixels[index] = clear;
                }
            }
            patrolClearMap.SetPixelData(patrolPixels, 0);
            patrolClearMap.Apply(false, false);
        }

        private void ResetPatrols()
        {
            foreach (var site in patrols)
            {
                if (site.wisp) site.wisp.ResetFight();
                if (site.shell) site.shell.ResetFight();
                if (site.tide) site.tide.ResetFight();
                if (site.spirit) site.spirit.ResetFight();
            }
        }
    }
}
