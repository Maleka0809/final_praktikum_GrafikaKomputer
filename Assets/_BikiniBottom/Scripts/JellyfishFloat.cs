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

        private Vector3 origin;
        private Vector3 baseScale;
        private float phase;

        private void Start()
        {
            origin = transform.position;
            baseScale = transform.localScale;
            phase = Random.value * 10f;
        }

        private void Update()
        {
            float t = Time.time + phase;
            transform.position = origin + new Vector3(Mathf.Cos(t * driftSpeed) * driftRadius,
                Mathf.Sin(t * bobSpeed) * bobAmplitude, Mathf.Sin(t * driftSpeed) * driftRadius);
            float p = 1f + Mathf.Sin(t * bobSpeed * 2f) * pulseAmount;
            transform.localScale = new Vector3(baseScale.x * p, baseScale.y / p, baseScale.z * p);
        }
    }
}
