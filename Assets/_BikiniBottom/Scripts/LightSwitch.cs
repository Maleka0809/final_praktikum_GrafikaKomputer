using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Interaksi 1: sakelar lampu Sandy. Tekan E -> Point Light menyala/mati,
    /// emission bola lampu ikut berubah, tuas sakelar berputar (feedback visual).
    /// </summary>
    public class LightSwitch : Interactable
    {
        [SerializeField] private Light[] lights;
        [SerializeField] private Renderer[] bulbRenderers;
        [SerializeField] private Transform lever;
        [SerializeField] private float leverAngle = 35f;
        [SerializeField] private Color emissionColor = new Color(1f, 0.85f, 0.45f);
        [SerializeField, Tooltip("Kekuatan emission bola lampu saat menyala")] private float emissionIntensity = 4f;
        [SerializeField] private bool isOn = true;
        [SerializeField, Tooltip("Opsional: efek partikel burst yang diputar setiap sakelar ditekan")]
        private ParticleSystem interactBurst;

        private MaterialPropertyBlock mpb;
        private Quaternion leverBase;
        private bool leverCached;

        public bool IsOn => isOn;
        public Light[] Lights => lights;
        public override string Prompt => isOn ? "Matikan lampu rumah Sandy" : "Nyalakan lampu rumah Sandy";

        private void Start() => Apply();

        public override void Interact()
        {
            isOn = !isOn;
            Apply();
            if (interactBurst) interactBurst.Play(true);
        }

        public void SetState(bool on)
        {
            isOn = on;
            Apply();
        }

        public void Apply()
        {
            if (lights != null)
                foreach (var l in lights) if (l) l.enabled = isOn;

            mpb ??= new MaterialPropertyBlock();
            if (bulbRenderers != null)
                foreach (var r in bulbRenderers)
                {
                    if (!r) continue;
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor("_EmissionColor", isOn ? emissionColor * emissionIntensity : Color.black);
                    r.SetPropertyBlock(mpb);
                }

            if (lever)
            {
                if (!leverCached) { leverBase = lever.localRotation; leverCached = true; }
                lever.localRotation = leverBase * Quaternion.Euler(isOn ? leverAngle : -leverAngle, 0f, 0f);
            }
        }
    }
}
