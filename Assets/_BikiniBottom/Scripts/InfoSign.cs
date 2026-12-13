using UnityEngine;

namespace BikiniBottom
{
    /// <summary>Interaksi 3: papan informasi. Tekan E untuk menampilkan/menyembunyikan info objek.</summary>
    public class InfoSign : Interactable
    {
        [SerializeField] private string title = "Jellyfish Fields";
        [SerializeField, TextArea(3, 8)] private string body =
            "Padang rumput laut tempat ubur-ubur berkumpul.\nSpongeBob dan Patrick sering menangkap ubur-ubur di sini.";
        [SerializeField] private float autoHideDistance = 8f;

        private bool showing;
        private Camera viewer;

        public override string Prompt => showing ? "Tutup info " + title : "Baca papan " + title;

        public override void Interact()
        {
            showing = !showing;
            viewer = Camera.main;
        }

        private void Update()
        {
            if (showing && viewer && Vector3.Distance(viewer.transform.position, transform.position) > autoHideDistance)
                showing = false;
        }

        private void OnGUI()
        {
            if (!showing) return;
            var r = new Rect(Screen.width - 440, Screen.height / 2f - 90, 410, 180);
            GUI.Box(r, GUIContent.none, HudStyle.Panel);
            GUI.Label(new Rect(r.x + 16, r.y + 10, r.width - 32, 30), title, HudStyle.Title);
            GUI.Label(new Rect(r.x + 16, r.y + 44, r.width - 32, r.height - 54), body, HudStyle.Body);
        }
    }
}
