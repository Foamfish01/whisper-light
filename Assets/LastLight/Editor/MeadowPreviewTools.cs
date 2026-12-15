using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastLight.Editor
{
    public static class MeadowPreviewTools
    {
        const string Scenes = "Assets/ANGRY MESH/Stylized Pack - Meadow Environment/Scenes/";
        static double captureAt;

        [MenuItem("Last Light/Meadow Preview/Summer")]
        public static void OpenSummer() { Open("01_Summer"); }
        [MenuItem("Last Light/Meadow Preview/Autumn")]
        public static void OpenAutumn() { Open("02_Autumn"); }
        [MenuItem("Last Light/Meadow Preview/Winter")]
        public static void OpenWinter() { Open("03_Winter"); }
        [MenuItem("Last Light/Meadow Preview/Overview")]
        public static void OpenOverview() { Open("05_Overview"); }

        static void Open(string name)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Scenes + "Scene_MeadowEnvironment_" + name + ".unity");
            var cam = Camera.main ?? UnityEngine.Object.FindObjectsOfType<Camera>().FirstOrDefault();
            if (cam != null)
            {
                var view = EditorWindow.GetWindow<SceneView>();
                view.LookAtDirect(cam.transform.position + cam.transform.forward * 15f,
                    cam.transform.rotation, 15f);
                view.sceneLighting = true;
                view.Focus();
            }
            Debug.Log("[MeadowPreview] Opened " + name + "; cameras=" +
                string.Join("; ", UnityEngine.Object.FindObjectsOfType<Camera>().Select(c => c.name + " " + c.transform.position)));
            captureAt = EditorApplication.timeSinceStartup + 30;
            EditorApplication.update -= CaptureWhenReady;
            EditorApplication.update += CaptureWhenReady;
        }

        static void CaptureWhenReady()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                UnityEditor.ShaderUtil.anythingCompiling || EditorApplication.timeSinceStartup < captureAt) return;
            EditorApplication.update -= CaptureWhenReady;
            Capture();
        }

        [MenuItem("Last Light/Meadow Preview/Capture")]
        public static void Capture()
        {
            var cam = Camera.main ?? UnityEngine.Object.FindObjectsOfType<Camera>().FirstOrDefault();
            if (cam == null) { Debug.LogError("[MeadowPreview] No camera in demo scene."); return; }
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Captures/meadow-preview"));
            Directory.CreateDirectory(output);
            var rt = new RenderTexture(1920, 1080, 24);
            var previousTarget = cam.targetTexture;
            var previousActive = RenderTexture.active;
            Texture2D texture = null;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                texture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                texture.Apply();
                string path = output + "/" + EditorSceneManager.GetActiveScene().name + ".png";
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Debug.Log("[MeadowPreview] Screenshot " + path);
                var materials = UnityEngine.Object.FindObjectsOfType<Renderer>()
                    .SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToArray();
                File.WriteAllLines(output + "/report.txt", new[] {
                    "Scene: " + EditorSceneManager.GetActiveScene().path,
                    "Renderers: " + UnityEngine.Object.FindObjectsOfType<Renderer>().Length,
                    "Materials: " + materials.Length,
                    "Unsupported shaders: " + string.Join(", ", materials.Where(m => m.shader == null || !m.shader.isSupported).Select(m => m.name)),
                    "Camera: " + cam.name + " " + cam.transform.position,
                    "Terrains: " + string.Join("; ", Terrain.activeTerrains.Select(t => t.name + " size=" + t.terrainData.size))
                });
            }
            catch (Exception e) { Debug.LogException(e); }
            finally
            {
                cam.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }
    }
}
