using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Interaksi "mesin": air mancur di dalam kubah. Tekan E untuk menyalakan/mematikan.
    /// - Partikel semprotan air (continuous) jalan/berhenti
    /// - Partikel burst diputar setiap tombol ditekan (event)
    /// - Shader Graph SG_EmissionPulse pada permukaan air: warna & kecepatan denyut berubah
    /// - Spot light aksen menyala saat aktif
    /// </summary>
    public class FountainMachine : Interactable
    {
        [SerializeField] private ParticleSystem spray;
        [SerializeField] private ParticleSystem burst;
        [SerializeField] private Renderer[] glowRenderers;
        [SerializeField] private Light accentLight;
        [SerializeField] private bool isOn = true;

        [Header("Shader (SG_EmissionPulse)")]
        [SerializeField, ColorUsage(false, true)] private Color onEmission = new Color(0.3f, 1.4f, 2.2f);
        [SerializeField, ColorUsage(false, true)] private Color offEmission = new Color(0.05f, 0.15f, 0.25f);
        [SerializeField] private float onPulseSpeed = 4f;
        [SerializeField] private float offPulseSpeed = 0.6f;

        private MaterialPropertyBlock mpb;

        public bool IsOn => isOn;
        public override string Prompt => isOn ? "Matikan air mancur" : "Nyalakan air mancur";

        private void Start() => Apply();

        public override void Interact()
        {
            isOn = !isOn;
            if (burst) burst.Play(true);
            Apply();
        }

        private void Apply()
        {
            if (spray)
            {
                if (isOn) spray.Play(true);
                else spray.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (accentLight) accentLight.enabled = isOn;
            mpb ??= new MaterialPropertyBlock();
            if (glowRenderers == null) return;
            foreach (var r in glowRenderers)
            {
                if (!r) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", isOn ? onEmission : offEmission);
                mpb.SetFloat("_PulseSpeed", isOn ? onPulseSpeed : offPulseSpeed);
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
