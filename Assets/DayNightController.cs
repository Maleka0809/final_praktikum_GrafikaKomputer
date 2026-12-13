using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class DayNightController : MonoBehaviour
{
    [Header("Referensi Lampu")]
    public Light sunLight;          // Otomatis mengambil Directional Light
    public Light[] nightLights;     // Opsional: masukkan Point/Spot Light yang mau nyala pas malam

    [Header("Pengaturan Pagi")]
    public Color dayLightColor = new Color(1f, 0.96f, 0.85f);
    public float dayLightIntensity = 1.2f;
    public Vector3 daySunRotation = new Vector3(50f, -30f, 0f);
    public float dayAmbientIntensity = 1f;

    [Header("Pengaturan Malam")]
    public Color nightLightColor = new Color(0.25f, 0.4f, 0.8f);
    public float nightLightIntensity = 0.2f;
    public Vector3 nightSunRotation = new Vector3(20f, 150f, 0f);
    public float nightAmbientIntensity = 0.25f;

    [Header("Warna Langit Malam (Skybox)")]
    public Color nightSkyTint = new Color(0.45f, 0.55f, 0.9f);
    [Range(0.05f, 1f)]
    public float nightSkyBrightness = 0.25f;

    [Header("Transisi")]
    public float transitionSpeed = 1.5f;
    public bool isNight = false;

    private float blend = 0f; // 0 = Pagi, 1 = Malam
    private Material runtimeSkybox;
    private bool hasAppliedNightLightsState = false;
    private bool lastNightLightsState = false;

    [SerializeField, HideInInspector] private Material cachedSkyboxAsset;
    [SerializeField, HideInInspector] private bool hasCachedOriginalSkybox = false;
    [SerializeField, HideInInspector] private Color originalSkyTint = new Color(0.5f, 0.5f, 0.5f);
    [SerializeField, HideInInspector] private float originalSkyExposure = 1f;

#if UNITY_EDITOR
    private bool editPreviewQueued = false;
#endif

    void Start()
    {
        if (sunLight == null)
            sunLight = GetComponent<Light>();

        // Buat salinan Skybox khusus saat Play supaya aset aslinya tidak berubah permanen
        if (RenderSettings.skybox != null)
        {
            CacheOriginalSkyboxIfNeeded(RenderSettings.skybox);
            runtimeSkybox = new Material(RenderSettings.skybox);
            RenderSettings.skybox = runtimeSkybox;
        }

        blend = isNight ? 1f : 0f;
        hasAppliedNightLightsState = false;
        ApplyLighting(blend);
        DynamicGI.UpdateEnvironment();
    }

    void OnDestroy()
    {
        if (Application.isPlaying && runtimeSkybox != null)
        {
            if (cachedSkyboxAsset != null && RenderSettings.skybox == runtimeSkybox)
                RenderSettings.skybox = cachedSkyboxAsset;

            Destroy(runtimeSkybox);
            runtimeSkybox = null;
        }
    }

    void Update()
    {
        var kb = Keyboard.current;
        // Tekan tombol T untuk ganti Pagi <-> Malam
        bool togglePressed = kb != null ? kb.tKey.wasPressedThisFrame : Input.GetKeyDown(KeyCode.T);
        if (togglePressed)
        {
            isNight = !isNight;
        }

        float target = isNight ? 1f : 0f;
        if (!Mathf.Approximately(blend, target))
        {
            blend = Mathf.MoveTowards(blend, target, Time.deltaTime * transitionSpeed);
            ApplyLighting(blend);
        }
    }

    [ContextMenu("Preview Malam")]
    public void PreviewMalam()
    {
        ApplyPreviewState(true, recordUndo: true);
    }

    [ContextMenu("Preview Pagi")]
    public void PreviewPagi()
    {
        ApplyPreviewState(false, recordUndo: true);
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (!gameObject.scene.IsValid() || !isActiveAndEnabled)
            return;

        if (editPreviewQueued)
            return;

        editPreviewQueued = true;
        EditorApplication.delayCall += () =>
        {
            editPreviewQueued = false;
            if (this == null || Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (!gameObject.scene.IsValid())
                return;

            ApplyPreviewState(isNight, recordUndo: false);
        };
    }
#endif

    void ApplyPreviewState(bool night, bool recordUndo)
    {
        if (sunLight == null)
            sunLight = GetComponent<Light>();

#if UNITY_EDITOR
        if (recordUndo && !Application.isPlaying)
        {
            Undo.RecordObject(this, night ? "Preview Malam" : "Preview Pagi");
            if (sunLight != null)
            {
                Undo.RecordObject(sunLight, night ? "Preview Malam" : "Preview Pagi");
                Undo.RecordObject(sunLight.transform, night ? "Preview Malam" : "Preview Pagi");
            }
            if (nightLights != null)
            {
                foreach (Light l in nightLights)
                {
                    if (l != null)
                        Undo.RecordObject(l, night ? "Preview Malam" : "Preview Pagi");
                }
            }
        }
#endif

        isNight = night;
        blend = night ? 1f : 0f;
        hasAppliedNightLightsState = false;
        ApplyLighting(blend);

        DynamicGI.UpdateEnvironment();

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            EditorUtility.SetDirty(this);
            if (sunLight != null)
            {
                EditorUtility.SetDirty(sunLight);
                EditorUtility.SetDirty(sunLight.transform);
            }
            if (nightLights != null)
            {
                foreach (Light l in nightLights)
                {
                    if (l != null) EditorUtility.SetDirty(l);
                }
            }
            SceneView.RepaintAll();
        }
#endif
    }

    void CacheOriginalSkyboxIfNeeded(Material skybox)
    {
        if (skybox == null) return;
        if (hasCachedOriginalSkybox && cachedSkyboxAsset == skybox) return;

        cachedSkyboxAsset = skybox;
        if (skybox.HasProperty("_Tint"))
            originalSkyTint = skybox.GetColor("_Tint");
        else if (skybox.HasProperty("_SkyTint"))
            originalSkyTint = skybox.GetColor("_SkyTint");
        else
            originalSkyTint = new Color(0.5f, 0.5f, 0.5f);

        if (skybox.HasProperty("_Exposure"))
            originalSkyExposure = skybox.GetFloat("_Exposure");
        else
            originalSkyExposure = 1f;

        hasCachedOriginalSkybox = true;
    }

    void ApplyLighting(float t)
    {
        if (sunLight == null)
            sunLight = GetComponent<Light>();

        if (sunLight != null)
        {
            sunLight.color = Color.Lerp(dayLightColor, nightLightColor, t);
            sunLight.intensity = Mathf.Lerp(dayLightIntensity, nightLightIntensity, t);
            sunLight.transform.rotation = Quaternion.Slerp(
                Quaternion.Euler(daySunRotation),
                Quaternion.Euler(nightSunRotation),
                t
            );
        }

        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.fog = false;
        RenderSettings.ambientIntensity = Mathf.Lerp(dayAmbientIntensity, nightAmbientIntensity, t);
        RenderSettings.reflectionIntensity = Mathf.Lerp(1f, 0.25f, t);

        Material activeSkybox = Application.isPlaying ? runtimeSkybox : RenderSettings.skybox;
        if (activeSkybox != null)
        {
            if (!Application.isPlaying)
                CacheOriginalSkyboxIfNeeded(activeSkybox);

            if (activeSkybox.HasProperty("_Tint"))
            {
                Color targetNightTint = originalSkyTint * nightSkyTint;
                activeSkybox.SetColor("_Tint", Color.Lerp(originalSkyTint, targetNightTint, t));
            }
            else if (activeSkybox.HasProperty("_SkyTint"))
            {
                Color targetNightTint = originalSkyTint * nightSkyTint;
                activeSkybox.SetColor("_SkyTint", Color.Lerp(originalSkyTint, targetNightTint, t));
            }

            if (activeSkybox.HasProperty("_Exposure"))
            {
                float targetNightExp = originalSkyExposure * nightSkyBrightness;
                activeSkybox.SetFloat("_Exposure", Mathf.Lerp(originalSkyExposure, targetNightExp, t));
            }
        }

        bool turnOn = t > 0.5f;
        if (nightLights != null)
        {
            foreach (Light l in nightLights)
            {
                if (l != null) l.enabled = turnOn;
            }
        }

        if (!hasAppliedNightLightsState || lastNightLightsState != turnOn)
        {
            hasAppliedNightLightsState = true;
            lastNightLightsState = turnOn;
            SyncSandyLights(turnOn);
        }
    }

    void SyncSandyLights(bool turnOn)
    {
        var refs = FindFirstObjectByType<BikiniBottom.TreedomeRefs>();
        if (refs != null)
        {
            if (refs.gardenSwitch != null)
                refs.gardenSwitch.SetState(turnOn);

            if (refs.nightAccents != null)
                refs.nightAccents.SetActive(turnOn);

            foreach (var sw in refs.GetComponentsInChildren<BikiniBottom.LightSwitch>(true))
            {
                if (sw != null && sw != refs.gardenSwitch)
                    sw.SetState(turnOn);
            }

            foreach (Transform tr in refs.GetComponentsInChildren<Transform>(true))
            {
                if (tr != null && tr.name == "LampuMalam_JellyfishFields")
                    tr.gameObject.SetActive(turnOn);
            }
        }
        else
        {
            var switches = FindObjectsByType<BikiniBottom.LightSwitch>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var sw in switches)
            {
                if (sw != null) sw.SetState(turnOn);
            }
        }
    }
}
