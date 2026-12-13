using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Interaksi umum objek Jellyfish Fields (tombol E):
    /// - Wobble: objek bergoyang/memantul (squash &amp; stretch) — karang bercabang, anemon, bulu babi.
    /// - Pick: objek dipetik (hilang + penghitung bunga), tumbuh lagi setelah beberapa detik.
    /// - Info: hanya pesan + semburan gelembung (objek besar yang static).
    /// Semua mode menampilkan pesan dan bisa memutar partikel burst bersama.
    /// </summary>
    public class PokeReact : Interactable
    {
        public enum Mode { Wobble, Pick, Info }

        [SerializeField] private Mode mode = Mode.Wobble;
        [SerializeField] private string prompt = "Sentuh";
        [SerializeField, TextArea(2, 4)] private string message = "";
        [SerializeField] private ParticleSystem burst;
        [SerializeField] private int burstCount = 20;
        [SerializeField] private float respawnSeconds = 15f;

        private Vector3 baseScale;
        private float t = -1f;
        private float regrow = -1f;
        private Renderer[] rends;
        private Collider[] cols;

        public override string Prompt => prompt;

        private void Awake()
        {
            baseScale = transform.localScale;
            rends = GetComponentsInChildren<Renderer>();
            cols = GetComponentsInChildren<Collider>();
        }

        public override void Interact()
        {
            if (regrow > 0f) return;
            if (burst)
            {
                var c = cols.Length > 0 ? cols[0].bounds.center : transform.position;
                burst.transform.position = c;
                burst.Emit(burstCount);
            }
            if (mode == Mode.Pick)
            {
                FieldHud.FlowersPicked++;
                FieldHud.Show(string.IsNullOrEmpty(message) ? $"Bunga dipetik!  Total: {FieldHud.FlowersPicked}" : message);
                regrow = respawnSeconds;
                SetShown(false);
                return;
            }
            if (!string.IsNullOrEmpty(message)) FieldHud.Show(message);
            if (mode == Mode.Wobble) t = 0f;
        }

        private void SetShown(bool on)
        {
            foreach (var r in rends) r.enabled = on;
            foreach (var c in cols) c.enabled = on;
        }

        private void Update()
        {
            if (regrow > 0f)
            {
                regrow -= Time.deltaTime;
                if (regrow <= 0f)
                {
                    SetShown(true);
                    t = 0f;                       // tumbuh lagi dengan pantulan kecil
                }
            }
            if (t < 0f) return;
            t += Time.deltaTime;
            if (t > 1.2f)
            {
                transform.localScale = baseScale;
                t = -1f;
                return;
            }
            float k = Mathf.Sin(t * 22f) * Mathf.Exp(-t * 4.5f) * 0.28f;
            transform.localScale = new Vector3(baseScale.x * (1f + k), baseScale.y * (1f - k), baseScale.z * (1f + k));
        }
    }
}
