using UnityEngine;

namespace BikiniBottom
{
    /// <summary>Gaya teks OnGUI bersama (dibuat sekali, dipakai semua HUD).</summary>
    public static class HudStyle
    {
        private static GUIStyle panel, prompt, crosshair, body, title;
        private static Texture2D panelTex;

        private static Texture2D PanelTex
        {
            get
            {
                if (panelTex == null)
                {
                    panelTex = new Texture2D(1, 1);
                    panelTex.SetPixel(0, 0, new Color(0.02f, 0.12f, 0.22f, 0.72f));
                    panelTex.Apply();
                }
                return panelTex;
            }
        }

        public static GUIStyle Panel => panel ??= new GUIStyle(GUI.skin.box) { normal = { background = PanelTex } };

        public static GUIStyle Prompt => prompt ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter, fontSize = 18, fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(1f, 0.93f, 0.45f) }
        };

        public static GUIStyle Crosshair => crosshair ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 20, normal = { textColor = Color.white }
        };

        public static GUIStyle Body => body ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 14, wordWrap = true, richText = true, normal = { textColor = Color.white }
        };

        public static GUIStyle Title => title ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.6f, 0.85f) }
        };
    }
}
