using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Pesan singkat di layar untuk interaksi Jellyfish Fields (tangkap ubur-ubur, petik bunga, dll.)
    /// + penghitung. Dibuat otomatis saat pertama dipakai (tidak perlu dipasang di scene).
    /// </summary>
    public class FieldHud : MonoBehaviour
    {
        private static FieldHud instance;
        private static string message;
        private static float until;

        public static int JellyfishCaught;
        public static int FlowersPicked;

        public static void Show(string text, float seconds = 3f)
        {
            if (instance == null)
            {
                var go = new GameObject("_FieldHud");
                instance = go.AddComponent<FieldHud>();
            }
            message = text;
            until = Time.time + seconds;
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(message) || Time.time > until) return;
            var r = new Rect(Screen.width / 2f - 260, Screen.height * 0.22f, 520, 40);
            GUI.Box(r, GUIContent.none, HudStyle.Panel);
            GUI.Label(r, message, HudStyle.Prompt);
            if (JellyfishCaught + FlowersPicked > 0)
            {
                var r2 = new Rect(Screen.width / 2f - 260, Screen.height * 0.22f + 44, 520, 30);
                GUI.Label(r2, $"Ubur-ubur tertangkap: {JellyfishCaught}    Bunga dipetik: {FlowersPicked}", HudStyle.Prompt);
            }
        }
    }
}
