using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Interaksi rumput Jellyfish Fields:
    /// - Pasif: rumput tersibak saat pemain berjalan melewatinya (shader GrassWind + GrassField).
    /// - E (melihat tanah berumput): "tiup arus" — angin &amp; hembusan rumput naik kuat beberapa detik lalu tenang lagi,
    ///   disertai gelembung. Dipasang pada collider bukit Jellyfish Fields.
    /// </summary>
    public class GrassGust : Interactable
    {
        [SerializeField] private GrassField field;
        [SerializeField] private ParticleSystem burst;
        [SerializeField] private float duration = 4f;
        [SerializeField] private float extraWind = 1.1f;
        [SerializeField] private float extraGust = 1.3f;
        [SerializeField] private float burstDistance = 20f;

        private static readonly int WindId = Shader.PropertyToID("_WindStrength");
        private static readonly int GustId = Shader.PropertyToID("_GustStrength");
        private static readonly int SpeedId = Shader.PropertyToID("_WindSpeed");
        private Material mat;
        private float baseWind, baseGust, baseSpeed;
        private float t = -1f;

        public override string Prompt => t >= 0f ? "Rumput bergoyang..." : "Tiup arus laut (rumput bergoyang)";

        public override void Interact()
        {
            if (field == null) return;
            if (mat == null)
            {
                mat = field.InstanceMaterial();
                baseWind = mat.GetFloat(WindId);
                baseGust = mat.GetFloat(GustId);
                baseSpeed = mat.GetFloat(SpeedId);
            }
            t = 0f;
            FieldHud.Show("Wuusss! Arus laut meniup rumput Jellyfish Fields.", 2.5f);
            var cam = Camera.main;
            if (burst && cam)
            {
                burst.transform.position = cam.transform.position + cam.transform.forward * burstDistance;
                burst.Emit(60);
            }
        }

        private void Update()
        {
            if (t < 0f || mat == null) return;
            t += Time.deltaTime;
            float k = t >= duration ? 0f : Mathf.Sin(Mathf.PI * t / duration);
            mat.SetFloat(WindId, baseWind + extraWind * k);
            mat.SetFloat(GustId, baseGust + extraGust * k);
            mat.SetFloat(SpeedId, baseSpeed * (1f + 0.8f * k));
            if (t >= duration) t = -1f;
        }
    }
}
