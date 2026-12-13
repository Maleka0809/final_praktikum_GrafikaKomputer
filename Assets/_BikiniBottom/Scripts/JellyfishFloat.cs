using UnityEngine;

namespace BikiniBottom
{
    /// <summary>Animasi ubur-ubur: naik-turun, melayang memutar pelan, dan "berdenyut".</summary>
    public class JellyfishFloat : MonoBehaviour
    {
        [SerializeField] private float bobAmplitude = 0.4f;
        [SerializeField] private float bobSpeed = 1.3f;
        [SerializeField] private float driftRadius = 1.5f;
        [SerializeField] private float driftSpeed = 0.25f;
        [SerializeField] private float pulseAmount = 0.08f;
        [SerializeField, Tooltip("Kecepatan kelap-kelip pelan untuk ubur-ubur tanpa JellyfishCatch")] private float glowPulseSpeed = 2.0f;
        [SerializeField] private float minGlowMultiplier = 0.75f;
        [SerializeField] private float maxGlowMultiplier = 2.2f;

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private Vector3 origin;
        private Vector3 baseScale;
        private float phase;
        private bool handleGlow;
        private Renderer[] rends;
        private Color[] baseEmissions;
        private MaterialPropertyBlock mpb;

        private void Start()
        {
            origin = transform.position;
            baseScale = transform.localScale;
            phase = Random.value * 10f;

            handleGlow = GetComponent<JellyfishCatch>() == null;
            if (handleGlow)
            {
                rends = GetComponentsInChildren<Renderer>();
                baseEmissions = new Color[rends.Length];
                mpb = new MaterialPropertyBlock();
                for (int i = 0; i < rends.Length; i++)
                {
                    var mat = rends[i] != null ? rends[i].sharedMaterial : null;
                    if (mat != null && mat.HasProperty(EmissionId))
                        baseEmissions[i] = mat.GetColor(EmissionId);
                    else
                        baseEmissions[i] = new Color(1.2f, 0.45f, 0.9f);
                }
            }
        }

        private void Update()
        {
            float t = Time.time + phase;
            transform.position = origin + new Vector3(Mathf.Cos(t * driftSpeed) * driftRadius,
                Mathf.Sin(t * bobSpeed) * bobAmplitude, Mathf.Sin(t * driftSpeed) * driftRadius);
            float p = 1f + Mathf.Sin(t * bobSpeed * 2f) * pulseAmount;
            transform.localScale = new Vector3(baseScale.x * p, baseScale.y / p, baseScale.z * p);

            if (handleGlow && rends != null)
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * glowPulseSpeed + phase);
                float mult = Mathf.Lerp(minGlowMultiplier, maxGlowMultiplier, wave);
                for (int i = 0; i < rends.Length; i++)
                {
                    if (rends[i] == null) continue;
                    rends[i].GetPropertyBlock(mpb);
                    mpb.SetColor(EmissionId, baseEmissions[i] * mult);
                    rends[i].SetPropertyBlock(mpb);
                }
            }
        }
    }
}
