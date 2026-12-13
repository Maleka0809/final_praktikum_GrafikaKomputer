using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BikiniBottom
{
    /// <summary>
    /// Tombol O = bandingkan SEBELUM vs SESUDAH optimasi pada posisi kamera yang sama.
    /// Optimasi yang bisa diganti saat Play:
    ///  1. LOD pohon aktif (lodBias normal) vs selalu LOD0 (lodBias sangat besar)
    ///  2. Culling interior rumah pohon: ruangan hanya aktif saat player di dalam
    ///  3. Shadow: jarak bayangan & jumlah cascade dikurangi, bayangan lampu kecil dimatikan
    ///  4. SRP Batcher: draw call dengan shader sama digabung (SetPass calls turun)
    /// Optimasi permanen (dilakukan saat build aset): kompresi texture + mipmap + batas ukuran,
    /// static batching, material dipakai ulang, kompresi mesh.
    /// Semua nilai asli dikembalikan saat keluar Play (aset URP/material tidak ikut berubah).
    /// </summary>
    public class OptimizationToggle : MonoBehaviour
    {
        [SerializeField] private bool optimized = true;
        [SerializeField] private GameObject interiorRoot;
        [SerializeField] private Light[] minorShadowLights;
        [SerializeField] private float shadowDistanceOptimized = 40f;
        [SerializeField] private float shadowDistanceBaseline = 100f;
        [SerializeField] private int cascadesOptimized = 2;
        [SerializeField] private int cascadesBaseline = 4;

        public static bool Optimized { get; private set; } = true;
        public static bool PlayerInside { get; set; }

        private UniversalRenderPipelineAsset urp;
        private float origShadowDistance, origLodBias;
        private int origCascades;
        private LightShadows[] origShadows;
        private bool origSrpBatcher;

        private void Start()
        {
            urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp) { origShadowDistance = urp.shadowDistance; origCascades = urp.shadowCascadeCount; }
            origLodBias = QualitySettings.lodBias;
            origShadows = new LightShadows[minorShadowLights?.Length ?? 0];
            for (int i = 0; i < origShadows.Length; i++) if (minorShadowLights[i]) origShadows[i] = minorShadowLights[i].shadows;
            origSrpBatcher = GraphicsSettings.useScriptableRenderPipelineBatching;
            PlayerInside = false;
            Apply(optimized);
        }

        private void Update()
        {
            if (InputCompat.KeyDown(KeyCode.O)) Apply(!Optimized);
            if (interiorRoot)
            {
                bool want = !Optimized || PlayerInside || PortalView.AnyActive || ViewControls.ActiveCamera == "Shot_Interior";
                if (interiorRoot.activeSelf != want) interiorRoot.SetActive(want);
            }
        }

        private void Apply(bool on)
        {
            Optimized = on;
            QualitySettings.lodBias = on ? 1f : 100f;
            if (urp)
            {
                urp.shadowDistance = on ? shadowDistanceOptimized : shadowDistanceBaseline;
                urp.shadowCascadeCount = on ? cascadesOptimized : cascadesBaseline;
            }
            for (int i = 0; i < origShadows.Length; i++)
                if (minorShadowLights[i]) minorShadowLights[i].shadows = on ? LightShadows.None : LightShadows.Soft;
            GraphicsSettings.useScriptableRenderPipelineBatching = on;
        }

        private void OnDestroy()
        {
            // kembalikan aset ke nilai semula (perubahan saat Play di Editor tersimpan ke aset)
            if (urp) { urp.shadowDistance = origShadowDistance; urp.shadowCascadeCount = origCascades; }
            QualitySettings.lodBias = origLodBias;
            GraphicsSettings.useScriptableRenderPipelineBatching = origSrpBatcher;
        }
    }
}
