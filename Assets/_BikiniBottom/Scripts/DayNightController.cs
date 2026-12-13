using UnityEngine;
using UnityEngine.Rendering;

namespace BikiniBottom
{
    /// <summary>
    /// Dua suasana lighting: Siang (kebiruan) dan Malam (lampu lokal menyala).
    /// Tekan N saat Play untuk berganti. Scene Sandy_Day / Sandy_Night memakai startMode berbeda.
    /// Di scene gabungan final (followSceneEnvironment = true) matahari, skybox, ambient, fog, dan
    /// latar kamera TIDAK diubah: semuanya milik DayNightController teman (tombol T). Script ini hanya
    /// mengikuti status siang/malam teman untuk lampu Treedome, dan tombol N ikut mengganti waktu teman.
    /// </summary>
    // [ExecuteAlways] dinonaktifkan agar tidak menimpa RenderSettings di Edit Mode
    public class DayNightController : MonoBehaviour
    {
        public enum Mode { Day, Night }

        [System.Serializable]
        public class Preset
        {
            public Color sunColor = Color.white;
            public float sunIntensity = 1f;
            public Vector3 sunEuler = new Vector3(50f, -30f, 0f);
            public Color ambientSky = Color.gray, ambientEquator = Color.gray, ambientGround = Color.gray;
            public Color fogColor = Color.gray;
            public float fogDensity = 0.01f;
            public Color backgroundColor = Color.blue;
            public bool sandyLampsOn;
            public bool nightLightsOn;
        }

        [SerializeField] private Mode startMode = Mode.Day;
        [SerializeField] private Light sun;
        [SerializeField] private Volume dayVolume;
        [SerializeField] private Volume nightVolume;
        [SerializeField] private Camera[] cameras;
        [SerializeField] private LightSwitch sandyLights;
        [SerializeField] private GameObject nightOnlyLights;
        [SerializeField] private Preset day = new Preset();
        [SerializeField] private Preset night = new Preset();

        [Header("Scene gabungan final")]
        [SerializeField, Tooltip("Pakai lingkungan (matahari, skybox, latar) milik scene teman")]
        private bool followSceneEnvironment;
        [SerializeField, Tooltip("DayNightController teman (tombol T)")]
        private global::DayNightController sceneDayNight;
        [SerializeField, Tooltip("Ambient netral (bukan dari skybox teal teman) agar bayangan tidak kehijauan")]
        private Color followDaySky = new Color(0.62f, 0.68f, 0.76f), followDayEquator = new Color(0.50f, 0.50f, 0.50f), followDayGround = new Color(0.40f, 0.36f, 0.30f);
        [SerializeField]
        private Color followNightSky = new Color(0.12f, 0.15f, 0.28f), followNightEquator = new Color(0.07f, 0.08f, 0.13f), followNightGround = new Color(0.04f, 0.04f, 0.05f);

        public static Mode Current { get; private set; }

        private bool Follow => followSceneEnvironment && sceneDayNight;
        private float envRefreshUntil = 2f, nextEnvRefresh;

        private void Awake()
        {
            ResolveReferences();
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            ResolveReferences();
            Apply(Follow && sceneDayNight.isNight ? Mode.Night : startMode, true);
        }

        private void ResolveReferences()
        {
            if (sceneDayNight == null)
                sceneDayNight = FindAnyObjectByType<global::DayNightController>();
            if (sceneDayNight != null)
                followSceneEnvironment = true;

            var refs = FindAnyObjectByType<TreedomeRefs>();
            if (refs != null)
            {
                if (sandyLights == null) sandyLights = refs.gardenSwitch;
                if (nightOnlyLights == null) nightOnlyLights = refs.nightAccents;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (Follow)
            {
                if (InputCompat.KeyDown(KeyCode.N)) sceneDayNight.isNight = !sceneDayNight.isNight;
                var m = sceneDayNight.isNight ? Mode.Night : Mode.Day;
                if (m != Current) ApplyLocal(m, true);
                return;
            }
            if (InputCompat.KeyDown(KeyCode.N))
                Apply(Current == Mode.Day ? Mode.Night : Mode.Day, true);
        }

        public void Apply(Mode mode, bool setLamps)
        {
            if (Follow)
            {
                if (Application.isPlaying) sceneDayNight.isNight = mode == Mode.Night;
                ApplyLocal(mode, setLamps);
                return;
            }

            Current = mode;
            var p = mode == Mode.Day ? day : night;

            if (sun)
            {
                sun.color = p.sunColor;
                sun.intensity = p.sunIntensity;
                sun.transform.rotation = Quaternion.Euler(p.sunEuler);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = p.ambientSky;
            RenderSettings.ambientEquatorColor = p.ambientEquator;
            RenderSettings.ambientGroundColor = p.ambientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = p.fogColor;
            RenderSettings.fogDensity = p.fogDensity;

            if (cameras != null)
                foreach (var c in cameras)
                    if (c)
                    {
                        c.clearFlags = CameraClearFlags.SolidColor;
                        c.backgroundColor = p.backgroundColor;
                    }

            if (dayVolume) dayVolume.enabled = mode == Mode.Day;
            if (nightVolume) nightVolume.enabled = mode == Mode.Night;
            if (nightOnlyLights) nightOnlyLights.SetActive(p.nightLightsOn);
            if (setLamps && sandyLights) sandyLights.SetState(p.sandyLampsOn);
        }

        /// <summary>Hanya lampu Treedome; lingkungan (skybox, matahari, ambient, fog) sepenuhnya milik scene utama.</summary>
        private void ApplyLocal(Mode mode, bool setLamps)
        {
            Current = mode;
            var p = mode == Mode.Day ? day : night;
            if (nightOnlyLights) nightOnlyLights.SetActive(p.nightLightsOn);
            if (setLamps && sandyLights) sandyLights.SetState(p.sandyLampsOn);
        }

        private void ApplyAmbient(Mode mode)
        {
            bool d = mode == Mode.Day;
            Color sky = d ? followDaySky : followNightSky, eq = d ? followDayEquator : followNightEquator, gr = d ? followDayGround : followNightGround;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = eq;
            RenderSettings.ambientGroundColor = gr;
            Color sl = sky.linear, el = eq.linear, gl = gr.linear;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight((sl + el * 2f + gl) * 0.25f);
            sh.AddDirectionalLight(Vector3.up, (sl - gl) * 0.5f, 1f);
            RenderSettings.ambientProbe = sh;
        }
    }
}
