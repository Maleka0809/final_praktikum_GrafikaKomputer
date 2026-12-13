using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Tekan E (atau berjalan masuk lewat WalkInTeleport) untuk pindah ke ruangan lain (masuk/keluar rumah pohon).
    /// Jika requiredOpenDoor diisi, hanya bisa dipakai saat pintu itu terbuka.
    /// Jika mapFrom/mapTo diisi, posisi & arah pandang pemain dipetakan dari pintu asal ke pintu tujuan
    /// (sama dengan pemetaan kamera portal), jadi perpindahan terlihat mulus.
    /// </summary>
    public class TeleportInteractable : Interactable
    {
        [SerializeField] private Transform destination;
        [SerializeField] private DoorToggle requiredOpenDoor;
        [SerializeField] private string prompt = "Masuk";
        [SerializeField, Tooltip("Diaktifkan sebelum pindah (mis. ruangan interior yang di-cull)")]
        private GameObject activateBeforeTeleport;
        [SerializeField, Tooltip("-1 = tidak berubah, 0 = player di luar, 1 = player di dalam rumah pohon")]
        private int setInside = -1;
        [SerializeField, Tooltip("Opsional: partikel burst di titik tujuan")] private ParticleSystem arriveBurst;
        [SerializeField, Tooltip("Frame pintu asal (forward = arah masuk)")] private Transform mapFrom;
        [SerializeField, Tooltip("Frame pintu tujuan (forward = arah masuk ke ruangan tujuan)")] private Transform mapTo;
        [SerializeField, Tooltip("Jarak di depan pintu tujuan")] private float arriveForward = 1.2f;

        private static float lastTeleport = -10f;

        public override string Prompt =>
            requiredOpenDoor != null && !requiredOpenDoor.IsOpen ? "Buka pintunya dulu" : prompt;

        public override void Interact() => Teleport();

        public void TryWalkIn()
        {
            if (Time.time - lastTeleport < 0.75f) return;   // cegah bolak-balik di trigger tujuan
            Teleport();
        }

        private void Teleport()
        {
            if (requiredOpenDoor != null && !requiredOpenDoor.IsOpen) return;
            var cc = FindAnyObjectByType<CharacterController>();
            if (cc == null) return;

            Vector3 pos;
            Quaternion rot;
            if (mapFrom && mapTo)
            {
                Vector3 local = mapFrom.InverseTransformPoint(cc.transform.position);
                local = new Vector3(Mathf.Clamp(local.x, -0.4f, 0.4f), 0.08f, arriveForward);
                pos = mapTo.TransformPoint(local);
                rot = mapTo.rotation * Quaternion.Inverse(mapFrom.rotation) * cc.transform.rotation;
                rot = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);
            }
            else if (destination)
            {
                pos = destination.position;
                rot = Quaternion.Euler(0f, destination.eulerAngles.y, 0f);
            }
            else return;

            if (activateBeforeTeleport) activateBeforeTeleport.SetActive(true);
            if (setInside >= 0) OptimizationToggle.PlayerInside = setInside == 1;
            cc.enabled = false;   // CharacterController harus dimatikan sebentar agar posisinya bisa dipindah
            cc.transform.SetPositionAndRotation(pos, rot);
            cc.enabled = true;
            lastTeleport = Time.time;
            if (arriveBurst)
            {
                arriveBurst.transform.position = pos + Vector3.up;
                arriveBurst.Play(true);
            }
        }
    }
}
