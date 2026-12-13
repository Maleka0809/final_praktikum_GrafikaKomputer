using System.Collections;
using UnityEngine;
using UnityEngine.VFX;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class DutchmanSpawner : MonoBehaviour
{
    [Header("Objek Target")]
    public VisualEffect asapVFX;
    public GameObject flyingDutchman;

    [Header("Pengaturan Malam Hari")]
    [Tooltip("Otomatis terhubung ke DayNightController (tombol T) jika ada di Scene")]
    public DayNightController dayNightController;
    [Tooltip("Masukkan Directional Light (matahari) di Scene")]
    public Light matahari;
    [Tooltip("Jika intensitas lampu di bawah angka ini, dianggap malam")]
    public float batasIntensitasMalam = 0.25f;
    [Tooltip("Centang ini kalau ingin cek malam lewat script lain atau sekadar tes")]
    public bool gunakanStatusManual = false;
    public bool sedangMalam = false;

    [Header("Animasi Muncul dari Bawah")]
    public float kedalamanAwal = 5f;        // Jarak awal di bawah tanah (meter)
    public float durasiNaikAsap = 2f;       // Lama asap naik ke atas
    public float jedaSebelumDutchman = 0.5f; // Jeda setelah asap naik sebelum Dutchman menyusul
    public float durasiNaikDutchman = 2.5f; // Lama Flying Dutchman naik ke atas

    private Vector3 posisiAkhirAsap;
    private Vector3 posisiAkhirDutchman;
    private bool sudahMuncul = false;
    private bool sedangAnimasi = false;

    void Start()
    {
        // Hubungkan otomatis ke DayNightController (yang memakai tombol T untuk Pagi <-> Malam)
        if (dayNightController == null && matahari != null)
            dayNightController = matahari.GetComponent<DayNightController>();

        if (dayNightController == null)
            dayNightController = FindFirstObjectByType<DayNightController>();

        if (matahari == null && dayNightController != null)
            matahari = dayNightController.sunLight != null ? dayNightController.sunLight : dayNightController.GetComponent<Light>();

        // Simpan posisi akhir yang sudah diatur rapi di tab Scene
        if (asapVFX != null)
        {
            posisiAkhirAsap = asapVFX.transform.position;
            asapVFX.transform.position = posisiAkhirAsap - Vector3.up * kedalamanAwal;
            asapVFX.Stop();
            asapVFX.gameObject.SetActive(false);
        }

        if (flyingDutchman != null)
        {
            posisiAkhirDutchman = flyingDutchman.transform.position;
            flyingDutchman.transform.position = posisiAkhirDutchman - Vector3.up * kedalamanAwal;
            flyingDutchman.SetActive(false);
        }
    }

    void Update()
    {
        if (sedangAnimasi) return;

        if (TombolEDitekan())
        {
            if (!sudahMuncul)
            {
                if (CekApakahMalam())
                {
                    StartCoroutine(ProsesMuncul());
                }
            }
            else
            {
                StartCoroutine(ProsesHilang());
            }
        }
    }

    bool TombolEDitekan()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
            return Keyboard.current.eKey.wasPressedThisFrame;
#endif
        return Input.GetKeyDown(KeyCode.E);
    }

    bool CekApakahMalam()
    {
        if (gunakanStatusManual) return sedangMalam;

        // Jika memakai DayNightController (tombol T), langsung ikuti status malamnya
        if (dayNightController != null)
            return dayNightController.isNight;

        if (matahari == null) return true;

        // Fallback: dianggap malam jika lampu mati, redup, atau matahari sudah terbenam di bawah horizon
        bool lampuMatiAtauRedup = !matahari.gameObject.activeInHierarchy || !matahari.enabled || matahari.intensity <= batasIntensitasMalam;
        bool matahariTerbenam = matahari.transform.forward.y >= 0f;

        return lampuMatiAtauRedup || matahariTerbenam;
    }

    IEnumerator ProsesMuncul()
    {
        sedangAnimasi = true;

        // 1. Asap muncul dulu dari bawah lalu perlahan naik
        if (asapVFX != null)
        {
            Vector3 posisiAwalAsap = posisiAkhirAsap - Vector3.up * kedalamanAwal;
            asapVFX.transform.position = posisiAwalAsap;
            asapVFX.gameObject.SetActive(true);
            asapVFX.Play();
            yield return StartCoroutine(GerakPosisi(asapVFX.transform, posisiAwalAsap, posisiAkhirAsap, durasiNaikAsap));
        }

        // Jeda sebentar sebelum Flying Dutchman menyusul
        yield return new WaitForSeconds(jedaSebelumDutchman);

        // 2. Baru Flying Dutchman muncul naik dari bawah
        if (flyingDutchman != null)
        {
            Vector3 posisiAwalDutchman = posisiAkhirDutchman - Vector3.up * kedalamanAwal;
            flyingDutchman.transform.position = posisiAwalDutchman;
            flyingDutchman.SetActive(true);
            yield return StartCoroutine(GerakPosisi(flyingDutchman.transform, posisiAwalDutchman, posisiAkhirDutchman, durasiNaikDutchman));
        }

        sudahMuncul = true;
        sedangAnimasi = false;
    }

    IEnumerator ProsesHilang()
    {
        sedangAnimasi = true;

        // 1. Turunkan Flying Dutchman kembali ke bawah tanah terlebih dahulu
        if (flyingDutchman != null)
        {
            Vector3 posisiAwalDutchman = posisiAkhirDutchman - Vector3.up * kedalamanAwal;
            yield return StartCoroutine(GerakPosisi(flyingDutchman.transform, flyingDutchman.transform.position, posisiAwalDutchman, durasiNaikDutchman));
        }

        // Jeda singkat sebelum asap ikut turun
        yield return new WaitForSeconds(jedaSebelumDutchman);

        // 2. Turunkan asap ke bawah tanah
        if (asapVFX != null)
        {
            Vector3 posisiAwalAsap = posisiAkhirAsap - Vector3.up * kedalamanAwal;
            yield return StartCoroutine(GerakPosisi(asapVFX.transform, asapVFX.transform.position, posisiAwalAsap, durasiNaikAsap));
            asapVFX.Stop();
        }

        // 3. Setelah keduanya selesai turun, nonaktifkan keduanya
        if (flyingDutchman != null)
            flyingDutchman.SetActive(false);

        if (asapVFX != null)
            asapVFX.gameObject.SetActive(false);

        sudahMuncul = false;
        sedangAnimasi = false;
    }

    IEnumerator GerakPosisi(Transform target, Vector3 posisiAwal, Vector3 posisiTujuan, float durasi)
    {
        if (durasi <= 0f)
        {
            target.position = posisiTujuan;
            yield break;
        }

        float waktu = 0f;

        while (waktu < durasi)
        {
            waktu += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(waktu / durasi)); // Gerak halus (pelan di awal & akhir)
            target.position = Vector3.Lerp(posisiAwal, posisiTujuan, t);
            yield return null;
        }

        target.position = posisiTujuan;
    }
}
