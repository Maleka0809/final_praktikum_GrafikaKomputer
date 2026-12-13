using UnityEngine;

[ExecuteAlways]
public class DutchmanRimLight : MonoBehaviour
{
    public enum JenisLampu { Point, Spot }

    [Header("Pengaturan Lampu")]
    public JenisLampu jenisLampu = JenisLampu.Point;
    public float range = 50f;
    public float intensity = 300f;
    [Range(1f, 179f)] public float spotAngle = 120f;

    [Header("Posisi Lampu")]
    [Tooltip("Biarkan TIDAK tercentang supaya RimGlow_AutoLight bisa digeser bebas pakai Move Tool (W) di Scene")]
    public bool kunciPosisiOtomatis = false;
    public Vector3 posisiOffset = new Vector3(0f, 3f, 0f);
    public Vector3 rotasiLampu = new Vector3(90f, 0f, 0f);

    [Header("Sinkronisasi Shader DutchmanRimGlow")]
    public bool ambilWarnaDariShader = true;
    public Color warnaManual = Color.yellow;
    public bool matikanBayangan = true;

    private const string NAMA_LAMPU = "RimGlow_AutoLight";
    private Light lampuChild;
    private Renderer[] daftarRenderer;

    void Reset()
    {
        SegarkanRenderer();
        PastikanLampuAda();
        PosisikanKeTengahMesh();
        SinkronkanLampu();
    }

    void OnEnable()
    {
        SegarkanRenderer();
        PastikanLampuAda();
        SinkronkanLampu();
    }

    void Update()
    {
        if (lampuChild == null)
        {
            Transform existing = transform.Find(NAMA_LAMPU);
            if (existing != null) lampuChild = existing.GetComponent<Light>();
        }

        if (!Application.isPlaying || daftarRenderer == null || daftarRenderer.Length == 0)
        {
            SegarkanRenderer();
        }

        if (lampuChild != null)
        {
            SinkronkanLampu();
        }
    }

    void SegarkanRenderer()
    {
        daftarRenderer = GetComponentsInChildren<Renderer>();
    }

    [ContextMenu("Buat / Perbarui Lampu")]
    public void PastikanLampuAda()
    {
        Transform existing = transform.Find(NAMA_LAMPU);
        if (existing == null)
        {
            GameObject lightObj = new GameObject(NAMA_LAMPU);
            lightObj.transform.SetParent(transform, false);
            lampuChild = lightObj.AddComponent<Light>();
            PosisikanKeTengahMesh();
        }
        else
        {
            lampuChild = existing.GetComponent<Light>();
            if (lampuChild == null) lampuChild = existing.gameObject.AddComponent<Light>();
        }
    }

    [ContextMenu("Posisikan ke Tengah Mesh")]
    public void PosisikanKeTengahMesh()
    {
        if (lampuChild == null) return;
        SegarkanRenderer();

        if (HitungPusatMesh(out Vector3 pusatMesh))
        {
            lampuChild.transform.position = pusatMesh + posisiOffset;
            lampuChild.transform.eulerAngles = rotasiLampu;
        }
        else
        {
            lampuChild.transform.localPosition = posisiOffset;
            lampuChild.transform.localEulerAngles = rotasiLampu;
        }
    }

    bool HitungPusatMesh(out Vector3 pusat)
    {
        Bounds gabungan = new Bounds();
        bool ketemu = false;

        if (daftarRenderer != null)
        {
            foreach (Renderer r in daftarRenderer)
            {
                if (r == null) continue;
                if (r is MeshRenderer || r is SkinnedMeshRenderer)
                {
                    if (!ketemu)
                    {
                        gabungan = r.bounds;
                        ketemu = true;
                    }
                    else
                    {
                        gabungan.Encapsulate(r.bounds);
                    }
                }
            }
        }

        pusat = ketemu ? gabungan.center : transform.position;
        return ketemu;
    }

    void SinkronkanLampu()
    {
        if (lampuChild == null) return;

        lampuChild.type = (jenisLampu == JenisLampu.Point) ? LightType.Point : LightType.Spot;
        lampuChild.range = range;
        lampuChild.intensity = intensity;
        lampuChild.spotAngle = spotAngle;
        lampuChild.shadows = matikanBayangan ? LightShadows.None : LightShadows.Soft;

        // Hanya kunci posisi kalau checkbox kunciPosisiOtomatis dicentang
        if (kunciPosisiOtomatis)
        {
            if (HitungPusatMesh(out Vector3 pusatMesh))
            {
                lampuChild.transform.position = pusatMesh + posisiOffset;
                lampuChild.transform.eulerAngles = rotasiLampu;
            }
            else
            {
                lampuChild.transform.localPosition = posisiOffset;
                lampuChild.transform.localEulerAngles = rotasiLampu;
            }
        }

        if (ambilWarnaDariShader)
        {
            bool warnaDitemukan = false;
            if (daftarRenderer != null)
            {
                foreach (Renderer r in daftarRenderer)
                {
                    if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_GlowColor"))
                    {
                        Color hdrColor = r.sharedMaterial.GetColor("_GlowColor");
                        float maxVal = Mathf.Max(hdrColor.r, Mathf.Max(hdrColor.g, hdrColor.b));
                        lampuChild.color = (maxVal > 1f)
                            ? new Color(hdrColor.r / maxVal, hdrColor.g / maxVal, hdrColor.b / maxVal, 1f)
                            : hdrColor;
                        warnaDitemukan = true;
                        break;
                    }
                }
            }

            if (!warnaDitemukan)
            {
                lampuChild.color = warnaManual;
            }
        }
        else
        {
            lampuChild.color = warnaManual;
        }
    }
}
