using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BikiniBottom
{
    /// <summary>
    /// Membantu eksperimen Inspector untuk video: membandingkan DUA nilai dari sudut kamera yang sama.
    ///  7 = Intensity lampu Sandy: nilai A <-> nilai B
    ///  8 = Bloom Intensity      : nilai A <-> nilai B
    /// Nilai A/B dan nilai akhir bisa diubah di Inspector.
    /// </summary>
    public class InspectorExperiment : MonoBehaviour
    {
        [Header("Lighting - Point Light Intensity (lampu Sandy)")]
        [SerializeField] private LightSwitch sandyLights;
        [SerializeField] private float lightIntensityA = 2f;
        [SerializeField] private float lightIntensityB = 10f;
        [SerializeField, Tooltip("Pengali intensitas untuk scene berskala besar (skala^2). Scene asli = 1, scene gabungan = 64")]
        private float intensityMultiplier = 1f;

        [Header("Post-processing - Bloom Intensity")]
        [SerializeField] private Volume[] volumes;
        [SerializeField] private float bloomA = 0.3f;
        [SerializeField] private float bloomB = 2.0f;

        public static string LightLabel { get; private set; } = "-";
        public static string BloomLabel { get; private set; } = "-";

        private bool lightUseB, bloomUseB, lightTouched, bloomTouched;

        private void Update()
        {
            if (InputCompat.KeyDown(KeyCode.Alpha7))
            {
                lightUseB = lightTouched && !lightUseB;
                lightTouched = true;
                float v = lightUseB ? lightIntensityB : lightIntensityA;
                if (sandyLights && sandyLights.Lights != null)
                    foreach (var l in sandyLights.Lights) if (l) l.intensity = v * intensityMultiplier;
                LightLabel = (lightUseB ? "B = " : "A = ") + v;
            }

            if (InputCompat.KeyDown(KeyCode.Alpha8))
            {
                bloomUseB = bloomTouched && !bloomUseB;
                bloomTouched = true;
                float v = bloomUseB ? bloomB : bloomA;
                if (volumes != null)
                    foreach (var vol in volumes)
                        if (vol && vol.profile.TryGet(out Bloom bloom))
                            bloom.intensity.Override(v);
                BloomLabel = (bloomUseB ? "B = " : "A = ") + v;
            }
        }
    }
}
