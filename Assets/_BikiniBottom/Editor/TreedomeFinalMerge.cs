using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace BikiniBottom.EditorTools
{
    /// <summary>
    /// Menggabungkan Treedome_Demo (skala manusia) ke dunia teman (SampleScene, ±8x skala manusia).
    /// Hasil: Assets/Scenes/BikiniBottom_Final.unity. SampleScene dan Treedome_Demo asli tidak diubah.
    ///  - lingkungan (skybox, matahari + DayNightController teman tombol T, Global Volume, latar "bunga Laut") milik teman;
    ///  - Treedome + Jellyfish Fields + dekorasi diskalakan 8x dan diletakkan di area terrain yang kosong & datar;
    ///  - lampu (range x8, intensitas x64), kamera, partikel, player, dan jarak interaksi ikut diskalakan;
    ///  - TerrainData teman DISALIN lalu diratakan di bawah kubah (aset terrain asli tidak berubah).
    /// Menu: Bikini Bottom > Gabungkan Treedome ke Scene Final
    /// </summary>
    public static class TreedomeFinalMerge
    {
        public const string FRIEND = "Assets/Scenes/SampleScene.unity";
        public const string DEMO = "Assets/_BikiniBottom/Scenes/Treedome_Demo.unity";
        public const string OUT = "Assets/Scenes/BikiniBottom_Final.unity";
        const string GEN = "Assets/_BikiniBottom/Generated_Final";
        const float S = 8f;
        const float DEMO_GROUND = -1.3f;
        const bool BAKE_INTERIOR = false;
        const bool MODIFY_TERRAIN = false;  // pasir/terrain teman dipakai apa adanya (tidak disalin/diratakan)   // bake lightmap dimatikan atas permintaan: semua lampu realtime
        const float JELLY_SCALE = 1.6f;     // Jellyfish Fields diperluas
        const float JELLY_GAP = 14f;        // jarak tepi bukit ke tepi kubah (m, skala demo)
        public static readonly string LOGDIR = "C:/FP_BikiniBottom/_logs/final_merge";

        static readonly HashSet<string> scaleFloats = new HashSet<string>
        {
            "moveSpeed", "jumpHeight", "gravity", "eyeHeight", "cameraDrop", "alertDistance", "fleeAmount",
            "bobAmplitude", "driftRadius", "autoHideDistance", "burstDistance", "interactDistance",
            "maxDistance", "clipOffset", "shadowDistanceOptimized", "shadowDistanceBaseline",
        };
        static readonly HashSet<string> worldPoints = new HashSet<string> { "headPoint", "faceTarget", "seats", "spawn", "trunkCenter", "doorCenter", "airlockCenter" };
        static readonly HashSet<string> worldDirs = new HashSet<string> { "footDir", "axis", "doorOutward" };

        static Transform root;          // demo-space -> dunia final
        static string log = "";

        static void L(string s) { log += s + "\n"; Debug.Log("[FinalMerge] " + s); }

        [MenuItem("Bikini Bottom/Gabungkan Treedome ke Scene Final")]
        public static void Menu() => BuildFinal("");

        // ------------------------------------------------------------------ build
        public static void BuildFinal(string args)
        {
            log = "";
            if (!File.Exists(FRIEND) || !File.Exists(DEMO)) { Debug.LogError("[FinalMerge] SampleScene / Treedome_Demo tidak ditemukan."); return; }
            if (!AssetDatabase.IsValidFolder(GEN)) AssetDatabase.CreateFolder("Assets/_BikiniBottom", "Generated_Final");
            Directory.CreateDirectory(LOGDIR);
            try
            {
                EditorUtility.DisplayProgressBar("Gabung Treedome", "Salin scene teman", 0.1f);
                AssetDatabase.DeleteAsset(OUT);
                AssetDatabase.DeleteAsset("Assets/Scenes/BikiniBottom_Final");   // data bake lama (lightmap, LightingData)
                var friend = EditorSceneManager.OpenScene(FRIEND, OpenSceneMode.Single);
                EditorSceneManager.SaveScene(friend, OUT, true);
                var scene = EditorSceneManager.OpenScene(OUT, OpenSceneMode.Single);
                var env = Env.Capture();   // langit, fog, ambient milik teman

                // --- data dunia teman
                var terrains = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None).Where(t => t.isActiveAndEnabled).ToArray();
                var friendDN = Object.FindFirstObjectByType<global::DayNightController>();
                var friendVol = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.isGlobal);
                var mainCam = GameObject.Find("Main Camera");
                var obstacles = new List<(string name, Bounds b, bool road)>();
                var occ = new Occ(); var roadOcc = new Occ();
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (r is ParticleSystemRenderer) continue;
                    var top = r.transform.root.name;
                    if (top.StartsWith("bunga Laut") || top.StartsWith("Terrain")) continue;
                    var b = r.bounds;
                    if (b.size.x > 1500f || b.size.z > 1500f) continue;
                    bool road = top.StartsWith("Spline");
                    obstacles.Add((top, b, road));
                    occ.AddRenderer(r);
                    if (road) roadOcc.AddRenderer(r);
                }
                L($"Terrain: {string.Join(", ", terrains.Select(t => $"{t.name} pos {t.transform.position} size {t.terrainData.size}"))}");
                L($"Obstacle: {obstacles.Count} renderer; DayNight teman: {(friendDN ? friendDN.name : "-")}; Volume: {(friendVol ? friendVol.name : "-")}");
                foreach (var g in obstacles.GroupBy(o => o.name))
                {
                    var b = g.First().b; foreach (var o in g) b.Encapsulate(o.b);
                    L($"   {g.Key}: center {b.center:F0} size {b.size:F0}");
                }

                // --- buka Treedome_Demo
                EditorUtility.DisplayProgressBar("Gabung Treedome", "Buka Treedome_Demo", 0.25f);
                var demo = EditorSceneManager.OpenScene(DEMO, OpenSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                var roots = demo.GetRootGameObjects();
                var refs = roots.Select(g => g.GetComponentInChildren<TreedomeRefs>(true)).FirstOrDefault(x => x);
                if (!refs) throw new System.Exception("TreedomeRefs tidak ada di Treedome_Demo");
                Vector3 trunk = refs.trunkCenter;
                var domeB = BoundsOf(refs.gameObject, b => b.center.y > -10f);
                float domeR = Mathf.Max(domeB.extents.x, domeB.extents.z);
                var jellyGo = roots.FirstOrDefault(g => g.name.StartsWith("JellyfishFields"));
                Bounds jellyB = jellyGo ? BoundsOf(jellyGo, b => b.size.x < 200f) : new Bounds(trunk, Vector3.zero);
                float jellyR = jellyGo ? Mathf.Max(jellyB.extents.x, jellyB.extents.z) : 0f;
                L($"Demo: pohon {trunk:F1}, kubah {domeB.center:F1} r={domeR:F1}, jellyfish {jellyB.center:F1} r={jellyR:F1}");

                // --- cari lokasi
                EditorUtility.DisplayProgressBar("Gabung Treedome", "Cari lokasi kosong", 0.35f);
                float Rd = (domeR + 2f) * S;
                Vector2 domeOff = Flat2(domeB.center - trunk) * S;
                // Jellyfish Fields diperbesar & dijauhkan dari kubah (arah tetap seperti di demo)
                Vector3 jellyOld = new Vector3(jellyB.center.x, DEMO_GROUND, jellyB.center.z);
                Vector2 jdir = Flat2(jellyB.center - trunk).normalized;
                float jellyDist = domeR + JELLY_GAP + jellyR * JELLY_SCALE;
                Vector3 jellyNew = new Vector3(trunk.x + jdir.x * jellyDist, DEMO_GROUND, trunk.z + jdir.y * jellyDist);
                Vector2 jellyOff = jdir * jellyDist * S;
                float Rj = jellyR * JELLY_SCALE * S;
                Vector2 airDir = Flat2(refs.airlockCenter - trunk).normalized;
                Vector2 site; float yaw;
                var a = (args ?? "").Split(new[] { ' ', ',', ';', '\n', '\r', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
                if (a.Length >= 3 && float.TryParse(a[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ax)
                    && float.TryParse(a[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var az)
                    && float.TryParse(a[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ay))
                { site = new Vector2(ax, az); yaw = ay; L($"Lokasi manual: {site} yaw {yaw}"); }
                else
                {
                    if (a.Length >= 2 && float.TryParse(a[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sx)
                        && float.TryParse(a[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sz))
                    { site = new Vector2(sx, sz); yaw = 0f; }
                    else FindSite(terrains, occ, roadOcc, domeOff, Rd, jellyOff, Rj, airDir, out site, out yaw);
                    // pintu airlock menghadap tepat ke titik jalan raya terdekat
                    if (roadOcc.Any)
                    {
                        roadOcc.Nearest(site, out var nearRoad);
                        var toRoad = (nearRoad - site).normalized;
                        float bestA = 999f;
                        for (float y = 0f; y < 360f; y += 1f)
                        {
                            float ang = Vector2.Angle(Rot2(airDir, y), toRoad);
                            if (ang < bestA) { bestA = ang; yaw = y; }
                        }
                        L($"Pintu airlock dihadapkan ke jalan terdekat {nearRoad}: yaw {yaw}");
                    }
                }
                // Jellyfish Fields diputar mengelilingi pohon ke sisi yang kosong (tidak menutup jalan)
                float jellyDelta = 0f;
                if (Rj > 0f)
                {
                    float bestS = float.MaxValue;
                    for (float d = 0f; d < 360f; d += 15f)
                    {
                        var jc = site + Rot2(jellyOff, yaw + d);
                        float sc = occ.Count(jc, Rj + 20f) * 60f + Mathf.Min(d, 360f - d) * 0.5f;
                        if (!OnTerrain(terrains, jc) || Ring(jc, Rj).Any(q => !OnTerrain(terrains, q))) sc += 3000f;
                        if (sc < bestS) { bestS = sc; jellyDelta = d; }
                    }
                    L($"Jellyfish Fields diputar {jellyDelta} derajat mengelilingi pohon (skor {bestS:F0})");
                }

                var rot = Quaternion.Euler(0f, yaw, 0f);
                Vector2 domeW = site + Rot2(domeOff, yaw);
                Vector2 jellyW = site + Rot2(jellyOff, yaw + jellyDelta);
                float H = AvgHeight(terrains, domeW, Rd);
                L($"Lokasi: pohon di {site}, yaw {yaw}, tinggi tanah {H:F1}, kubah r={Rd:F0}, jellyfish {jellyW} r={Rj:F0}");

                // --- terrain: salin data lalu ratakan
                EditorUtility.DisplayProgressBar("Gabung Treedome", "Ratakan terrain (salinan)", 0.45f);
                if (MODIFY_TERRAIN)
                {
                    CopyTerrainData(terrains);
                    FlattenDisk(terrains, domeW, Rd, 40f, H);
                    if (jellyGo) FlattenDisk(terrains, jellyW, Rj * 0.95f, 40f, H);
                    ClearTerrainFoliage(terrains, domeW, Rd + 10f);
                }
                else
                {
                    // terrain asli: kubah duduk di titik terendah lingkarnya (tidak melayang), bukit Jellyfish ikut tanahnya
                    H = HeightAt(terrains, domeW);
                    foreach (var q in Ring(domeW, Rd)) H = Mathf.Min(H, HeightAt(terrains, q));
                }

                // --- akar Treedome
                var rootGo = new GameObject("Treedome_Sandy (Treedome_Demo x8)");
                root = rootGo.transform;
                Vector3 t3 = rot * (trunk * S);
                root.SetPositionAndRotation(new Vector3(site.x - t3.x, H - DEMO_GROUND * S, site.y - t3.z), rot);
                root.localScale = Vector3.one * S;

                EditorUtility.DisplayProgressBar("Gabung Treedome", "Pindahkan objek", 0.55f);
                var lightingGo = new GameObject("_Lighting_Treedome");
                GameObject player = null, managers = null;
                foreach (var g in roots)
                {
                    switch (g.name)
                    {
                        case "DasarLaut_Kerikil": continue;                   // diganti terrain teman
                        case "_Lighting":
                            foreach (var probe in g.GetComponentsInChildren<ReflectionProbe>(true))
                            {
                                var p = Map(probe.transform.position);
                                probe.transform.SetParent(null, true);
                                SceneManager.MoveGameObjectToScene(probe.gameObject, scene);
                                probe.transform.SetParent(lightingGo.transform, false);
                                probe.transform.position = p;
                                probe.size *= S;
                                probe.center *= S;
                                probe.nearClipPlane *= S;
                                probe.farClipPlane = Mathf.Max(probe.farClipPlane * S, 2000f);
                            }
                            foreach (var v in g.GetComponentsInChildren<Volume>(true))
                                if (v.name.Contains("Depth"))
                                {
                                    v.transform.SetParent(null, true);
                                    SceneManager.MoveGameObjectToScene(v.gameObject, scene);
                                    v.transform.SetParent(lightingGo.transform, false);
                                    v.sharedProfile = ScaledDof(v.sharedProfile);
                                }
                            continue;                                          // matahari & volume siang/malam demo dibuang
                        case "Player": player = g; break;
                        case "_Managers": managers = g; break;
                    }
                    SceneManager.MoveGameObjectToScene(g, scene);
                    if (g == player || g == managers) continue;
                    g.transform.SetParent(root, false);
                }

                if (jellyGo)
                    foreach (Transform c in root)
                        if (c.name.Contains("Jellyfish"))
                        {
                            c.localPosition = jellyNew + (c.localPosition - jellyOld) * JELLY_SCALE;
                            c.localScale *= JELLY_SCALE;
                        }
                if (jellyGo)
                {
                    var shots = root.Find("_KameraShot");
                    if (shots) foreach (Transform c in shots)
                        if (c.name.Contains("Jelly")) c.localPosition = jellyNew + (c.localPosition - jellyOld) * JELLY_SCALE;
                }
                if (jellyDelta != 0f)
                {
                    var pivot = Map(trunk);
                    foreach (Transform c in root)
                        if (c.name.Contains("Jellyfish")) c.RotateAround(pivot, Vector3.up, jellyDelta);
                    var shots = root.Find("_KameraShot");
                    if (shots) foreach (Transform c in shots) if (c.name.Contains("Jelly")) c.RotateAround(pivot, Vector3.up, jellyDelta);
                }
                if (jellyGo && !MODIFY_TERRAIN)
                {
                    // bukit Jellyfish duduk di titik terendah tanah aslinya
                    float hj = HeightAt(terrains, jellyW);
                    foreach (var q in Ring(jellyW, Rj * 0.8f)) hj = Mathf.Min(hj, HeightAt(terrains, q));
                    var up = Vector3.up * (hj - H);
                    foreach (Transform c in root) if (c.name.Contains("Jellyfish")) c.position += up;
                    var shots = root.Find("_KameraShot");
                    if (shots) foreach (Transform c in shots) if (c.name.Contains("Jelly")) c.position += up;
                }

                // --- player (skala 1, parameter x8)
                if (player)
                {
                    var cc = player.GetComponent<CharacterController>();
                    Vector3 outward = (refs.airlockCenter - trunk); outward.y = 0f; outward.Normalize();
                    Vector3 spawnDemo = refs.airlockCenter + outward * 7f;
                    Vector3 sp = Map(new Vector3(spawnDemo.x, DEMO_GROUND, spawnDemo.z));
                    sp.y = HeightAt(terrains, new Vector2(sp.x, sp.z)) + 0.5f;
                    player.transform.position = sp;
                    var look = Map(trunk) - sp; look.y = 0f;
                    player.transform.rotation = Quaternion.LookRotation(look);
                    if (cc)
                    {
                        cc.height *= S; cc.radius *= S; cc.center *= S; cc.stepOffset *= S; cc.skinWidth *= S;
                        cc.minMoveDistance *= S;
                    }
                    foreach (Transform c in player.transform) c.localPosition *= S;
                }

                // --- perbaikan skala untuk semua objek pindahan
                EditorUtility.DisplayProgressBar("Gabung Treedome", "Skala lampu, kamera, script", 0.7f);
                var moved = new List<GameObject> { rootGo, lightingGo };
                if (player) moved.Add(player);
                if (managers) moved.Add(managers);
                var matCache = new Dictionary<Material, Material>();
                sandMats.Clear();
                int nLights = 0, nCams = 0, nPs = 0, nFields = 0;
                foreach (var go in moved)
                {
                    foreach (var l in go.GetComponentsInChildren<Light>(true))
                    {
                        if (l.type == LightType.Directional) { l.enabled = false; continue; }
                        l.range *= S;
                        l.intensity *= S * S;
                        l.shadowNearPlane = Mathf.Min(l.shadowNearPlane * S, 9f);
                        if (l.lightmapBakeType == LightmapBakeType.Baked && !InInterior(l.transform)) l.lightmapBakeType = LightmapBakeType.Realtime;
                        nLights++;
                    }
                    foreach (var c in go.GetComponentsInChildren<Camera>(true))
                    {
                        c.nearClipPlane *= S;
                        c.farClipPlane = Mathf.Max(c.farClipPlane * S, 6000f);
                        c.clearFlags = CameraClearFlags.Skybox;
                        if (c.name.StartsWith("KameraPortal_RumahPohon") || c.name.StartsWith("KameraPortal_JendelaLuar"))
                        {   // celah di luar ruangan tampil gelap kayu, bukan langit biru teman
                            c.clearFlags = CameraClearFlags.SolidColor;
                            c.backgroundColor = new Color(0.07f, 0.045f, 0.03f);
                        }
                        nCams++;
                    }
                    foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        if (go == rootGo) { var m = ps.main; m.scalingMode = ParticleSystemScalingMode.Hierarchy; }
                        nPs++;
                    }
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        var f = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                        if (!InInterior(r.transform))   // interior rumah pohon tetap Contribute GI -> lightmap baked
                            GameObjectUtility.SetStaticEditorFlags(r.gameObject, f & ~StaticEditorFlags.ContributeGI);
                        var ms = r.sharedMaterials;
                        bool ch = false;
                        for (int i = 0; i < ms.Length; i++) { var nm = FixMat(ms[i], matCache); if (nm != ms[i]) { ms[i] = nm; ch = true; } }
                        if (ch) r.sharedMaterials = ms;
                    }
                    foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (!mb || mb.GetType().Namespace != "BikiniBottom") continue;
                        nFields += ScaleFields(mb, matCache);
                    }
                }
                FitSandTiling(rootGo.transform);
                L($"Diskalakan: {nLights} lampu, {nCams} kamera, {nPs} partikel, {nFields} field script, {matCache.Count(kv => kv.Key != kv.Value)} material");

                // --- dekorasi luar: ikut permukaan terrain, buang yang menabrak objek teman
                int removed = 0;
                foreach (var name in new[] { "DekorasiLuar" })
                {
                    var deco = root.Find(name);
                    if (!deco) continue;
                    foreach (Transform c in deco.Cast<Transform>().ToArray())
                    {
                        var p = c.position;
                        var p2 = new Vector2(p.x, p.z);
                        var cb = BoundsOf(c.gameObject, _ => true);
                        float rr = Mathf.Max(cb.extents.x, cb.extents.z);
                        if (!OnTerrain(terrains, p2) || occ.Hits(p2, rr + 4f) || (jellyGo && Vector2.Distance(p2, jellyW) < Rj + rr))
                        { Object.DestroyImmediate(c.gameObject); removed++; continue; }
                        p.y = HeightAt(terrains, p2) - 0.05f * S;
                        c.position = p;
                    }
                }
                L($"Dekorasi dibuang (menabrak objek teman / di luar terrain): {removed}");

                // --- manager: lingkungan milik teman
                if (managers)
                {
                    var dn = managers.GetComponent<DayNightController>();
                    if (dn)
                    {
                        var so = new SerializedObject(dn);
                        so.FindProperty("followSceneEnvironment").boolValue = friendDN;
                        so.FindProperty("sceneDayNight").objectReferenceValue = friendDN;
                        so.FindProperty("sun").objectReferenceValue = null;
                        so.FindProperty("dayVolume").objectReferenceValue = null;
                        so.FindProperty("nightVolume").objectReferenceValue = null;
                        so.FindProperty("cameras").arraySize = 0;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    var exp = managers.GetComponent<InspectorExperiment>();
                    if (exp)
                    {
                        var so = new SerializedObject(exp);
                        var vols = so.FindProperty("volumes");
                        if (vols != null) { vols.arraySize = friendVol ? 1 : 0; if (friendVol) vols.GetArrayElementAtIndex(0).objectReferenceValue = friendVol; }
                        var mul = so.FindProperty("intensityMultiplier");
                        if (mul != null) mul.floatValue = S * S;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    var hud = managers.GetComponent<ControlsHUD>();
                    if (hud)
                    {
                        var so = new SerializedObject(hud);
                        so.FindProperty("title").stringValue = "Bikini Bottom + Treedome Sandy";
                        var ctl = so.FindProperty("controls");
                        ctl.stringValue = ctl.stringValue.Replace("<b>N</b> Siang / Malam", "<b>T</b>/<b>N</b> Siang / Malam");
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    // panel teks disembunyikan agar fokus ke objek 3D (H = panel kontrol, F1 = panel FPS)
                    foreach (var mb in managers.GetComponents<MonoBehaviour>())
                        if (mb is ControlsHUD || mb is PerformanceHUD)
                        {
                            var so = new SerializedObject(mb);
                            so.FindProperty("visible").boolValue = false;
                            so.ApplyModifiedPropertiesWithoutUndo();
                        }
                }

                // kamera teman dimatikan: player Treedome jadi kamera utama
                if (mainCam && player) { mainCam.SetActive(false); L("Main Camera teman (CameraWASD) dinonaktifkan; player Treedome dipakai."); }

                EditorSceneManager.CloseScene(demo, true);
                SceneManager.SetActiveScene(scene);
                env.Restore();             // DayNightController Treedome sempat menimpa fog/ambient saat demo dibuka
                L($"Lingkungan teman dipulihkan: fog {RenderSettings.fog}, ambient {RenderSettings.ambientMode}, skybox {(RenderSettings.skybox ? RenderSettings.skybox.name : "-")}");
                // Global Volume teman: salinan profil + Color Adjustments (aset teman tidak diubah)
                if (friendVol) friendVol.sharedProfile = GlobalProfile(friendVol.sharedProfile);
                // hanya interior rumah pohon yang di-bake: objek lain & terrain tidak Contribute GI
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (!InInterior(r.transform))
                    {
                        var f = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                        if ((f & StaticEditorFlags.ContributeGI) != 0) GameObjectUtility.SetStaticEditorFlags(r.gameObject, f & ~StaticEditorFlags.ContributeGI);
                    }
                foreach (var t in terrains)
                {
                    var f = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, f & ~StaticEditorFlags.ContributeGI);
                }
                var ls = new LightingSettings
                {
                    name = "LS_Final", bakedGI = BAKE_INTERIOR, realtimeGI = false,
                    mixedBakeMode = MixedLightingMode.Shadowmask,
                    lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
                    lightmapResolution = 12f / S, lightmapPadding = 2, lightmapMaxSize = 1024,
                    directionalityMode = LightmapsMode.NonDirectional,
                };
                string lsPath = GEN + "/LS_Final.lighting";
                AssetDatabase.DeleteAsset(lsPath);
                AssetDatabase.CreateAsset(ls, lsPath);
                Lightmapping.lightingSettings = ls;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                bakeAfter = BAKE_INTERIOR;

                var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
                list.RemoveAll(s => s.path == OUT);
                list.Insert(0, new EditorBuildSettingsScene(OUT, true));
                EditorBuildSettings.scenes = list.ToArray();
                AssetDatabase.SaveAssets();
                L("Selesai: " + OUT);
            }
            catch (System.Exception e)
            {
                L("GAGAL: " + e);
                Debug.LogException(e);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                File.WriteAllText(LOGDIR + "/merge_report.txt", log);
            }
            if (bakeAfter && !Application.isBatchMode)
            {
                bakeAfter = false;
                Lightmapping.bakeCompleted -= OnBaked;
                Lightmapping.bakeCompleted += OnBaked;
                if (!Lightmapping.BakeAsync()) Debug.LogWarning("[FinalMerge] Bake tidak bisa dimulai.");
                else Debug.Log("[FinalMerge] Bake lightmap interior dimulai (ProgressiveCPU)...");
            }
        }

        [MenuItem("Bikini Bottom/Bake Lightmap Interior (Scene Final)")]
        public static void Bake()
        {
            if (EditorSceneManager.GetActiveScene().path != OUT) EditorSceneManager.OpenScene(OUT, OpenSceneMode.Single);
            Lightmapping.bakeCompleted -= OnBaked;
            Lightmapping.bakeCompleted += OnBaked;
            Debug.Log(Lightmapping.BakeAsync() ? "[FinalMerge] Bake lightmap interior dimulai (ProgressiveCPU)..." : "[FinalMerge] Bake tidak bisa dimulai.");
        }

        static bool bakeAfter;
        static void OnBaked()
        {
            Lightmapping.bakeCompleted -= OnBaked;
            var sc = EditorSceneManager.GetActiveScene();
            if (sc.path == OUT) EditorSceneManager.SaveScene(sc);
            Debug.Log("[FinalMerge] Bake lightmap interior selesai, scene disimpan.");
        }

        static bool InInterior(Transform t)
        {
            if (!BAKE_INTERIOR) return false;
            for (; t; t = t.parent) if (t.name == "RumahPohon_Interior") return true;
            return false;
        }

        static VolumeProfile GlobalProfile(VolumeProfile src)
        {
            if (!src) return src;
            string p = $"{GEN}/PP_Final_Global.asset";
            AssetDatabase.DeleteAsset(p);
            var dst = Object.Instantiate(src);
            AssetDatabase.CreateAsset(dst, p);
            for (int i = 0; i < dst.components.Count; i++)
            {
                var c = Object.Instantiate(dst.components[i]);
                c.name = dst.components[i].name;
                dst.components[i] = c;
                AssetDatabase.AddObjectToAsset(c, dst);
            }
            if (!dst.TryGet(out ColorAdjustments ca))
            {
                ca = dst.Add<ColorAdjustments>(true);
                ca.name = "ColorAdjustments";
                AssetDatabase.AddObjectToAsset(ca, dst);
            }
            ca.postExposure.Override(0.15f);
            ca.contrast.Override(10f);
            ca.saturation.Override(12f);
            ca.colorFilter.Override(Color.white);
            EditorUtility.SetDirty(dst);
            L("Global Volume: profil teman disalin ke " + p + " + Color Adjustments (exposure 0.15, kontras 10, saturasi 12)");
            return dst;
        }

        // ------------------------------------------------------------------ lokasi
        static void FindSite(Terrain[] terrains, Occ occ, Occ roads, Vector2 domeOff, float Rd,
            Vector2 jellyOff, float Rj, Vector2 airDir, out Vector2 best, out float bestYaw)
        {
            var cands = new List<(Vector2 p, float score)>();
            foreach (var t in terrains)
            {
                var tp = t.transform.position; var sz = t.terrainData.size;
                for (float x = tp.x + Rd + 10f; x < tp.x + sz.x - Rd - 10f; x += 16f)
                    for (float z = tp.z + Rd + 10f; z < tp.z + sz.z - Rd - 10f; z += 16f)
                    {
                        var c = new Vector2(x, z);
                        if (occ.Hits(c + domeOff, Rd + 40f)) continue;
                        float lo = float.MaxValue, hi = float.MinValue;
                        foreach (var q in Ring(c, Rd))
                        {
                            if (!OnTerrain(terrains, q)) { lo = -1e9f; break; }
                            float h = HeightAt(terrains, q); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h);
                        }
                        if (lo < -1e8f) continue;
                        float rd = roads.Nearest(c, out _);
                        float score = (hi - lo) * 3f + Mathf.Max(0f, rd - Rd - 40f) * 0.6f;
                        cands.Add((c, score));
                    }
            }
            best = Vector2.zero; bestYaw = 0f;
            if (cands.Count == 0) { L("PERINGATAN: tidak ada lokasi kosong, pakai (400, 450)."); best = new Vector2(400f, 450f); return; }
            float bestScore = float.MaxValue;
            foreach (var (p, s0) in cands.OrderBy(c => c.score).Take(40))
            {
                var dome = p + domeOff;
                for (float yaw = 0f; yaw < 360f; yaw += 15f)
                {
                    var jc = p + Rot2(jellyOff, yaw);
                    float s = s0;
                    if (Rj > 0f)
                    {
                        if (!OnTerrain(terrains, jc) || Ring(jc, Rj).Any(q => !OnTerrain(terrains, q))) s += 3000f;
                        s += occ.Count(jc, Rj + 20f) * 60f;
                    }
                    // airlock sebaiknya menghadap jalan terdekat
                    if (roads.Any)
                    {
                        roads.Nearest(p, out var near);
                        var toRoad = (near - p).normalized;
                        s += Vector2.Angle(Rot2(airDir, yaw), toRoad) * 0.4f;
                    }
                    if (s < bestScore) { bestScore = s; best = p; bestYaw = yaw; }
                }
            }
            L($"Kandidat lokasi: {cands.Count}, terbaik {best} yaw {bestYaw} skor {bestScore:F0}");
        }

        // ------------------------------------------------------------------ terrain
        static Terrain TerrainAt(Terrain[] ts, Vector2 p)
        {
            foreach (var t in ts)
            {
                var tp = t.transform.position; var sz = t.terrainData.size;
                if (p.x >= tp.x && p.x <= tp.x + sz.x && p.y >= tp.z && p.y <= tp.z + sz.z) return t;
            }
            return null;
        }
        static bool OnTerrain(Terrain[] ts, Vector2 p) => TerrainAt(ts, p) != null;
        static float HeightAt(Terrain[] ts, Vector2 p)
        {
            var t = TerrainAt(ts, p);
            return t ? t.SampleHeight(new Vector3(p.x, 0f, p.y)) + t.transform.position.y : 0f;
        }
        static float AvgHeight(Terrain[] ts, Vector2 c, float r)
        {
            float sum = HeightAt(ts, c); int n = 1;
            foreach (var q in Ring(c, r * 0.5f)) { sum += HeightAt(ts, q); n++; }
            foreach (var q in Ring(c, r)) { sum += HeightAt(ts, q); n++; }
            return sum / n;
        }
        static IEnumerable<Vector2> Ring(Vector2 c, float r)
        {
            for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; yield return c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
        }

        static void CopyTerrainData(Terrain[] ts)
        {
            foreach (var t in ts)
            {
                var src = AssetDatabase.GetAssetPath(t.terrainData);
                if (src.StartsWith(GEN)) continue;
                string dst = $"{GEN}/TerrainData_Final_{t.name.Replace('(', '_').Replace(')', '_').Replace(',', '_').Replace(' ', '_')}.asset";
                AssetDatabase.DeleteAsset(dst);
                if (!AssetDatabase.CopyAsset(src, dst)) { L("Gagal salin " + src); continue; }
                var td = AssetDatabase.LoadAssetAtPath<TerrainData>(dst);
                t.terrainData = td;
                var col = t.GetComponent<TerrainCollider>();
                if (col) col.terrainData = td;
                L($"TerrainData {src} disalin ke {dst}");
            }
        }

        static void FlattenDisk(Terrain[] ts, Vector2 c, float r, float falloff, float H)
        {
            foreach (var t in ts)
            {
                var td = t.terrainData; var tp = t.transform.position; var sz = td.size;
                int res = td.heightmapResolution;
                float cell = sz.x / (res - 1);
                int x0 = Mathf.Clamp(Mathf.FloorToInt((c.x - r - falloff - tp.x) / cell), 0, res - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((c.x + r + falloff - tp.x) / cell), 0, res - 1);
                int z0 = Mathf.Clamp(Mathf.FloorToInt((c.y - r - falloff - tp.z) / (sz.z / (res - 1))), 0, res - 1);
                int z1 = Mathf.Clamp(Mathf.CeilToInt((c.y + r + falloff - tp.z) / (sz.z / (res - 1))), 0, res - 1);
                if (x1 <= x0 || z1 <= z0) continue;
                int w = x1 - x0 + 1, h = z1 - z0 + 1;
                var hs = td.GetHeights(x0, z0, w, h);
                float target = Mathf.Clamp01((H - tp.y) / sz.y);
                for (int j = 0; j < h; j++)
                    for (int i = 0; i < w; i++)
                    {
                        float wx = tp.x + (x0 + i) * cell, wz = tp.z + (z0 + j) * (sz.z / (res - 1));
                        float d = Vector2.Distance(new Vector2(wx, wz), c);
                        if (d > r + falloff) continue;
                        float k = d <= r ? 1f : Mathf.SmoothStep(1f, 0f, (d - r) / falloff);
                        hs[j, i] = Mathf.Lerp(hs[j, i], target, k);
                    }
                td.SetHeights(x0, z0, hs);
                EditorUtility.SetDirty(td);
            }
        }

        static void ClearTerrainFoliage(Terrain[] ts, Vector2 c, float r)
        {
            foreach (var t in ts)
            {
                var td = t.terrainData; var tp = t.transform.position; var sz = td.size;
                var trees = td.treeInstances;
                var keep = trees.Where(ti => Vector2.Distance(new Vector2(tp.x + ti.position.x * sz.x, tp.z + ti.position.z * sz.z), c) > r).ToArray();
                if (keep.Length != trees.Length) { td.treeInstances = keep; L($"{trees.Length - keep.Length} pohon terrain di bawah kubah dihapus ({t.name})"); }
                int dr = td.detailResolution;
                if (dr <= 0) continue;
                for (int layer = 0; layer < td.detailPrototypes.Length; layer++)
                {
                    var d = td.GetDetailLayer(0, 0, dr, dr, layer);
                    bool ch = false;
                    for (int j = 0; j < dr; j++)
                        for (int i = 0; i < dr; i++)
                        {
                            if (d[j, i] == 0) continue;
                            var wp = new Vector2(tp.x + (i + 0.5f) / dr * sz.x, tp.z + (j + 0.5f) / dr * sz.z);
                            if (Vector2.Distance(wp, c) < r) { d[j, i] = 0; ch = true; }
                        }
                    if (ch) td.SetDetailLayer(0, 0, layer, d);
                }
            }
        }

        // ------------------------------------------------------------------ skala
        static Vector3 Map(Vector3 demoWorld) => root.TransformPoint(demoWorld);

        static int ScaleFields(MonoBehaviour mb, Dictionary<Material, Material> cache)
        {
            var so = new SerializedObject(mb);
            var it = so.GetIterator();
            int n = 0;
            bool enter = true;
            while (it.Next(enter))
            {
                enter = it.propertyType == SerializedPropertyType.Generic && !it.isArray;
                string nm = it.name;
                if (it.propertyType == SerializedPropertyType.Float && scaleFloats.Contains(nm)) { it.floatValue *= S; n++; }
                else if (it.propertyType == SerializedPropertyType.Vector3 && worldPoints.Contains(nm)) { it.vector3Value = Map(it.vector3Value); n++; }
                else if (it.propertyType == SerializedPropertyType.Vector3 && worldDirs.Contains(nm)) { it.vector3Value = root.rotation * it.vector3Value; n++; }
                else if (it.isArray && it.arrayElementType == "Vector3" && worldPoints.Contains(nm))
                {
                    for (int i = 0; i < it.arraySize; i++) { var e = it.GetArrayElementAtIndex(i); e.vector3Value = Map(e.vector3Value); }
                    n++;
                }
                else if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue is Material m)
                {
                    var nmat = FixMat(m, cache);
                    if (nmat != m) { it.objectReferenceValue = nmat; n++; }
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return n;
        }

        static readonly List<Material> sandMats = new List<Material>();
        static bool IsTreedomeSand(Material m)
        {
            if (m.name == "M_Sand" || m.name == "TD_LantaiTanah") return true;
            var t = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            return t && t.name == "T_Sand_Albedo" && !m.name.StartsWith("TD_RI_");
        }

        /// <summary>Tiling pasir disamakan dengan terrain teman: 1 ulangan tekstur = TileSize NewLayer (400 unit dunia).</summary>
        static void FitSandTiling(Transform root)
        {
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/Texture/NewLayer.terrainlayer");
            float tile = layer ? layer.tileSize.x : 400f;
            foreach (var mat in sandMats)
            {
                float best = 0f; Vector2 til = Vector2.one;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r.sharedMaterials.Contains(mat)) continue;
                    var mf = r.GetComponent<MeshFilter>();
                    if (!mf || !mf.sharedMesh) continue;
                    var uv = mf.sharedMesh.uv;
                    if (uv == null || uv.Length == 0) continue;
                    Vector2 mn = uv[0], mx = uv[0];
                    foreach (var u in uv) { mn = Vector2.Min(mn, u); mx = Vector2.Max(mx, u); }
                    var sz = r.bounds.size; float world = Mathf.Max(sz.x, sz.z);
                    float uvr = Mathf.Max(mx.x - mn.x, mx.y - mn.y);
                    if (world <= best || uvr <= 1e-4f) continue;
                    best = world;
                    float k = world / (uvr * tile);
                    til = new Vector2(k, k);
                }
                if (best <= 0f) continue;
                if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", til);
                if (mat.HasProperty("_MainTex")) mat.SetTextureScale("_MainTex", til);
                EditorUtility.SetDirty(mat);
                L($"Pasir teman dipakai di {mat.name}: tiling {til.x:0.###} (objek {best:0} unit)");
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Material rumput yang bergantung satuan dunia (radius sibak, skala angin) diganti versi skala dunia teman.</summary>
        static Material FixMat(Material m, Dictionary<Material, Material> cache)
        {
            if (!m) return m;
            if (cache.TryGetValue(m, out var r)) return r;
            r = m;
            if (m.name == "M_JF_GrassBlade_Treedome")
            {
                var big = AssetDatabase.LoadAssetAtPath<Material>("Assets/_BikiniBottom/Materials/JellyfishFields/M_JF_GrassBlade.mat");
                if (big) r = big;
            }
            else if (IsTreedomeSand(m))
            {
                // pasir Treedome -> pasir teman (tekstur & nilai PBR dari NewLayer.terrainlayer teman)
                var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/Texture/NewLayer.terrainlayer");
                string p = $"{GEN}/{m.name}_PasirTeman.mat";
                AssetDatabase.DeleteAsset(p);
                r = new Material(m) { name = m.name + "_PasirTeman" };
                var dif = layer ? layer.diffuseTexture : AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Texture/sand_diffuse.png");
                var nrm = layer ? layer.normalMapTexture : AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Texture/sand_normal.png");
                foreach (var t in new[] { "_BaseMap", "_MainTex" }) if (r.HasProperty(t)) r.SetTexture(t, dif);
                if (r.HasProperty("_BaseColor")) r.SetColor("_BaseColor", Color.white);
                if (r.HasProperty("_Color")) r.SetColor("_Color", Color.white);
                if (r.HasProperty("_BumpMap")) { r.SetTexture("_BumpMap", nrm); r.EnableKeyword("_NORMALMAP"); }
                if (r.HasProperty("_BumpScale")) r.SetFloat("_BumpScale", layer ? layer.normalScale : 1f);
                if (r.HasProperty("_Metallic")) r.SetFloat("_Metallic", layer ? layer.metallic : 0.146f);
                if (r.HasProperty("_Smoothness")) r.SetFloat("_Smoothness", layer ? layer.smoothness : 0.145f);
                if (r.HasProperty("_MetallicGlossMap")) { r.SetTexture("_MetallicGlossMap", null); r.DisableKeyword("_METALLICSPECGLOSSMAP"); }
                if (r.HasProperty("_OcclusionMap")) r.SetTexture("_OcclusionMap", null);
                AssetDatabase.CreateAsset(r, p);
                sandMats.Add(r);
            }
            else if (m.HasProperty("_PushRadius") || m.HasProperty("_WindScale"))
            {
                string p = $"{GEN}/{m.name}_Final.mat";
                AssetDatabase.DeleteAsset(p);
                r = new Material(m) { name = m.name + "_Final" };
                if (r.HasProperty("_PushRadius")) r.SetFloat("_PushRadius", m.GetFloat("_PushRadius") * S);
                if (r.HasProperty("_WindScale")) r.SetFloat("_WindScale", m.GetFloat("_WindScale") / S);
                AssetDatabase.CreateAsset(r, p);
            }
            cache[m] = r;
            return r;
        }

        static VolumeProfile ScaledDof(VolumeProfile src)
        {
            if (!src) return src;
            string p = $"{GEN}/PP_Final_DoF.asset";
            AssetDatabase.DeleteAsset(p);
            var dst = Object.Instantiate(src);
            AssetDatabase.CreateAsset(dst, p);
            for (int i = 0; i < dst.components.Count; i++)
            {
                var c = Object.Instantiate(dst.components[i]);
                c.name = dst.components[i].name;
                dst.components[i] = c;
                AssetDatabase.AddObjectToAsset(c, dst);
                if (c is DepthOfField d)
                {
                    d.gaussianStart.value *= S; d.gaussianEnd.value *= S; d.gaussianMaxRadius.value *= 1f;
                    d.focusDistance.value *= S;
                }
            }
            EditorUtility.SetDirty(dst);
            return dst;
        }

        // ------------------------------------------------------------------ util
        static Bounds BoundsOf(GameObject go, System.Func<Bounds, bool> pick)
        {
            bool has = false; var b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (!pick(r.bounds)) continue;
                if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }
        static Vector2 Flat2(Vector3 v) => new Vector2(v.x, v.z);
        static Vector2 Rot2(Vector2 v, float yawDeg)
        {
            var r = Quaternion.Euler(0f, yawDeg, 0f) * new Vector3(v.x, 0f, v.y);
            return new Vector2(r.x, r.z);
        }
        static float DistRect(Bounds b, Vector2 p)
        {
            float dx = Mathf.Max(b.min.x - p.x, 0f, p.x - b.max.x);
            float dz = Mathf.Max(b.min.z - p.y, 0f, p.y - b.max.z);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
        static bool RectCircle(Bounds b, Vector2 c, float r) => DistRect(b, c) < r;
    }

    /// <summary>Salinan RenderSettings (langit/fog/ambient) scene teman.</summary>
    class Env
    {
        bool fog; FogMode fogMode; Color fogColor; float fogDensity, fogStart, fogEnd;
        AmbientMode ambientMode; Color sky, equator, ground, ambientLight; float ambientIntensity, reflectionIntensity;
        Material skybox; Light sun; SphericalHarmonicsL2 probe;
        public static Env Capture() => new Env
        {
            fog = RenderSettings.fog, fogMode = RenderSettings.fogMode, fogColor = RenderSettings.fogColor,
            fogDensity = RenderSettings.fogDensity, fogStart = RenderSettings.fogStartDistance, fogEnd = RenderSettings.fogEndDistance,
            ambientMode = RenderSettings.ambientMode, sky = RenderSettings.ambientSkyColor, equator = RenderSettings.ambientEquatorColor,
            ground = RenderSettings.ambientGroundColor, ambientLight = RenderSettings.ambientLight,
            ambientIntensity = RenderSettings.ambientIntensity, reflectionIntensity = RenderSettings.reflectionIntensity,
            skybox = RenderSettings.skybox, sun = RenderSettings.sun, probe = RenderSettings.ambientProbe,
        };
        public void Restore()
        {
            RenderSettings.fog = fog; RenderSettings.fogMode = fogMode; RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity; RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.ambientMode = ambientMode; RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground; RenderSettings.ambientLight = ambientLight;
            RenderSettings.ambientIntensity = ambientIntensity; RenderSettings.reflectionIntensity = reflectionIntensity;
            RenderSettings.skybox = skybox; RenderSettings.sun = sun; RenderSettings.ambientProbe = probe;
            DynamicGI.UpdateEnvironment();
        }
    }

    /// <summary>Grid okupansi 2D (sel 8 m) dari vertex mesh objek teman: jalan spline melengkung tidak memblok seluruh AABB-nya.</summary>
    class Occ
    {
        const float C = 8f;
        readonly HashSet<long> cells = new HashSet<long>();
        readonly List<Vector2> pts = new List<Vector2>();
        static long K(int x, int z) => ((long)x << 32) ^ (uint)z;
        public bool Any => cells.Count > 0;
        void Mark(float x, float z)
        {
            int ix = Mathf.FloorToInt(x / C), iz = Mathf.FloorToInt(z / C);
            if (cells.Add(K(ix, iz))) pts.Add(new Vector2((ix + 0.5f) * C, (iz + 0.5f) * C));
        }
        public void AddRenderer(Renderer r)
        {
            var b = r.bounds;
            var mf = r.GetComponent<MeshFilter>();
            var mesh = mf ? mf.sharedMesh : null;
            if (b.size.x < 40f && b.size.z < 40f || mesh == null)
            {
                for (float x = b.min.x; x <= b.max.x + C; x += C)
                    for (float z = b.min.z; z <= b.max.z + C; z += C) Mark(Mathf.Min(x, b.max.x), Mathf.Min(z, b.max.z));
                return;
            }
            var m = r.transform.localToWorldMatrix;
            var v = mesh.vertices;
            var tri = mesh.triangles;
            for (int i = 0; i < tri.Length; i += 3)
            {
                var a = m.MultiplyPoint3x4(v[tri[i]]); var bb = m.MultiplyPoint3x4(v[tri[i + 1]]); var c = m.MultiplyPoint3x4(v[tri[i + 2]]);
                float len = Mathf.Max(Vector3.Distance(a, bb), Vector3.Distance(a, c));
                int n = Mathf.Clamp(Mathf.CeilToInt(len / (C * 0.5f)), 1, 64);
                for (int u = 0; u <= n; u++)
                    for (int w = 0; w <= n - u; w++)
                    {
                        var p = a + (bb - a) * ((float)u / n) + (c - a) * ((float)w / n);
                        Mark(p.x, p.z);
                    }
            }
        }
        public int Count(Vector2 c, float r)
        {
            int n = 0;
            int x0 = Mathf.FloorToInt((c.x - r) / C), x1 = Mathf.FloorToInt((c.x + r) / C);
            int z0 = Mathf.FloorToInt((c.y - r) / C), z1 = Mathf.FloorToInt((c.y + r) / C);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                    if (cells.Contains(K(x, z)) && Vector2.Distance(new Vector2((x + 0.5f) * C, (z + 0.5f) * C), c) < r) n++;
            return n;
        }
        public bool Hits(Vector2 c, float r) => Count(c, r) > 0;
        public float Nearest(Vector2 c, out Vector2 at)
        {
            float best = float.MaxValue; at = c;
            foreach (var p in pts) { float d = (p - c).sqrMagnitude; if (d < best) { best = d; at = p; } }
            return pts.Count > 0 ? Mathf.Sqrt(best) : 0f;
        }
    }

    // ------------------------------------------------------------------ pemicu dari luar Unity
    [InitializeOnLoad]
    static class TreedomeFinalMergeTriggers
    {
        const string MERGE = "Temp/merge_final.trigger";     // isi opsional: "x z yaw"
        const string SHOTS = "Temp/final_shots.trigger";
        const string PLAY = "Temp/final_play.trigger";       // isi "stay" = tetap Play setelah capture
        static double next, playStart = -1;
        static bool stayInPlay;

        static TreedomeFinalMergeTriggers()
        {
            if (Application.isBatchMode) return;
            EditorApplication.update += Watch;
            if (!File.Exists(TreedomeFinalMerge.OUT)) EditorApplication.delayCall += AutoBuild;
        }

        static void AutoBuild()
        {
            if (File.Exists(TreedomeFinalMerge.OUT)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += AutoBuild; return; }
            TreedomeFinalMerge.BuildFinal("");
        }

        static void Watch()
        {
            if (playStart > 0 && EditorApplication.isPlaying && EditorApplication.timeSinceStartup - playStart > 6.0)
            {
                playStart = -1;
                var cam = Camera.main;
                Debug.Log($"[FinalMerge] Play OK. Kamera {(cam ? cam.name : "-")} di {(cam ? cam.transform.position.ToString("F0") : "-")}");
                if (!stayInPlay) EditorApplication.isPlaying = false;
            }
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlaying && File.Exists("Temp/final_time.trigger"))
            {
                bool night = File.ReadAllText("Temp/final_time.trigger").Contains("malam"); File.Delete("Temp/final_time.trigger");
                var dn = Object.FindAnyObjectByType<global::DayNightController>();
                if (dn) dn.isNight = night;
                Debug.Log("[FinalMerge] Waktu diganti ke " + (night ? "malam" : "siang"));
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(MERGE))
            {
                var args = File.ReadAllText(MERGE); File.Delete(MERGE);
                TreedomeFinalMerge.BuildFinal(args);
            }
            if (File.Exists(SHOTS)) { File.Delete(SHOTS); Shots(); }
            if (File.Exists("Temp/final_bake.trigger")) { File.Delete("Temp/final_bake.trigger"); TreedomeFinalMerge.Bake(); }
            if (File.Exists(PLAY))
            {
                stayInPlay = File.ReadAllText(PLAY).Contains("stay"); File.Delete(PLAY);
                if (EditorSceneManager.GetActiveScene().path != TreedomeFinalMerge.OUT)
                    EditorSceneManager.OpenScene(TreedomeFinalMerge.OUT, OpenSceneMode.Single);
                playStart = EditorApplication.timeSinceStartup;
                EditorApplication.isPlaying = true;
            }
        }

        [MenuItem("Bikini Bottom/Capture Scene Final")]
        public static void Shots()
        {
            if (EditorSceneManager.GetActiveScene().path != TreedomeFinalMerge.OUT)
                EditorSceneManager.OpenScene(TreedomeFinalMerge.OUT, OpenSceneMode.Single);
            var refs = Object.FindFirstObjectByType<TreedomeRefs>();
            if (!refs) { Debug.LogError("[FinalMerge] TreedomeRefs tidak ada di scene final"); return; }
            var c = refs.trunkCenter;
            var tmp = new List<GameObject>();
            Camera Make(string n, Vector3 pos, Vector3 look, float fov = 60f)
            {
                var g = new GameObject(n) { hideFlags = HideFlags.DontSave };
                tmp.Add(g);
                g.transform.position = pos; g.transform.LookAt(look);
                var cam = g.AddComponent<Camera>();
                cam.fieldOfView = fov; cam.nearClipPlane = 1f; cam.farClipPlane = 8000f;
                cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                cam.enabled = false;
                return cam;
            }
            Render(Make("top", c + new Vector3(0f, 900f, -1f), c, 60f), "overview_top");
            Render(Make("obl1", c + new Vector3(-380f, 180f, -380f), c + Vector3.up * 40f), "overview_sw");
            Render(Make("obl2", c + new Vector3(420f, 160f, 300f), c + Vector3.up * 40f), "overview_ne");
            var town = new Vector3(600f, 0f, 500f);
            Render(Make("town", town + new Vector3(0f, 260f, -600f), town), "overview_town");
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (cam.gameObject.hideFlags == HideFlags.None && (cam.name == "PlayerCamera" || cam.name.StartsWith("Shot_")))
                    Render(cam, "cam_" + cam.name);
            foreach (var g in tmp) Object.DestroyImmediate(g);
            Debug.Log("[FinalMerge] Capture selesai di " + TreedomeFinalMerge.LOGDIR);
        }

        static void Render(Camera cam, string file)
        {
            if (!cam) return;
            Directory.CreateDirectory(TreedomeFinalMerge.LOGDIR);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var old = cam.targetTexture; bool en = cam.enabled;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = old;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes($"{TreedomeFinalMerge.LOGDIR}/{file}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release(); Object.DestroyImmediate(rt);
        }
    }
}
