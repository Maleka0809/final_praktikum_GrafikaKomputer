using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Pintu berengsel (pintu rumah pohon, pintu airlock). Tekan E untuk buka/tutup.
    /// Animasi berdurasi tetap dengan kurva ease-in-out (pelan di awal & akhir) sehingga ayunan engsel halus;
    /// bisa dibalik di tengah gerakan tanpa lompatan. Arah ayun dipilih otomatis: menjauhi titik domeCenter.
    /// </summary>
    public class DoorToggle : Interactable
    {
        [SerializeField] private float openAngle = 100f;
        [SerializeField, Tooltip("Lama animasi buka/tutup (detik)")] private float duration = 1.4f;
        [SerializeField, Tooltip("Pintu berayun menjauhi titik ini")] private Transform domeCenter;
        [SerializeField] private bool startOpen;
        [SerializeField, Tooltip("Nama pintu di teks petunjuk")] private string doorName = "pintu airlock";
        [SerializeField, Tooltip("Opsional: partikel burst saat pintu dibuka/ditutup")] private ParticleSystem interactBurst;

        private Quaternion closedRot, openRot;
        private bool isOpen;
        private float progress;   // 0 = tertutup, 1 = terbuka (linear terhadap waktu)

        public bool IsOpen => isOpen;
        /// <summary>Seberapa terbuka pintu saat ini (0..1, sudah melalui kurva ease).</summary>
        public float OpenAmount => Ease(progress);
        public override string Prompt => (isOpen ? "Tutup " : "Buka ") + doorName;

        private static float Ease(float t) => t * t * t * (t * (6f * t - 15f) + 10f);   // smootherstep

        private void Awake()
        {
            closedRot = transform.rotation;
            var rend = GetComponentInChildren<Renderer>();
            Vector3 doorCenter = rend ? rend.bounds.center : transform.position;
            Vector3 c = domeCenter ? domeCenter.position : (transform.parent ? transform.parent.position : Vector3.zero);

            float best = openAngle, bestDist = -1f;
            foreach (float sign in new[] { 1f, -1f })
            {
                var q = Quaternion.AngleAxis(sign * openAngle, Vector3.up);
                Vector3 p = transform.position + q * (doorCenter - transform.position);
                float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(c.x, c.z));
                if (d > bestDist) { bestDist = d; best = sign * openAngle; }
            }
            openRot = Quaternion.AngleAxis(best, Vector3.up) * closedRot;
            isOpen = startOpen;
            progress = isOpen ? 1f : 0f;
            transform.rotation = isOpen ? openRot : closedRot;
        }

        public override void Interact()
        {
            isOpen = !isOpen;
            if (interactBurst) interactBurst.Play(true);
        }

        private void Update()
        {
            float target = isOpen ? 1f : 0f;
            if (Mathf.Approximately(progress, target)) return;
            progress = Mathf.MoveTowards(progress, target, Time.deltaTime / Mathf.Max(0.05f, duration));
            transform.rotation = Quaternion.SlerpUnclamped(closedRot, openRot, Ease(progress));
        }
    }
}
