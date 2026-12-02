using UnityEngine;
using UnityEngine.Rendering;

namespace BikiniBottom
{
    /// <summary>
    /// Dua suasana lighting: Siang (kebiruan) dan Malam (lampu lokal menyala).
    /// Tekan N saat Play untuk berganti. Scene Sandy_Day / Sandy_Night memakai startMode berbeda.
    /// </summary>
    [ExecuteAlways]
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

        public static Mode Current { get; private set; }

        private void OnEnable() => Apply(startMode, Application.isPlaying);

        private void Update()
        {
            if (Application.isPlaying && InputCompat.KeyDown(KeyCode.N))
                Apply(Current == Mode.Day ? Mode.Night : Mode.Day, true);
        }

        public void Apply(Mode mode, bool setLamps)
        {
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
    }
}
