using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Interaksi ubur-ubur Jellyfish Fields:
    /// - E: tangkap (mengecil + kilau pink, penghitung naik), muncul lagi setelah beberapa detik.
    /// - Didekati pemain: menyala/berkedip (menyetrum) dan menjauh pelan; terlalu dekat = "kesetrum".
    /// Dipasang bersama JellyfishFloat (gerak dasar naik-turun); efek di sini ditambahkan di LateUpdate.
    /// </summary>
    [RequireComponent(typeof(JellyfishFloat))]
    public class JellyfishCatch : Interactable
    {
        [SerializeField] private float respawnSeconds = 8f;
        [SerializeField, Tooltip("Jarak pemain mulai membuat ubur-ubur menyala & menjauh")] private float alertDistance = 40f;
        [SerializeField] private float fleeAmount = 12f;
        [SerializeField, Tooltip("Tinggi mata pemain dari kaki (world unit)")] private float eyeHeight = 12f;
        [SerializeField] private ParticleSystem burst;
        [SerializeField] private Color glowColor = new Color(0.45f, 0.45f, 0.45f);
        [SerializeField, Tooltip("Kecepatan kelap-kelip pelan untuk semua ubur-ubur")] private float idlePulseSpeed = 2.0f;
        [SerializeField, Tooltip("Kecepatan kelap-kelip saat pemain mendekat")] private float alertPulseSpeed = 5.0f;
        [SerializeField] private float minGlowMultiplier = 0.85f;
        [SerializeField] private float maxGlowMultiplier = 2.6f;
        [SerializeField] private float alertGlowBoost = 1.6f;

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private Renderer[] rends;
        private Collider col;
        private MaterialPropertyBlock mpb;
        private Transform player;
        private Vector3 flee;
        private float appear = 1f;      // 0 = hilang, 1 = terlihat
        private bool caught;
        private float timer;
        private float pulseTimer;
        private static float lastZap = -99f;

        public override string Prompt => caught ? "" : $"Tangkap ubur-ubur  (tertangkap: {FieldHud.JellyfishCaught})";

        private void Awake()
        {
            rends = GetComponentsInChildren<Renderer>();
            col = GetComponent<Collider>();
            mpb = new MaterialPropertyBlock();
            pulseTimer = Random.Range(0f, Mathf.PI * 2f);
        }

        public override void Interact()
        {
            if (caught) return;
            caught = true;
            timer = respawnSeconds;
            FieldHud.JellyfishCaught++;
            FieldHud.Show($"Ubur-ubur tertangkap!  Total: {FieldHud.JellyfishCaught}");
            if (burst)
            {
                burst.transform.position = transform.position;
                burst.Emit(40);
            }
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (player == null)
            {
                var cc = FindAnyObjectByType<CharacterController>();
                if (cc) player = cc.transform;
            }

            // tangkap / muncul lagi
            if (caught)
            {
                appear = Mathf.MoveTowards(appear, 0f, dt * 3f);
                timer -= dt;
                if (timer <= 0f) caught = false;
            }
            else appear = Mathf.MoveTowards(appear, 1f, dt * 1.5f);
            bool visible = appear > 0.01f;
            foreach (var r in rends) r.enabled = visible;
            if (col) col.enabled = !caught;
            transform.localScale *= Mathf.SmoothStep(0f, 1f, appear);   // JellyfishFloat menulis skala absolut tiap Update

            // menyala & menjauh saat pemain mendekat
            float alert = 0f;
            Vector3 target = Vector3.zero;
            if (player && !caught)
            {
                Vector3 eye = player.position + Vector3.up * eyeHeight;
                Vector3 away = transform.position - eye;
                float d = away.magnitude;
                if (d < alertDistance)
                {
                    alert = 1f - d / alertDistance;
                    away.y = Mathf.Abs(away.y) + 0.3f * d;
                    target = away.normalized * fleeAmount * alert;
                    if (alert > 0.75f && Time.time - lastZap > 6f)
                    {
                        lastZap = Time.time;
                        FieldHud.Show("Bzzzt! Kamu kesetrum ubur-ubur! Tekan E untuk menangkapnya.", 2.5f);
                    }
                }
            }
            flee = Vector3.Lerp(flee, target, dt * 1.5f);
            transform.position += flee;

            pulseTimer += dt * Mathf.Lerp(idlePulseSpeed, alertPulseSpeed, alert);
            float wave = 0.5f + 0.5f * Mathf.Sin(pulseTimer);
            float glowMultiplier = Mathf.Lerp(minGlowMultiplier, maxGlowMultiplier + alertGlowBoost * alert, wave);
            foreach (var r in rends)
            {
                r.GetPropertyBlock(mpb);
                mpb.SetColor(EmissionId, glowColor * glowMultiplier);
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
