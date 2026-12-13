using System.IO;
using Unity.Profiling;
using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Pengukur performa untuk poin Optimasi & Evaluasi.
    ///  F1 = tampilkan/sembunyikan panel FPS
    ///  B  = benchmark 10 detik (rata-rata FPS, frame time, frame terburuk) -> Console + file CSV
    /// Statistik rendering (batches, SetPass, segitiga, shadow casters) dibaca lewat ProfilerRecorder
    /// (counter yang sama dengan jendela Stats/Profiler), juga berjalan di build.
    /// </summary>
    public class PerformanceHUD : MonoBehaviour
    {
        [SerializeField] private bool visible = true;
        [SerializeField] private int targetFps = 60;
        [SerializeField] private float benchmarkSeconds = 10f;

        public static string LastBenchmark { get; private set; } = "belum ada (tekan B)";

        private float acc, windowWorst, fps, ms, worstMs;
        private int frames;
        private bool benchRunning;
        private float benchTime, benchWorst;
        private int benchFrames;
        private long benchBatches, benchSetPass, benchTris;
        private ProfilerRecorder recBatches, recSetPass, recTris, recShadow;

        private void OnEnable()
        {
            recBatches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            recSetPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            recTris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            recShadow = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
        }

        private void OnDisable()
        {
            recBatches.Dispose(); recSetPass.Dispose(); recTris.Dispose(); recShadow.Dispose();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            acc += dt;
            frames++;
            windowWorst = Mathf.Max(windowWorst, dt);
            if (acc >= 0.5f)
            {
                fps = frames / acc;
                ms = 1000f * acc / frames;
                worstMs = windowWorst * 1000f;
                acc = 0f; frames = 0; windowWorst = 0f;
            }

            if (InputCompat.KeyDown(KeyCode.F1)) visible = !visible;
            if (InputCompat.KeyDown(KeyCode.B) && !benchRunning)
            {
                benchRunning = true;
                benchTime = 0f; benchFrames = 0; benchWorst = 0f;
                benchBatches = benchSetPass = benchTris = 0;
                LastBenchmark = "mengukur...";
            }
            if (benchRunning) Bench(dt);
        }

        private void Bench(float dt)
        {
            benchTime += dt;
            benchFrames++;
            benchWorst = Mathf.Max(benchWorst, dt);
            benchBatches += recBatches.LastValue;
            benchSetPass += recSetPass.LastValue;
            benchTris += recTris.LastValue;
            if (benchTime < benchmarkSeconds) return;
            benchRunning = false;
            float avgFps = benchFrames / benchTime;
            float avgMs = 1000f * benchTime / benchFrames;
            long n = Mathf.Max(1, benchFrames);
            string mode = OptimizationToggle.Optimized ? "SESUDAH optimasi" : "SEBELUM optimasi";
            LastBenchmark = $"{mode}: {avgFps:F1} FPS, {avgMs:F2} ms, terburuk {benchWorst * 1000f:F1} ms";
            string line = $"{System.DateTime.Now:yyyy-MM-dd HH:mm:ss};{mode};{ViewControls.ActiveCamera};{Screen.width}x{Screen.height};" +
                          $"{DayNightController.Current};{avgFps:F1};{avgMs:F2};{benchWorst * 1000f:F1};" +
                          $"{benchBatches / n};{benchSetPass / n};{benchTris / n}";
            Debug.Log("[Benchmark] " + LastBenchmark + $" | batches {benchBatches / n}, SetPass {benchSetPass / n}, tris {benchTris / n}");
            try
            {
                string path = Path.Combine(Application.persistentDataPath, "benchmark_treedome.csv");
                if (!File.Exists(path))
                    File.WriteAllText(path, "waktu;kondisi;kamera;resolusi;suasana;fps;frame_ms;terburuk_ms;batches;setpass;segitiga\n");
                File.AppendAllText(path, line + "\n");
                Debug.Log("[Benchmark] disimpan ke " + path);
            }
            catch (IOException e) { Debug.LogWarning("[Benchmark] gagal menyimpan CSV: " + e.Message); }
        }

        private void OnGUI()
        {
            if (!visible) return;
            var r = new Rect(Screen.width - 330, 12, 318, 190);
            GUI.Box(r, GUIContent.none, HudStyle.Panel);
            var col = fps >= targetFps ? "#9CFF9C" : fps >= targetFps * 0.5f ? "#FFE27A" : "#FF8A8A";
            string stats = $"Batches <b>{recBatches.LastValue}</b>   SetPass <b>{recSetPass.LastValue}</b>\n" +
                           $"Segitiga <b>{recTris.LastValue / 1000f:F0}k</b>   Shadow casters <b>{recShadow.LastValue}</b>\n";
            string txt = $"<color={col}><b>{fps:F0} FPS</b></color>   {ms:F2} ms   (terburuk {worstMs:F1} ms)\n" +
                         $"Target: {targetFps} FPS ({1000f / targetFps:F1} ms)   {Screen.width}x{Screen.height}\n" +
                         stats +
                         $"Optimasi: <b>{(OptimizationToggle.Optimized ? "ON" : "OFF")}</b>  [O]\n" +
                         $"Benchmark [B]: {LastBenchmark}\n[F1] sembunyikan";
            GUI.Label(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height - 10), txt, HudStyle.Body);
        }
    }
}
