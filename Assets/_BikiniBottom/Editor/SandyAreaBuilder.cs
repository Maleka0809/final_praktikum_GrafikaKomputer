using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BikiniBottom.EditorTools
{
    /// <summary>
    /// Menyusun bagian "Rumah Sandy + Jellyfish Fields" secara otomatis:
    /// texture PBR prosedural, material URP, setting import FBX Blender, prefab,
    /// profile post-processing, prefab area, lalu scene Sandy_Day & Sandy_Night.
    /// Menu: Bikini Bottom > Build Sandy + Jellyfish Fields
    /// (dijalankan otomatis sekali saat project pertama kali dibuka).
    /// </summary>
    public static class SandyAreaBuilder
    {
        const string ROOT = "Assets/_BikiniBottom";
        const string MODELS = ROOT + "/Models/SandyArea";
        const string MATS = ROOT + "/Materials";
        const string TEX = ROOT + "/Textures";
        const string PREFABS = ROOT + "/Prefabs";
        const string SETTINGS = ROOT + "/Settings";
        const string SCENES = ROOT + "/Scenes";
        public const string DAY_SCENE = SCENES + "/Sandy_Day.unity";
        public const string NIGHT_SCENE = SCENES + "/Sandy_Night.unity";

        // Tata letak (meter). Conch Street (area teman) ada di z = 36, area kita di bawahnya.
        static readonly Vector3 SANDY = new Vector3(-20f, 0f, 0f);
        static readonly Vector3 HILL = new Vector3(80f, 0f, -12f);
        const float CONCH_Z = 36f;
        static readonly Vector2[][] ROADS =
        {
            new[] { new Vector2(-20f, 11.2f), new Vector2(-20f, CONCH_Z - 3.5f) },   // Conch St -> rumah Sandy
            new[] { new Vector2(5f, CONCH_Z - 3.5f), new Vector2(42f, -4f) },        // Conch St -> Jellyfish Fields
            new[] { new Vector2(-14f, 16f), new Vector2(14.5f, 16f) },              // penghubung Sandy <-> jalan diagonal
        };

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        [MenuItem("Bikini Bottom/Build Sandy + Jellyfish Fields")]
        public static void BuildAll()
        {
            try
            {
                EditorUtility.DisplayProgressBar("Bikini Bottom", "Folder & texture", 0.05f);
                EnsureFolders();
                var tex = GenerateTextures();
                EditorUtility.DisplayProgressBar("Bikini Bottom", "Material URP", 0.2f);
                CreateMaterials(tex);
                EditorUtility.DisplayProgressBar("Bikini Bottom", "Import FBX Blender", 0.3f);
                ConfigureModels();
                EditorUtility.DisplayProgressBar("Bikini Bottom", "Prefab", 0.45f);
                var prefabs = CreatePrefabs();
                EditorUtility.DisplayProgressBar("Bikini Bottom", "Post-processing", 0.55f);
                var profiles = CreateProfiles();
                EditorUtility.DisplayProgressBar("Bikini Bottom", "Menyusun area", 0.65f);
                var area = BuildAreaPrefab(prefabs);
                EditorUtility.DisplayProgressBar("Bikini Bottom", "Scene Siang", 0.8f);
                BuildScene(area, profiles, false);
                EditorUtility.DisplayProgressBar("Bikini Bottom", "Scene Malam", 0.9f);
                BuildScene(area, profiles, true);

                EditorBuildSettings.scenes = new[]
                {
                    new EditorBuildSettingsScene(DAY_SCENE, true),
                    new EditorBuildSettingsScene(NIGHT_SCENE, true),
                };
                PlayerSettings.productName = "Bikini Bottom - Sandy & Jellyfish Fields";
                AssetDatabase.SaveAssets();
                EditorSceneManager.OpenScene(DAY_SCENE);
                Debug.Log("[Bikini Bottom] Selesai: " + DAY_SCENE + " dan " + NIGHT_SCENE);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // ------------------------------------------------------------------ folders
        static void EnsureFolders()
        {
            foreach (var f in new[] { MATS, TEX, PREFABS, SETTINGS, SCENES })
            {
                if (AssetDatabase.IsValidFolder(f)) continue;
                var parent = Path.GetDirectoryName(f).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(f));
            }
        }

        // ------------------------------------------------------------------ textures (PBR prosedural, seamless)
        class TexSet { public Texture2D sandA, sandN, woodA, woodN, rockA, rockN, grassA, grassN, roadA, roadN; }

        static TexSet GenerateTextures()
        {
            var t = new TexSet();
            const int S = 512;
            (t.sandA, t.sandN) = MakePair("T_Sand", S, 1.2f, (u, v) =>
            {
                float h = Fbm(u, v, 8, 5, 11) * 0.7f + Fbm(u, v, 64, 2, 12) * 0.3f;
                float speck = Fbm(u, v, 128, 1, 13) > 0.78f ? 0.12f : 0f;
                var c = Color.Lerp(new Color(0.80f, 0.72f, 0.52f), new Color(0.95f, 0.89f, 0.72f), h) - new Color(speck, speck, speck, 0);
                return (c, h);
            });
            (t.woodA, t.woodN) = MakePair("T_Wood", S, 2.5f, (u, v) =>
            {
                float warp = Fbm(u, v, 4, 3, 21) * 6f;
                float ring = Mathf.Sin((u * 24f + warp) * Mathf.PI * 2f) * 0.5f + 0.5f;
                float grain = Fbm(u, v, 64, 2, 22);
                float h = ring * 0.6f + grain * 0.4f;
                var c = Color.Lerp(new Color(0.55f, 0.36f, 0.20f), new Color(0.78f, 0.58f, 0.36f), h);
                return (c, h);
            });
            (t.rockA, t.rockN) = MakePair("T_Rock", S, 3f, (u, v) =>
            {
                float h = Fbm(u, v, 4, 6, 31);
                float cr = Mathf.Abs(Fbm(u, v, 16, 3, 32) - 0.5f) < 0.03f ? -0.25f : 0f;
                h = Mathf.Clamp01(h + cr);
                var c = Color.Lerp(new Color(0.38f, 0.36f, 0.34f), new Color(0.72f, 0.70f, 0.66f), h);
                return (c, h);
            });
            (t.grassA, t.grassN) = MakePair("T_Grass", S, 1.5f, (u, v) =>
            {
                float h = Fbm(u, v, 16, 4, 41) * 0.5f + Fbm(u, v, 128, 1, 42) * 0.5f;
                var c = Color.Lerp(new Color(0.55f, 0.75f, 0.45f), new Color(0.95f, 1.0f, 0.85f), h);
                return (c, h);
            });
            (t.roadA, t.roadN) = MakePair("T_Road", S, 1f, (u, v) =>
            {
                float h = Fbm(u, v, 32, 3, 51) * 0.6f + Fbm(u, v, 128, 1, 52) * 0.4f;
                var c = Color.Lerp(new Color(0.16f, 0.17f, 0.19f), new Color(0.32f, 0.33f, 0.36f), h);
                return (c, h);
            });
            return t;
        }

        delegate (Color color, float height) TexFn(float u, float v);

        static (Texture2D, Texture2D) MakePair(string name, int size, float normalStrength, TexFn fn)
        {
            string aPath = $"{TEX}/{name}_Albedo.png", nPath = $"{TEX}/{name}_Normal.png";
            if (File.Exists(aPath) && File.Exists(nPath))
                return (AssetDatabase.LoadAssetAtPath<Texture2D>(aPath), AssetDatabase.LoadAssetAtPath<Texture2D>(nPath));

            var heights = new float[size * size];
            var albedo = new Texture2D(size, size, TextureFormat.RGB24, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var (c, h) = fn((float)x / size, (float)y / size);
                    heights[y * size + x] = h;
                    albedo.SetPixel(x, y, c);
                }
            var normal = new Texture2D(size, size, TextureFormat.RGB24, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float hl = heights[y * size + (x - 1 + size) % size], hr = heights[y * size + (x + 1) % size];
                    float hd = heights[((y - 1 + size) % size) * size + x], hu = heights[((y + 1) % size) * size + x];
                    var n = new Vector3((hl - hr) * normalStrength * size / 64f, (hd - hu) * normalStrength * size / 64f, 1f).normalized;
                    normal.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f));
                }
            File.WriteAllBytes(aPath, albedo.EncodeToPNG());
            File.WriteAllBytes(nPath, normal.EncodeToPNG());
            Object.DestroyImmediate(albedo);
            Object.DestroyImmediate(normal);
            AssetDatabase.ImportAsset(aPath);
            AssetDatabase.ImportAsset(nPath);
            var ai = (TextureImporter)AssetImporter.GetAtPath(aPath);
            ai.wrapMode = TextureWrapMode.Repeat;
            ai.sRGBTexture = true;
            ai.SaveAndReimport();
            var ni = (TextureImporter)AssetImporter.GetAtPath(nPath);
            ni.textureType = TextureImporterType.NormalMap;
            ni.wrapMode = TextureWrapMode.Repeat;
            ni.SaveAndReimport();
            return (AssetDatabase.LoadAssetAtPath<Texture2D>(aPath), AssetDatabase.LoadAssetAtPath<Texture2D>(nPath));
        }

        // Value noise periodik (seamless) + fBm
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0x7fffffff) / (float)int.MaxValue;
            }
        }

        static float ValueNoise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            int X0 = ((x0 % period) + period) % period, Y0 = ((y0 % period) + period) % period;
            int X1 = (X0 + 1) % period, Y1 = (Y0 + 1) % period;
            float a = Hash(X0, Y0, seed), b = Hash(X1, Y0, seed), c = Hash(X0, Y1, seed), d = Hash(X1, Y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            int p = basePeriod;
            for (int i = 0; i < octaves; i++)
            {
                sum += ValueNoise(u, v, p, seed + i * 17) * amp;
                norm += amp;
                amp *= 0.5f;
                p *= 2;
            }
            return sum / norm;
        }

        // ------------------------------------------------------------------ materials
        static void CreateMaterials(TexSet t)
        {
            mats.Clear();
            var flower = new Color(0.45f, 0.8f, 1f);
            Mat("M_Glass", new Color(0.75f, 0.95f, 1f, 0.16f), 0f, 0.95f, transparent: true, twoSided: true);
            Mat("M_DomeMetal", new Color(0.55f, 0.6f, 0.66f), 1f, 0.7f);
            Mat("M_Metal", new Color(0.72f, 0.72f, 0.74f), 1f, 0.75f, nrm: t.rockN, tiling: new Vector2(4, 4), bump: 0.15f);
            Mat("M_Wood", new Color(0.75f, 0.6f, 0.5f), 0f, 0.2f, t.woodA, t.woodN, new Vector2(1, 3));
            Mat("M_WoodPlank", new Color(1f, 0.9f, 0.8f), 0f, 0.3f, t.woodA, t.woodN, new Vector2(2, 2));
            Mat("M_Leaves", new Color(0.32f, 0.66f, 0.26f), 0f, 0.35f, t.grassA, t.grassN, new Vector2(2, 2));
            Mat("M_Grass", new Color(0.45f, 0.78f, 0.32f), 0f, 0.15f, t.grassA, t.grassN, new Vector2(6, 6));
            Mat("M_HillGrass", new Color(0.5f, 0.85f, 0.36f), 0f, 0.15f, t.grassA, t.grassN, new Vector2(1, 1));
            Mat("M_Bulb", new Color(1f, 0.92f, 0.65f), 0f, 0.8f, emission: new Color(1f, 0.85f, 0.45f) * 4f);
            Mat("M_Red", new Color(0.85f, 0.12f, 0.1f), 0.2f, 0.55f);
            Mat("M_JellyPink", new Color(1f, 0.45f, 0.78f), 0f, 0.85f, emission: new Color(1f, 0.35f, 0.7f) * 1.5f);
            Mat("M_JellyTentacle", new Color(0.95f, 0.65f, 0.88f), 0f, 0.7f, emission: new Color(0.9f, 0.4f, 0.8f) * 0.8f);
            Mat("M_SignBoard", new Color(0.96f, 0.55f, 0.72f), 0f, 0.3f, nrm: t.woodN, tiling: new Vector2(2, 1));
            Mat("M_SignText", new Color(0.12f, 0.42f, 0.14f), 0f, 0.4f);
            Mat("M_Rock", new Color(1f, 1f, 1f), 0f, 0.15f, t.rockA, t.rockN, new Vector2(1, 1));
            Mat("M_Coral", new Color(1f, 0.46f, 0.36f), 0f, 0.3f, nrm: t.rockN, tiling: new Vector2(2, 2));
            Mat("M_CoralPurple", new Color(0.62f, 0.38f, 0.85f), 0f, 0.3f, nrm: t.rockN, tiling: new Vector2(2, 2));
            Mat("M_Seaweed", new Color(0.2f, 0.55f, 0.26f), 0f, 0.45f, twoSided: true);
            Mat("M_FlowerBlue", flower, 0f, 0.2f, emission: flower * 0.5f, twoSided: true);
            Mat("M_FlowerPink", new Color(1f, 0.55f, 0.8f), 0f, 0.2f, emission: new Color(1f, 0.55f, 0.8f) * 0.5f, twoSided: true);
            Mat("M_FlowerGreen", new Color(0.55f, 0.95f, 0.6f), 0f, 0.2f, emission: new Color(0.55f, 0.95f, 0.6f) * 0.5f, twoSided: true);
            Mat("M_FlowerPurple", new Color(0.7f, 0.55f, 1f), 0f, 0.2f, emission: new Color(0.7f, 0.55f, 1f) * 0.5f, twoSided: true);
            Mat("M_Sand", Color.white, 0f, 0.1f, t.sandA, t.sandN, new Vector2(60, 40));
            Mat("M_Road", Color.white, 0f, 0.25f, t.roadA, t.roadN, new Vector2(1, 4));
            AssetDatabase.SaveAssets();
        }

        static Material Mat(string name, Color color, float metallic, float smoothness, Texture2D albedo = null,
            Texture2D nrm = null, Vector2? tiling = null, Color? emission = null, bool transparent = false,
            bool twoSided = false, float bump = 1f)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            string path = $"{MATS}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = m == null;
            if (isNew) m = new Material(lit);
            else m.shader = lit;

            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetTexture("_BaseMap", albedo);
            m.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            if (nrm)
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", bump);
                m.EnableKeyword("_NORMALMAP");
            }
            else m.DisableKeyword("_NORMALMAP");

            if (emission.HasValue)
            {
                m.SetColor("_EmissionColor", emission.Value);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            else
            {
                m.SetColor("_EmissionColor", Color.black);
                m.DisableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
                m.SetShaderPassEnabled("DepthOnly", false);
                m.SetShaderPassEnabled("ShadowCaster", false);
            }
            if (twoSided)
            {
                m.SetFloat("_Cull", 0f);
                m.doubleSidedGI = true;
            }

            if (isNew) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            mats[name] = m;
            return m;
        }

        // ------------------------------------------------------------------ FBX import (cek scale, normal, UV, remap material)
        static void ConfigureModels()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { MODELS }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(p) as ModelImporter;
                if (imp == null) continue;
                imp.globalScale = 1f;
                imp.useFileScale = true;
                imp.importCameras = false;
                imp.importLights = false;
                imp.importAnimation = false;
                imp.animationType = ModelImporterAnimationType.None;
                imp.importNormals = ModelImporterNormals.Import;
                imp.importTangents = ModelImporterTangents.CalculateMikk;
                imp.isReadable = true;
                imp.generateSecondaryUV = true;          // UV2 untuk lightmap (baked/mixed lighting)
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                foreach (var kv in mats)
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
                imp.SaveAndReimport();
            }
        }

        static GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{MODELS}/{name}.fbx");

        // ------------------------------------------------------------------ prefabs
        class PrefabSet
        {
            public GameObject jelly, lamp, rock, coral, coralPurple, seaweed, grass, sign;
            public GameObject[] flowers;
        }

        static PrefabSet CreatePrefabs()
        {
            var s = new PrefabSet();

            s.jelly = SavePrefab("P_Jellyfish", Model("Jellyfish"), go => go.AddComponent<JellyfishFloat>());

            s.lamp = SavePrefab("P_SandyLamp", Model("SandyLamp"), go =>
            {
                var bulb = Find(go.transform, "LampBulb");
                var lgo = new GameObject("PointLight");
                lgo.transform.SetParent(go.transform, false);
                lgo.transform.position = bulb ? bulb.GetComponent<Renderer>().bounds.center - Vector3.up * 0.3f : new Vector3(0, 2.3f, 0);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.82f, 0.5f);
                l.intensity = 5f;
                l.range = 11f;
                l.shadows = LightShadows.Soft;
                l.lightmapBakeType = LightmapBakeType.Realtime; // realtime supaya bisa dinyalakan/dimatikan saat Play
                var pole = Find(go.transform, "LampPole");
                if (pole)
                {
                    var cap = pole.gameObject.AddComponent<CapsuleCollider>();
                    cap.radius = 0.15f;
                    cap.height = 3f;
                    cap.center = new Vector3(0, 1.5f, 0);
                }
            });

            s.rock = SavePrefab("P_Rock", Model("Rock"), go =>
            {
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    mf.gameObject.AddComponent<MeshCollider>().convex = true;
            });
            s.coral = SavePrefab("P_Coral", Model("Coral"), go =>
            {
                var c = go.AddComponent<CapsuleCollider>();
                c.radius = 0.25f; c.height = 2f; c.center = new Vector3(0, 1f, 0);
            });
            s.coralPurple = SavePrefab("P_CoralPurple", Model("Coral"), go =>
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mats["M_CoralPurple"];
                var c = go.AddComponent<CapsuleCollider>();
                c.radius = 0.25f; c.height = 2f; c.center = new Vector3(0, 1f, 0);
            });
            s.seaweed = SavePrefab("P_Seaweed", Model("Seaweed"), null);
            s.grass = SavePrefab("P_GrassTuft", Model("GrassTuft"), null);
            s.sign = SavePrefab("P_JellyfishSign", Model("JellyfishSign"), go =>
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = new Vector3(0, 1.6f, 0);
                box.size = new Vector3(3.6f, 3.2f, 0.4f);
                go.AddComponent<InfoSign>();
            });

            string[] fm = { "M_FlowerBlue", "M_FlowerPink", "M_FlowerGreen", "M_FlowerPurple" };
            s.flowers = new GameObject[fm.Length];
            for (int i = 0; i < fm.Length; i++)
            {
                string mname = fm[i];
                s.flowers[i] = SavePrefab("P_SkyFlower_" + mname.Substring(8), Model("SkyFlower"), go =>
                {
                    foreach (var r in go.GetComponentsInChildren<Renderer>())
                    {
                        r.sharedMaterial = mats[mname];
                        r.shadowCastingMode = ShadowCastingMode.Off;
                    }
                });
            }
            return s;
        }

        static GameObject SavePrefab(string name, GameObject model, System.Action<GameObject> setup)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = name;
            setup?.Invoke(go);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PREFABS}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ------------------------------------------------------------------ post-processing
        class Profiles { public VolumeProfile day, night, dof; }

        static Profiles CreateProfiles()
        {
            var p = new Profiles();
            p.day = Profile("PP_Day", prof =>
            {
                prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
                var ca = prof.Add<ColorAdjustments>(true);
                ca.postExposure.Override(0.25f);
                ca.contrast.Override(12f);
                ca.saturation.Override(18f);
                ca.colorFilter.Override(new Color(0.95f, 1f, 1.05f));
                ca.hueShift.Override(0f);
                var b = prof.Add<Bloom>(true);
                b.threshold.Override(1.0f);
                b.intensity.Override(0.6f);
                b.scatter.Override(0.65f);
                b.tint.Override(new Color(0.9f, 0.95f, 1f));
                var v = prof.Add<Vignette>(true);
                v.intensity.Override(0.2f);
                v.smoothness.Override(0.4f);
            });
            p.night = Profile("PP_Night", prof =>
            {
                prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
                var ca = prof.Add<ColorAdjustments>(true);
                ca.postExposure.Override(0.5f);
                ca.contrast.Override(18f);
                ca.saturation.Override(10f);
                ca.colorFilter.Override(new Color(0.85f, 0.9f, 1.1f));
                ca.hueShift.Override(0f);
                var b = prof.Add<Bloom>(true);
                b.threshold.Override(0.8f);
                b.intensity.Override(1.0f);
                b.scatter.Override(0.7f);
                b.tint.Override(new Color(1f, 0.9f, 0.8f));
                var v = prof.Add<Vignette>(true);
                v.intensity.Override(0.3f);
                v.smoothness.Override(0.45f);
            });
            p.dof = Profile("PP_DepthOfField", prof =>
            {
                var d = prof.Add<DepthOfField>(true);
                d.mode.Override(DepthOfFieldMode.Gaussian);
                d.gaussianStart.Override(10f);
                d.gaussianEnd.Override(40f);
                d.gaussianMaxRadius.Override(1.5f);
                d.highQualitySampling.Override(true);
            });
            return p;
        }

        static VolumeProfile Profile(string name, System.Action<VolumeProfile> fill)
        {
            string path = $"{SETTINGS}/{name}.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) AssetDatabase.DeleteAsset(path);
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(prof, path);
            fill(prof);
            foreach (var c in prof.components)
            {
                c.name = c.GetType().Name;
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, prof);
            }
            EditorUtility.SetDirty(prof);
            AssetDatabase.SaveAssets();
            return prof;
        }

        // ------------------------------------------------------------------ area prefab (environment)
        static GameObject BuildAreaPrefab(PrefabSet pf)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Random.InitState(1234);

            var area = new GameObject("Area_SandyJellyfishFields");

            // --- Lingkungan dasar
            var env = Child(area, "Lingkungan");
            var sand = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sand.name = "SandFloor";
            sand.transform.SetParent(env.transform);
            sand.transform.position = new Vector3(25f, 0f, -15f);
            sand.transform.localScale = new Vector3(30f, 1f, 20f);
            sand.GetComponent<Renderer>().sharedMaterial = mats["M_Sand"];
            SetLightmapScale(sand.GetComponent<Renderer>(), 0.05f);

            // --- Jalan penghubung
            var roads = Child(area, "JalanPenghubung");
            var conch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            conch.name = "Placeholder_ConchStreet (area teman - hapus saat digabung)";
            conch.transform.SetParent(roads.transform);
            conch.transform.position = new Vector3(0f, 0.03f, CONCH_Z);
            conch.transform.localScale = new Vector3(140f, 0.06f, 7f);
            conch.GetComponent<Renderer>().sharedMaterial = mats["M_Road"];
            Object.DestroyImmediate(conch.GetComponent<Collider>());
            string[] roadNames = { "Jalan_ConchSt_ke_RumahSandy", "Jalan_ConchSt_ke_JellyfishFields", "Jalan_Sandy_ke_JalanDiagonal" };
            for (int i = 0; i < ROADS.Length; i++)
            {
                Vector2 a = ROADS[i][0], b = ROADS[i][1];
                var r = GameObject.CreatePrimitive(PrimitiveType.Cube);
                r.name = roadNames[i];
                r.transform.SetParent(roads.transform);
                Vector2 mid = (a + b) / 2f, d = b - a;
                r.transform.position = new Vector3(mid.x, 0.031f + i * 0.002f, mid.y);
                r.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 0f);
                r.transform.localScale = new Vector3(6f, 0.06f, d.magnitude + 3f);
                r.GetComponent<Renderer>().sharedMaterial = mats["M_Road"];
                Object.DestroyImmediate(r.GetComponent<Collider>());
            }

            // --- Rumah Sandy
            var sandy = Child(area, "RumahSandy");
            sandy.transform.position = SANDY;
            var dome = Inst(Model("SandyDome"), sandy.transform, SANDY);
            var tree = Inst(Model("SandyTree"), sandy.transform, SANDY);
            var hatch = Find(dome.transform, "AirlockHatch");
            Vector3 doorDir = hatch.GetComponent<Renderer>().bounds.center - SANDY;
            doorDir.y = 0;
            float yaw = Vector3.SignedAngle(doorDir.normalized, Vector3.forward, Vector3.up);
            sandy.transform.rotation = Quaternion.Euler(0f, yaw, 0f);   // pintu menghadap jalan (+Z)

            AddMeshCollider(dome.transform, "DomeGlass");
            AddMeshCollider(dome.transform, "AirlockTunnel");
            AddMeshCollider(dome.transform, "DomeGround");
            var floor = Find(dome.transform, "AirlockFloor");
            if (floor) floor.gameObject.AddComponent<BoxCollider>();
            hatch.gameObject.AddComponent<BoxCollider>();
            var door = hatch.gameObject.AddComponent<DoorToggle>();
            SetRef(door, "domeCenter", sandy.transform);

            var trunk = Find(tree.transform, "TreeTrunk");
            var cap = trunk.gameObject.AddComponent<CapsuleCollider>();
            cap.radius = 0.9f; cap.height = 6f; cap.center = new Vector3(0f, 3f, 0f);

            var lampL = Inst(pf.lamp, sandy.transform, SANDY + new Vector3(-4.5f, 0.1f, 4f));
            var lampR = Inst(pf.lamp, sandy.transform, SANDY + new Vector3(4.5f, 0.1f, 4f));
            lampL.name = "LampuSandy_Kiri";
            lampR.name = "LampuSandy_Kanan";

            var sw = Inst(Model("SandySwitch"), sandy.transform, SANDY + new Vector3(2.6f, 0.1f, 7.0f));
            sw.name = "SakelarLampuSandy";
            var swBox = sw.AddComponent<BoxCollider>();
            swBox.center = new Vector3(0f, 1.1f, 0f);
            swBox.size = new Vector3(0.6f, 0.9f, 0.5f);
            var ls = sw.AddComponent<LightSwitch>();
            SetArray(ls, "lights", new Object[] { lampL.GetComponentInChildren<Light>(), lampR.GetComponentInChildren<Light>() });
            SetArray(ls, "bulbRenderers", new Object[] { Find(lampL.transform, "LampBulb").GetComponent<Renderer>(), Find(lampR.transform, "LampBulb").GetComponent<Renderer>() });
            SetRef(ls, "lever", Find(sw.transform, "SwitchLever"));

            // --- Jellyfish Fields
            var jf = Child(area, "JellyfishFields");
            var hill = Inst(Model("JellyfishHill"), jf.transform, HILL);
            foreach (var mf in hill.GetComponentsInChildren<MeshFilter>())
            {
                mf.gameObject.AddComponent<MeshCollider>();
                SetLightmapScale(mf.GetComponent<Renderer>(), 0.3f);
            }
            var sign = Inst(pf.sign, jf.transform, new Vector3(46f, 0f, -7f));
            sign.transform.rotation = Quaternion.Euler(0f, -40f, 0f);
            Physics.SyncTransforms();

            var jellies = Child(jf, "UburUbur");
            for (int i = 0; i < 12; i++)
            {
                var p = new Vector3(Random.Range(52f, 105f), 0f, Random.Range(-30f, 8f));
                p.y = GroundY(p) + Random.Range(1.8f, 5f);
                var j = Inst(pf.jelly, jellies.transform, p);
                j.transform.localScale = Vector3.one * Random.Range(0.8f, 1.4f);
                j.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            }
            var tufts = Child(jf, "Rumput");
            for (int i = 0; i < 60; i++)
            {
                var p = new Vector3(Random.Range(48f, 110f), 0f, Random.Range(-34f, 10f));
                p.y = GroundY(p) - 0.05f;
                var g = Inst(pf.grass, tufts.transform, p);
                g.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                g.transform.localScale = Vector3.one * Random.Range(1.2f, 2.2f);
            }
            var nightLights = Child(jf, "LampuMalam_UburUbur");
            foreach (var lp in new[] { new Vector3(70f, 0f, -6f), new Vector3(90f, 0f, -16f), new Vector3(60f, 0f, -20f) })
            {
                var go = new GameObject("PinkGlow");
                go.transform.SetParent(nightLights.transform);
                go.transform.position = new Vector3(lp.x, GroundY(lp) + 4f, lp.z);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.45f, 0.8f);
                l.intensity = 6f;
                l.range = 16f;
                l.lightmapBakeType = LightmapBakeType.Realtime;
            }
            nightLights.SetActive(false);

            // --- Dekorasi bawah laut (karang, rumput laut, batu)
            var deco = Child(area, "DekorasiBawahLaut");
            Scatter(deco, "Karang", new[] { pf.coral, pf.coralPurple }, 22, 0.8f, 1.8f, false);
            Scatter(deco, "RumputLaut", new[] { pf.seaweed }, 30, 0.8f, 1.6f, false);
            Scatter(deco, "Batu", new[] { pf.rock }, 18, 0.6f, 2.2f, true);
            Scatter(deco, "RumputPasir", new[] { pf.grass }, 50, 1f, 2f, true);

            // --- Latar bunga khas Bikini Bottom
            var flowers = Child(area, "LatarBungaBikiniBottom");
            var center = new Vector3(25f, 0f, -15f);
            for (int i = 0; i < 18; i++)
            {
                float ang = i / 18f * Mathf.PI * 2f + Random.Range(-0.1f, 0.1f);
                float rad = Random.Range(130f, 165f);
                var p = center + new Vector3(Mathf.Cos(ang) * rad, Random.Range(25f, 70f), Mathf.Sin(ang) * rad);
                var f = Inst(pf.flowers[i % pf.flowers.Length], flowers.transform, p);
                f.transform.LookAt(new Vector3(center.x, p.y * 0.6f, center.z));
                f.transform.Rotate(0f, 0f, Random.Range(0f, 72f), Space.Self);
                f.transform.localScale = Vector3.one * Random.Range(6f, 13f);
            }

            // --- Static flags untuk baked/mixed lighting
            foreach (var t in new[] { env, roads, sandy, jf, deco })
                SetStaticRecursive(t);
            GameObjectUtility.SetStaticEditorFlags(hatch.gameObject, 0);
            GameObjectUtility.SetStaticEditorFlags(Find(sw.transform, "SwitchLever").gameObject, 0);
            foreach (Transform j in jellies.transform) SetStaticRecursive(j.gameObject, false);

            var prefab = PrefabUtility.SaveAsPrefabAsset(area, $"{PREFABS}/Area_SandyJellyfishFields.prefab");
            Object.DestroyImmediate(area);
            return prefab;
        }

        static void Scatter(GameObject parent, string name, GameObject[] prefabs, int count, float minScale, float maxScale, bool allowHill)
        {
            var group = Child(parent, name);
            int placed = 0, guard = 0;
            while (placed < count && guard++ < count * 60)
            {
                var p = new Vector3(Random.Range(-70f, 120f), 0f, Random.Range(-60f, 30f));
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(SANDY.x, SANDY.z)) < 14f) continue;
                if (p.z > CONCH_Z - 8f) continue;
                if (NearRoad(new Vector2(p.x, p.z), 5f)) continue;
                bool onHill = p.x > HILL.x - 36f && p.x < HILL.x + 36f && p.z > HILL.z - 26f && p.z < HILL.z + 26f;
                if (onHill && !allowHill) continue;
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(46f, -7f)) < 4f) continue;
                p.y = GroundY(p) - 0.05f;
                var go = Inst(prefabs[placed % prefabs.Length], group.transform, p);
                go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                go.transform.localScale = Vector3.one * Random.Range(minScale, maxScale);
                placed++;
            }
        }

        static bool NearRoad(Vector2 p, float dist)
        {
            foreach (var r in ROADS)
            {
                Vector2 a = r[0], b = r[1], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                if (Vector2.Distance(p, a + ab * t) < dist) return true;
            }
            return false;
        }

        static float GroundY(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, 100f, p.z), Vector3.down, out var hit, 200f))
                return hit.point.y;
            return 0f;
        }

        // ------------------------------------------------------------------ scenes
        static void BuildScene(GameObject areaPrefab, Profiles profiles, bool night)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;

            var area = (GameObject)PrefabUtility.InstantiatePrefab(areaPrefab);
            var lightSwitch = area.GetComponentInChildren<LightSwitch>(true);
            var nightLights = Find(area.transform, "LampuMalam_UburUbur").gameObject;

            // --- Lighting
            var lighting = new GameObject("_Lighting");
            var sunGo = new GameObject("Sun (Directional Light)");
            sunGo.transform.SetParent(lighting.transform);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.lightmapBakeType = LightmapBakeType.Mixed;

            var dayVol = MakeVolume(lighting, "Global Volume - Siang", profiles.day, 0f);
            var nightVol = MakeVolume(lighting, "Global Volume - Malam", profiles.night, 0f);
            var dofVol = MakeVolume(lighting, "Volume - Depth of Field (tombol F)", profiles.dof, 1f);
            dofVol.gameObject.SetActive(false);

            // --- Player
            var player = new GameObject("Player");
            player.transform.position = new Vector3(SANDY.x, 0.15f, CONCH_Z - 2f);
            player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.4f;
            cc.slopeLimit = 50f;
            var camGo = new GameObject("PlayerCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var cam = SetupCamera(camGo);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<PlayerInteractor>();
            var fpc = player.AddComponent<FirstPersonController>();
            SetRef(fpc, "cameraPivot", camGo.transform);

            // --- Kamera shot (komposisi + perbandingan post-processing ON/OFF)
            var shots = new GameObject("_KameraShot");
            var shotCams = new List<Camera>
            {
                ShotCam(shots, "Shot_RumahSandy", new Vector3(-6f, 5f, 28f), SANDY + new Vector3(0f, 4f, 0f)),
                ShotCam(shots, "Shot_DalamKubah", SANDY + new Vector3(5f, 1.7f, 6f), SANDY + new Vector3(0f, 3f, -1f)),
                ShotCam(shots, "Shot_JellyfishFields", new Vector3(40f, 7f, 10f), HILL + new Vector3(-5f, 4f, 2f)),
                ShotCam(shots, "Shot_Overview", new Vector3(20f, 55f, 75f), new Vector3(25f, 0f, -5f)),
            };

            // --- Manager
            var mgr = new GameObject("_Managers");
            var dn = mgr.AddComponent<DayNightController>();
            SetEnum(dn, "startMode", night ? 1 : 0);
            SetRef(dn, "sun", sun);
            SetRef(dn, "dayVolume", dayVol);
            SetRef(dn, "nightVolume", nightVol);
            var allCams = new List<Object> { cam };
            allCams.AddRange(shotCams);
            SetArray(dn, "cameras", allCams.ToArray());
            SetRef(dn, "sandyLights", lightSwitch);
            SetRef(dn, "nightOnlyLights", nightLights);
            SetPreset(dn, "day", new Color(0.75f, 0.9f, 1f), 1.4f, new Vector3(55f, -30f, 0f),
                new Color(0.55f, 0.8f, 1f), new Color(0.35f, 0.6f, 0.75f), new Color(0.6f, 0.55f, 0.42f),
                new Color(0.35f, 0.65f, 0.85f), 0.008f, new Color(0.3f, 0.62f, 0.86f), false, false);
            SetPreset(dn, "night", new Color(0.35f, 0.45f, 0.85f), 0.2f, new Vector3(65f, 40f, 0f),
                new Color(0.08f, 0.12f, 0.25f), new Color(0.05f, 0.08f, 0.15f), new Color(0.04f, 0.04f, 0.05f),
                new Color(0.03f, 0.06f, 0.15f), 0.012f, new Color(0.02f, 0.05f, 0.14f), true, true);

            var vc = mgr.AddComponent<ViewControls>();
            SetRef(vc, "playerCamera", cam);
            SetArray(vc, "shotCameras", shotCams.ToArray());
            SetRef(vc, "depthOfFieldVolume", dofVol.gameObject);

            var exp = mgr.AddComponent<InspectorExperiment>();
            SetRef(exp, "sandyLights", lightSwitch);
            SetArray(exp, "volumes", new Object[] { dayVol, nightVol });
            mgr.AddComponent<ControlsHUD>();

            // Lampu Sandy: mati saat siang, menyala saat malam (prefab override per scene)
            var lsSo = new SerializedObject(lightSwitch);
            lsSo.FindProperty("isOn").boolValue = night;
            lsSo.ApplyModifiedPropertiesWithoutUndo();
            foreach (var l in lightSwitch.Lights) if (l) l.enabled = night;
            nightLights.SetActive(night);
            dn.Apply(night ? DayNightController.Mode.Night : DayNightController.Mode.Day, false);

            // --- Lighting settings untuk percobaan baked / mixed
            var ls = new LightingSettings
            {
                name = night ? "LS_Night" : "LS_Day",
                bakedGI = true,
                realtimeGI = false,
                mixedBakeMode = MixedLightingMode.Shadowmask,
                lightmapper = LightingSettings.Lightmapper.ProgressiveGPU,
                lightmapResolution = 6f,
                lightmapPadding = 2,
                lightmapMaxSize = 1024,
                autoGenerate = false,
            };
            string lsPath = $"{SETTINGS}/{ls.name}.lighting";
            AssetDatabase.DeleteAsset(lsPath);
            AssetDatabase.CreateAsset(ls, lsPath);
            Lightmapping.lightingSettings = ls;

            EditorSceneManager.SaveScene(scene, night ? NIGHT_SCENE : DAY_SCENE);
        }

        static Volume MakeVolume(GameObject parent, string name, VolumeProfile profile, float priority)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = priority;
            v.sharedProfile = profile;
            return v;
        }

        static Camera SetupCamera(GameObject go)
        {
            var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 450f;
            cam.fieldOfView = 65f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.renderShadows = true;
            return cam;
        }

        static Camera ShotCam(GameObject parent, string name, Vector3 pos, Vector3 target)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform);
            go.transform.position = pos;
            go.transform.LookAt(target);
            var cam = SetupCamera(go);
            cam.enabled = false;
            return cam;
        }

        // ------------------------------------------------------------------ util
        static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        static GameObject Inst(GameObject prefab, Transform parent, Vector3 worldPos)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.position = worldPos;
            return go;
        }

        static Transform Find(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var r = Find(c, name);
                if (r) return r;
            }
            return null;
        }

        static void AddMeshCollider(Transform root, string name)
        {
            var t = Find(root, name);
            if (t) t.gameObject.AddComponent<MeshCollider>();
        }

        static void SetLightmapScale(Renderer r, float scale)
        {
            var so = new SerializedObject(r);
            var p = so.FindProperty("m_ScaleInLightmap");
            if (p != null) { p.floatValue = scale; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        static void SetStaticRecursive(GameObject go, bool isStatic = true)
        {
            var flags = isStatic
                ? StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic |
                  StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic
                : 0;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
        }

        static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetEnum(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).enumValueIndex = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetPreset(Object target, string field, Color sunColor, float sunIntensity, Vector3 sunEuler,
            Color sky, Color equator, Color ground, Color fog, float fogDensity, Color bg, bool lamps, bool nightLights)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            p.FindPropertyRelative("sunColor").colorValue = sunColor;
            p.FindPropertyRelative("sunIntensity").floatValue = sunIntensity;
            p.FindPropertyRelative("sunEuler").vector3Value = sunEuler;
            p.FindPropertyRelative("ambientSky").colorValue = sky;
            p.FindPropertyRelative("ambientEquator").colorValue = equator;
            p.FindPropertyRelative("ambientGround").colorValue = ground;
            p.FindPropertyRelative("fogColor").colorValue = fog;
            p.FindPropertyRelative("fogDensity").floatValue = fogDensity;
            p.FindPropertyRelative("backgroundColor").colorValue = bg;
            p.FindPropertyRelative("sandyLampsOn").boolValue = lamps;
            p.FindPropertyRelative("nightLightsOn").boolValue = nightLights;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    /// <summary>Menjalankan builder otomatis sekali saat project pertama kali dibuka.</summary>
    [InitializeOnLoad]
    static class SandyAreaAutoBuild
    {
        static SandyAreaAutoBuild()
        {
            if (File.Exists(SandyAreaBuilder.DAY_SCENE)) return;
            EditorApplication.delayCall += TryBuild;
        }

        static void TryBuild()
        {
            if (File.Exists(SandyAreaBuilder.DAY_SCENE)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += TryBuild;
                return;
            }
            SandyAreaBuilder.BuildAll();
        }
    }
}
