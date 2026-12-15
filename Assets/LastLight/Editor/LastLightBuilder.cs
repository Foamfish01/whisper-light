using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastLight.Editor
{
    public static class LastLightBuilder
    {
        private const string Root = "Assets/LastLight";
        private const string DemoScene = Root + "/Scenes/WhisperLightDemo.unity";
        private static Material grass, soil, wood, stone, water, brass, glow;

        [MenuItem("Last Light/Generate Open Source Demo")]
        public static void BuildScene()
        {
            if (EditorSceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Save the current scene before building Last Light.");
            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(Root + "/Materials");
            AssetDatabase.Refresh();
            ConfigureAxes();
            ConfigureModels();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            grass = MakeMaterial("Heather", new Color(0.19f, 0.28f, 0.23f));
            soil = MakeMaterial("Path", new Color(0.39f, 0.34f, 0.25f));
            wood = MakeMaterial("Old timber", new Color(0.24f, 0.15f, 0.09f));
            stone = MakeMaterial("Lighthouse stone", new Color(0.40f, 0.47f, 0.43f));
            water = MakeMaterial("Creek", new Color(0.10f, 0.35f, 0.40f));
            brass = MakeMaterial("Brass", new Color(0.65f, 0.40f, 0.15f));
            glow = MakeMaterial("Warm light", new Color(1, 0.62f, 0.20f));
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(1, 0.45f, 0.09f) * 2);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.38f, 0.48f, 0.48f);
            RenderSettings.fogDensity = 0.018f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.59f, 0.67f, 0.69f);
            RenderSettings.ambientEquatorColor = new Color(0.35f, 0.39f, 0.34f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.23f, 0.20f);
            RenderSettings.skybox = null;
            var sun = new GameObject("Morning sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1, 0.91f, 0.77f);
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(30, -35, 0);
            RenderSettings.sun = sun;
            var sky = MakeMaterial("Morning sky", Color.white);
            sky.shader = Shader.Find("Skybox/Procedural");
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_AtmosphereThickness", 1.1f);
            sky.SetColor("_SkyTint", new Color(0.58f, 0.68f, 0.72f));
            sky.SetColor("_GroundColor", new Color(0.27f, 0.31f, 0.28f));
            RenderSettings.skybox = sky;
            QualitySettings.shadowDistance = 70;

            Transform landscape = new GameObject("Landscape").transform;
            Box("South bank", new Vector3(0, -0.6f, -34), new Vector3(150, 1, 72), grass, landscape);
            Box("North bank", new Vector3(0, -0.6f, 45), new Vector3(150, 1, 70), grass, landscape);
            Box("Creek bed", new Vector3(0, -1.4f, 6), new Vector3(150, 0.4f, 8), stone, landscape);
            Box("Water", new Vector3(0, -0.7f, 6), new Vector3(150, 0.05f, 8), water, landscape, false);
            Box("Long way across", new Vector3(-35, -0.17f, 6), new Vector3(8, 0.3f, 9), stone, landscape);
            Path(new Vector3(0, 0, -18), new Vector3(0, 0, 1), landscape);
            Path(new Vector3(0, 0, 11), new Vector3(0, 0, 31), landscape);
            Path(new Vector3(0, 0, -7), new Vector3(-35, 0, -7), landscape);
            Path(new Vector3(-35, 0, -7), new Vector3(-35, 0, 22), landscape);
            Path(new Vector3(-35, 0, 22), new Vector3(0, 0, 31), landscape);

            Transform forest = new GameObject("Kenney woodland").transform;
            UnityEngine.Random.InitState(1281);
            string[] trees = ModelPaths("Nature").Where(p => (PathName(p).StartsWith("tree_pinetall") || PathName(p) == "tree_oak" || PathName(p) == "tree_oak_dark")).ToArray();
            string[] rocks = ModelPaths("Nature").Where(p => PathName(p).StartsWith("rock")).ToArray();
            if (trees.Length == 0 || rocks.Length == 0) throw new InvalidOperationException("Import Nature Kit FBX assets first.");
            for (int i = 0; i < 650; i++)
            {
                float x = UnityEngine.Random.Range(-65f, 65f);
                float z = UnityEngine.Random.Range(-55f, 65f);
                if (Mathf.Abs(z - 6) < 7 || Mathf.Abs(x) < 4.5f ||
                    Mathf.Abs(x + 35) < 7 || (z < -8 && z > -25 && x > -18 && x < 17) ||
                    (z > 22 && z < 40 && Mathf.Abs(x) < 13) || Mathf.Abs(z + 7) < 4 || Mathf.Abs(z - 22) < 4) continue;
                var tree = Model(trees[i % trees.Length], new Vector3(x, -0.1f, z), UnityEngine.Random.Range(3.4f, 6.5f), forest);
                tree.transform.rotation = Quaternion.Euler(0, UnityEngine.Random.Range(0, 360), 0);
                var trunk = tree.GetComponent<BoxCollider>();
                trunk.size = new Vector3(trunk.size.x * 0.2f, trunk.size.y * 0.6f, trunk.size.z * 0.2f);
            }
            string grassModel = ModelPaths("Survival").First(p => PathName(p) == "patch-grass-large");
            for (int i = 0; i < 120; i++)
            {
                float z = UnityEngine.Random.Range(-23, 26);
                if (z > 1 && z < 11) continue;
                float x = (i % 2 == 0 ? -1 : 1) * UnityEngine.Random.Range(2.4f, 5.2f);
                var patch = Model(grassModel, new Vector3(x, -0.09f, z), 0.18f, forest);
                UnityEngine.Object.DestroyImmediate(patch.GetComponent<BoxCollider>());
            }
            for (int i = 0; i < 45; i++)
            {
                float x = UnityEngine.Random.Range(-65f, 65f);
                float z = UnityEngine.Random.Range(-48f, 60f);
                if (Mathf.Abs(x) < 7 || Mathf.Abs(x + 35) < 7 || Mathf.Abs(z - 6) < 9) continue;
                Model(rocks[i % rocks.Length], new Vector3(x, -0.1f, z), UnityEngine.Random.Range(0.7f, 2.5f), forest);
            }
            for (int i = 0; i < 20; i++)
            {
                float angle = i * Mathf.PI * 2 / 20;
                Model(rocks[i % rocks.Length], new Vector3(Mathf.Sin(angle) * 73, -0.3f, 7 + Mathf.Cos(angle) * 65), 8 + i % 4, forest);
            }
            BuildCamp();
            BuildBridge();
            BuildTower();
            BuildResources(rocks);
            BuildPlayer();
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), DemoScene))
                throw new InvalidOperationException("Could not save the demo scene.");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(DemoScene, true) };
            SceneView.lastActiveSceneView?.LookAt(new Vector3(0, 3, -1), Quaternion.Euler(32, 28, 0), 55);
            Debug.Log("[LastLight] Prototype scene generated with Kenney assets.");
        }

        private static string PathName(string path) { return System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant(); }
        private static string[] ModelPaths(string pack)
        {
            return AssetDatabase.FindAssets("t:Model", new[] { Root + "/Art/" + pack })
                .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).OrderBy(p => p).ToArray();
        }

        private static void ConfigureModels()
        {
            foreach (string pack in new[] { "Nature", "Survival" })
            foreach (string path in ModelPaths(pack))
            {
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer.materialImportMode == ModelImporterMaterialImportMode.ImportStandard) continue;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importer.SaveAndReimport();
            }
        }

        private static GameObject Model(string path, Vector3 position, float height, Transform parent)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            instance.transform.SetParent(parent);
            instance.transform.position = Vector3.zero;
            var renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) throw new InvalidOperationException("Model has no renderer: " + path);
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float scale = height / Mathf.Max(bounds.size.y, 0.01f);
            instance.transform.localScale *= scale;
            instance.transform.position = position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
            var collider = instance.AddComponent<BoxCollider>();
            collider.center = instance.transform.InverseTransformPoint(position + Vector3.up * height / 2);
            collider.size = new Vector3(bounds.size.x, bounds.size.y, bounds.size.z);
            return instance;
        }

        private static GameObject Survival(string namePart, Vector3 position, float height, Transform parent)
        {
            string path = ModelPaths("Survival").FirstOrDefault(p => PathName(p) == namePart)
                ?? ModelPaths("Survival").FirstOrDefault(p => PathName(p).Contains(namePart));
            if (path == null) throw new InvalidOperationException("Missing Survival Kit model matching " + namePart);
            return Model(path, position, height, parent);
        }

        private static void BuildCamp()
        {
            var camp = new GameObject("Camp · Kenney Survival Kit").transform;
            string tent = ModelPaths("Nature").First(p => PathName(p) == "tent_detailedopen");
            Model(tent, new Vector3(-6, -0.1f, -11), 2.8f, camp);
            Survival("campfire-pit", new Vector3(-3, -0.1f, -13), 0.65f, camp);
            Survival("workbench", new Vector3(6, -0.1f, -17), 1.2f, camp);
            Survival("barrel", new Vector3(8, -0.1f, -19), 1.2f, camp);
            Survival("box", new Vector3(7, -0.1f, -20), 0.9f, camp);
            var fire = new GameObject("Fire light").AddComponent<Light>();
            fire.transform.SetParent(camp);
            fire.transform.position = new Vector3(-3, 1, -13);
            fire.type = LightType.Point; fire.range = 9; fire.color = new Color(1, 0.55f, 0.22f); fire.intensity = 2;
            var marker = Box("Camp supply", new Vector3(-3, 0.7f, -12.3f), new Vector3(0.5f, 0.7f, 0.5f), brass, camp);
            marker.AddComponent<LastLightObject>().kind = ObjectKind.Camp;
            marker.GetComponent<LastLightObject>().label = "守灯人营地";
        }

        private static void BuildBridge()
        {
            var root = new GameObject("Bridge repair").transform;
            var deck = new GameObject("Repaired timber bridge");
            deck.transform.SetParent(root);
            for (int i = 0; i < 19; i++)
                Box("Bridge plank", new Vector3(0, 0.03f, 2 + i * 0.44f), new Vector3(3.6f, 0.24f, 0.40f), wood, deck.transform);
            foreach (float x in new[] { -1.7f, 1.7f })
            {
                Box("Handrail", new Vector3(x, 1.1f, 6), new Vector3(0.12f, 0.15f, 8.7f), wood, deck.transform);
                for (int i = 0; i < 5; i++) Box("Post", new Vector3(x, 0.55f, 2 + i * 2), new Vector3(0.18f, 1.5f, 0.18f), wood, deck.transform);
            }
            deck.SetActive(false);
            var sign = Survival("sign", new Vector3(2.2f, -0.1f, 0.5f), 1.7f, root);
            var interact = sign.AddComponent<LastLightObject>();
            interact.kind = ObjectKind.Bridge; interact.label = "溪流木桥"; interact.completedVisual = deck;
        }

        private static void BuildTower()
        {
            Transform root = new GameObject("First lighthouse").transform;
            Box("Foundation", new Vector3(0, 0.10f, 31), new Vector3(7, 0.4f, 7), stone, root);
            for (int i = 0; i < 5; i++)
            {
                var drum = Primitive("Stone drum", PrimitiveType.Cylinder, new Vector3(0, 1.2f + i * 1.6f, 31),
                    new Vector3(3.6f - i * 0.22f, 0.8f, 3.6f - i * 0.22f), stone, root);
                drum.transform.Rotate(0, i * 15, 0);
                Primitive("Brass band", PrimitiveType.Cylinder, new Vector3(0, 2 + i * 1.6f, 31),
                    new Vector3(3.8f - i * 0.22f, 0.08f, 3.8f - i * 0.22f), brass, root);
            }
            Primitive("Lantern roof", PrimitiveType.Cylinder, new Vector3(0, 11, 31), new Vector3(4.4f, 0.25f, 4.4f), stone, root);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3;
                Box("Lantern frame", new Vector3(Mathf.Sin(a) * 1.6f, 9.8f, 31 + Mathf.Cos(a) * 1.6f), new Vector3(0.18f, 2.3f, 0.18f), brass, root);
            }
            var core = Primitive("Living flame", PrimitiveType.Sphere, new Vector3(0, 9.6f, 31), new Vector3(1.5f, 2.1f, 1.5f), glow, root, false);
            core.SetActive(false);
            var beacon = new GameObject("Beacon light").AddComponent<Light>();
            beacon.transform.SetParent(root); beacon.transform.position = new Vector3(0, 9, 31);
            beacon.type = LightType.Point; beacon.range = 36; beacon.color = new Color(1, 0.64f, 0.26f); beacon.intensity = 5; beacon.enabled = false;
            var console = Box("Repair pedestal", new Vector3(0, 0.7f, 26.5f), new Vector3(1.1f, 1.4f, 0.8f), brass, root);
            var interact = console.AddComponent<LastLightObject>();
            interact.kind = ObjectKind.Tower; interact.label = "林地灯塔"; interact.beacon = beacon; interact.completedVisual = core;
        }

        private static void BuildResources(string[] rocks)
        {
            var root = new GameObject("Collectible resources").transform;
            for (int i = 0; i < 8; i++)
            {
                var resource = Survival("log", new Vector3((i % 2 == 0 ? -1 : 1) * (3.2f + i % 3), -0.1f, -11 + i * 1.4f), 0.5f, root);
                var interact = resource.AddComponent<LastLightObject>(); interact.kind = ObjectKind.Wood; interact.label = "木料 +2";
            }
            for (int i = 0; i < 4; i++)
            {
                var resource = Model(rocks[i % rocks.Length], new Vector3(3.5f + i * 0.8f, -0.1f, 16 + i * 2.2f), 0.65f, root);
                var interact = resource.AddComponent<LastLightObject>(); interact.kind = ObjectKind.Stone; interact.label = "石料 +2";
            }
        }

        private static void BuildPlayer()
        {
            var root = new GameObject("Player"); root.transform.position = new Vector3(0, 0.2f, -18);
            var controller = root.AddComponent<CharacterController>();
            controller.height = 1.75f; controller.radius = 0.28f; controller.center = new Vector3(0, 0.875f, 0); controller.stepOffset = 0.35f;
            var head = new GameObject("Head pose").transform; head.SetParent(root.transform, false); head.localPosition = new Vector3(0, 1.65f, 0);
            var camera = new GameObject("Player Camera").AddComponent<Camera>(); camera.transform.SetParent(head, false);
            camera.tag = "MainCamera"; camera.fieldOfView = 70; camera.nearClipPlane = 0.08f; camera.farClipPlane = 230;
            camera.clearFlags = CameraClearFlags.Skybox; camera.backgroundColor = RenderSettings.fogColor;
            camera.gameObject.AddComponent<AudioListener>();
            var player = root.AddComponent<LastLightPlayer>(); player.head = head; player.view = camera;
        }

        [MenuItem("Last Light/Save Player Prefab From Active Scene")]
        public static void SavePlayerPrefab()
        {
            if (Application.isBatchMode)
                EditorSceneManager.OpenScene(DemoScene);
            var scene = EditorSceneManager.GetActiveScene();
            var player = scene.GetRootGameObjects().Select(root => root.GetComponent<LastLightPlayer>()).FirstOrDefault(owner => owner);
            if (!player || !player.head || !player.view)
                throw new InvalidOperationException("Open a scene with a configured Last Light player first.");
            const string folder = Root + "/Prefabs";
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            var instance = UnityEngine.Object.Instantiate(player.gameObject);
            try
            {
                instance.name = "Last Light Player";
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var prefabPlayer = instance.GetComponent<LastLightPlayer>();
                prefabPlayer.respawnPoint = null;
                PrefabUtility.SaveAsPrefabAsset(instance, folder + "/Last Light Player.prefab");
                Debug.Log("[LastLight] Reusable player prefab saved.");
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }

        private static void ConfigureAxes()
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/InputManager.asset")[0]);
            var axes = settings.FindProperty("m_Axes");
            string[] names = { "LLMoveX", "LLMoveY", "LLLookX", "LLLookY" };
            int[] channels = { 0, 1, 3, 4 };
            for (int n = 0; n < names.Length; n++)
            {
                bool exists = false;
                for (int i = 0; i < axes.arraySize; i++) if (axes.GetArrayElementAtIndex(i).FindPropertyRelative("m_Name").stringValue == names[n]) exists = true;
                if (exists) continue;
                axes.InsertArrayElementAtIndex(axes.arraySize);
                var axis = axes.GetArrayElementAtIndex(axes.arraySize - 1);
                axis.FindPropertyRelative("m_Name").stringValue = names[n];
                foreach (string field in new[] { "negativeButton", "positiveButton", "altNegativeButton", "altPositiveButton" }) axis.FindPropertyRelative(field).stringValue = "";
                axis.FindPropertyRelative("type").intValue = 2;
                axis.FindPropertyRelative("axis").intValue = channels[n];
                axis.FindPropertyRelative("joyNum").intValue = 0;
                axis.FindPropertyRelative("dead").floatValue = 0.18f;
                axis.FindPropertyRelative("sensitivity").floatValue = 1;
                axis.FindPropertyRelative("gravity").floatValue = 0;
                axis.FindPropertyRelative("invert").boolValue = false;
                axis.FindPropertyRelative("snap").boolValue = false;
            }
            settings.ApplyModifiedProperties();
        }

        private static Material MakeMaterial(string name, Color color)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(material, path); }
            material.color = color; material.SetFloat("_Glossiness", 0.15f); EditorUtility.SetDirty(material); return material;
        }
        private static GameObject Box(string name, Vector3 p, Vector3 s, Material m, Transform parent, bool collider = true)
        { return Primitive(name, PrimitiveType.Cube, p, s, m, parent, collider); }
        private static GameObject Primitive(string name, PrimitiveType type, Vector3 p, Vector3 s, Material m, Transform parent, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name; go.transform.SetParent(parent); go.transform.position = p; go.transform.localScale = s;
            go.GetComponent<Renderer>().sharedMaterial = m;
            if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
        private static void Path(Vector3 from, Vector3 to, Transform parent)
        {
            Vector3 delta = to - from;
            var path = Box("Woodland path", (from + to) / 2 + Vector3.down * 0.085f, new Vector3(3.6f, 0.04f, delta.magnitude), soil, parent, false);
            path.transform.rotation = Quaternion.LookRotation(delta);
        }

        public static void BuildWindows()
        {
            string alternate = Environment.GetEnvironmentVariable("LASTLIGHT_BUILD_OUTPUT");
            string output = string.IsNullOrWhiteSpace(alternate)
                ? System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Builds/WhisperLight/WhisperLight.exe"))
                : System.IO.Path.GetFullPath(alternate);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new[] { DemoScene }, output, BuildTarget.StandaloneWindows64, BuildOptions.None);
            Debug.Log("[LastLightBuild] result=" + report.summary.result);
            EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
