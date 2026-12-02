using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Interaksi 2: pintu airlock kubah Sandy. Tekan E untuk buka/tutup.
    /// Arah putar dipilih otomatis supaya pintu selalu membuka ke luar kubah.
    /// </summary>
    public class DoorToggle : Interactable
    {
        [SerializeField] private float openAngle = 100f;
        [SerializeField, Tooltip("Kecepatan animasi buka/tutup")] private float speed = 4f;
        [SerializeField, Tooltip("Pusat kubah (untuk menentukan arah 'keluar')")] private Transform domeCenter;
        [SerializeField] private bool startOpen;

        private Quaternion closedRot, openRot;
        private bool isOpen;

        public override string Prompt => isOpen ? "Tutup pintu airlock" : "Buka pintu airlock";

        private void Awake()
        {
            closedRot = transform.rotation;
            var rend = GetComponent<Renderer>();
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
            transform.rotation = isOpen ? openRot : closedRot;
        }

        public override void Interact() => isOpen = !isOpen;

        private void Update()
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, isOpen ? openRot : closedRot,
                1f - Mathf.Exp(-speed * Time.deltaTime));
        }
    }
}
