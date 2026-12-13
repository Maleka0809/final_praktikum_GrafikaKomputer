using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Tempat tidur rumah pohon: tekan E untuk berbaring (kamera turun ke bantal dan menatap langit-langit,
    /// layar meredup, "Zzz"). Tekan E lagi untuk bangun; bila tidur cukup lama, siang/malam ikut berganti
    /// (DayNightController) seakan waktu berlalu. Transisi berbaring/bangun dianimasikan halus.
    /// </summary>
    public class BedInteractable : Interactable
    {
        [SerializeField, Tooltip("Titik kepala di atas bantal (world)")] private Vector3 headPoint;
        [SerializeField, Tooltip("Arah dari kepala ke kaki (world, datar)")] private Vector3 footDir = Vector3.right;
        [SerializeField, Tooltip("Tinggi mata di atas titik kepala")] private float eyeHeight = 0.25f;
        [SerializeField] private float transition = 1.1f;
        [SerializeField, Tooltip("Lama tidur (detik) sebelum waktu ikut berganti saat bangun")] private float sleepToSwitch = 2.5f;
        [SerializeField, Range(0f, 1f)] private float sleepDarkness = 0.72f;

        public static BedInteractable Current { get; private set; }
        public bool IsSleeping => sleeping;

        private CharacterController cc;
        private FirstPersonController fpc;
        private Transform cam;
        private Vector3 camLocal, standPos;
        private Quaternion standRot;
        private float standPitch;
        private Vector3 fromPos, toPos, fromCam, toCam;
        private Quaternion fromRot, toRot;
        private float fromPitch, toPitch, t = 1f, dark, sleptFor;
        private bool sleeping;
        private Texture2D black;

        public override string Prompt => sleeping ? "Bangun" : "Tidur di kasur";

        public override void Interact()
        {
            if (cc == null)
            {
                cc = FindAnyObjectByType<CharacterController>();
                if (cc == null) return;
                fpc = cc.GetComponent<FirstPersonController>();
                var c = cc.GetComponentInChildren<Camera>();
                cam = c ? c.transform : null;
                if (cam) camLocal = cam.localPosition;
            }
            if (t < 1f) return;
            if (!sleeping) LieDown(); else WakeUp();
        }

        private void LieDown()
        {
            if (Current != null && Current != this) return;
            standPos = cc.transform.position;
            standRot = cc.transform.rotation;
            standPitch = fpc ? fpc.Pitch : 0f;
            var foot = footDir; foot.y = 0f; foot.Normalize();
            // tubuh berbaring: kepala di bantal, wajah menghadap ke arah kaki lalu menatap ke atas
            float eyeLocalY = cam ? camLocal.y : 1.6f;
            Vector3 eye = headPoint + Vector3.up * eyeHeight + foot * 0.1f;
            Begin(eye - Vector3.up * eyeLocalY, Quaternion.LookRotation(foot), camLocal, -68f);
            sleeping = true;
            sleptFor = 0f;
            Current = this;
            FirstPersonController.Locked = true;
            cc.enabled = false;
        }

        private void WakeUp()
        {
            sleeping = false;
            if (sleptFor >= sleepToSwitch)
            {
                var dn = FindAnyObjectByType<DayNightController>();
                if (dn)
                {
                    dn.Apply(DayNightController.Current == DayNightController.Mode.Day
                        ? DayNightController.Mode.Night : DayNightController.Mode.Day, true);
                }
                else
                {
                    var mainDn = FindAnyObjectByType<global::DayNightController>();
                    if (mainDn) mainDn.isNight = !mainDn.isNight;
                }
            }
            Begin(standPos, standRot, camLocal, standPitch);
        }

        private void Begin(Vector3 pos, Quaternion rot, Vector3 camPos, float pitch)
        {
            fromPos = cc.transform.position; toPos = pos;
            fromRot = cc.transform.rotation; toRot = rot;
            fromCam = cam ? cam.localPosition : Vector3.zero; toCam = camPos;
            fromPitch = fpc ? fpc.Pitch : 0f; toPitch = pitch;
            t = 0f;
        }

        private void Update()
        {
            if (cc == null) return;
            if (sleeping && t >= 1f) sleptFor += Time.deltaTime;
            float targetDark = sleeping && t >= 1f ? sleepDarkness : 0f;
            dark = Mathf.MoveTowards(dark, targetDark, Time.deltaTime * 0.5f);
            if (t >= 1f) return;
            t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.05f, transition));
            float e = t * t * (3f - 2f * t);
            cc.transform.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, e), Quaternion.Slerp(fromRot, toRot, e));
            if (cam) cam.localPosition = Vector3.Lerp(fromCam, toCam, e);
            if (fpc) fpc.SetPitch(Mathf.Lerp(fromPitch, toPitch, e));
            if (t >= 1f && !sleeping)
            {
                cc.enabled = true;
                FirstPersonController.Locked = false;
                Current = null;
            }
        }

        private void OnGUI()
        {
            if (dark <= 0.001f) return;
            if (black == null) { black = new Texture2D(1, 1); black.SetPixel(0, 0, Color.black); black.Apply(); }
            var old = GUI.color;
            GUI.color = new Color(0.02f, 0.03f, 0.08f, dark);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), black);
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(dark * 1.3f));
            var st = new GUIStyle(GUI.skin.label) { fontSize = 34, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            float bob = Mathf.Sin(Time.time * 1.6f) * 8f;
            GUI.Label(new Rect(0, Screen.height * 0.38f + bob, Screen.width, 60), "Z z z . . .", st);
            st.fontSize = 18; st.fontStyle = FontStyle.Normal;
            GUI.Label(new Rect(0, Screen.height * 0.38f + 60, Screen.width, 40),
                sleptFor >= sleepToSwitch ? "[E] Bangun (waktu berganti)" : "[E] Bangun", st);
            GUI.color = old;
        }

        private void OnDisable()
        {
            if (Current == this) { Current = null; FirstPersonController.Locked = false; }
        }
    }
}
