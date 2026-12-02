using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BikiniBottom.EditorTools
{
    /// <summary>Render semua kamera di scene Day/Night ke PNG (untuk cek cepat / thumbnail laporan).</summary>
    public static class SandyShotCapture
    {
        [MenuItem("Bikini Bottom/Capture Screenshot Semua Kamera")]
        public static void CaptureAll()
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Screenshots"));
            Directory.CreateDirectory(outDir);
            foreach (var scenePath in new[] { SandyAreaBuilder.DAY_SCENE, SandyAreaBuilder.NIGHT_SCENE })
            {
                EditorSceneManager.OpenScene(scenePath);
                string tag = Path.GetFileNameWithoutExtension(scenePath);
                foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
                    bool wasEnabled = cam.enabled;
                    cam.enabled = true;
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes(Path.Combine(outDir, $"{tag}_{cam.name}.png"), tex.EncodeToPNG());
                    RenderTexture.active = null;
                    cam.targetTexture = null;
                    cam.enabled = wasEnabled;
                    Object.DestroyImmediate(tex);
                    rt.Release();
                }
            }
            Debug.Log("[Bikini Bottom] Screenshot disimpan di " + outDir);
        }
    }
}
