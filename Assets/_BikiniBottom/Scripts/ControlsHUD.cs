using UnityEngine;

namespace BikiniBottom
{
    /// <summary>Petunjuk kontrol di layar (tekan H untuk sembunyikan/tampilkan).</summary>
    public class ControlsHUD : MonoBehaviour
    {
        [SerializeField] private bool visible = true;

        private void Update()
        {
            if (InputCompat.KeyDown(KeyCode.H)) visible = !visible;
        }

        private void OnGUI()
        {
            if (!visible)
            {
                GUI.Label(new Rect(12, 8, 300, 24), "[H] tampilkan kontrol", HudStyle.Body);
                return;
            }

            var r = new Rect(12, 12, 330, 300);
            GUI.Box(r, GUIContent.none, HudStyle.Panel);
            GUI.Label(new Rect(r.x + 12, r.y + 6, r.width - 24, 28), "Rumah Sandy & Jellyfish Fields", HudStyle.Title);
            string txt =
                "<b>WASD</b> jalan   <b>Shift</b> lari   <b>Space</b> lompat\n" +
                "<b>Mouse</b> arah pandang   <b>Esc</b> lepas kursor\n" +
                "<b>E</b> interaksi (sakelar lampu, pintu, papan)\n" +
                "<b>N</b> ganti Siang / Malam\n" +
                "<b>P</b> post-processing ON/OFF   <b>F</b> Depth of Field\n" +
                "<b>1</b> kamera player   <b>2-5</b> kamera shot\n" +
                "<b>7</b> eksperimen intensitas lampu   <b>8</b> eksperimen Bloom\n" +
                "<b>H</b> sembunyikan panel\n\n" +
                $"Suasana: <b>{(DayNightController.Current == DayNightController.Mode.Day ? "Siang" : "Malam")}</b>   " +
                $"Post: <b>{(ViewControls.PostOn ? "ON" : "OFF")}</b>   DoF: <b>{(ViewControls.DofOn ? "ON" : "OFF")}</b>\n" +
                $"Kamera: <b>{ViewControls.ActiveCamera}</b>\n" +
                $"Lampu: <b>{InspectorExperiment.LightLabel}</b>   Bloom: <b>{InspectorExperiment.BloomLabel}</b>";
            GUI.Label(new Rect(r.x + 12, r.y + 38, r.width - 24, r.height - 44), txt, HudStyle.Body);
        }
    }
}
