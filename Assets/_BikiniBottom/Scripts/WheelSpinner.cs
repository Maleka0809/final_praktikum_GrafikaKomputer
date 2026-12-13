using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Roda lari: tekan E untuk memutar / menghentikan. Roda berakselerasi pelan sampai kecepatan penuh lalu
    /// melambat bertahap saat dihentikan (bukan langsung diam). Burst partikel saat dinyalakan.
    /// </summary>
    public class WheelSpinner : Interactable
    {
        [SerializeField, Tooltip("Pivot di poros roda (anaknya = bagian roda yang berputar)")] private Transform rotor;
        [SerializeField, Tooltip("Sumbu putar (world)")] private Vector3 axis = Vector3.right;
        [SerializeField, Tooltip("Kecepatan maksimum (derajat/detik)")] private float maxSpeed = 140f;
        [SerializeField, Tooltip("Percepatan (derajat/detik^2)")] private float acceleration = 70f;
        [SerializeField, Tooltip("Perlambatan saat dihentikan (derajat/detik^2)")] private float deceleration = 45f;
        [SerializeField] private ParticleSystem burst;

        private bool running;
        private float speed;

        public bool IsRunning => running;
        public float Speed => speed;
        public override string Prompt => running ? "Hentikan roda lari" : "Putar roda lari";

        public override void Interact()
        {
            running = !running;
            if (running && burst) burst.Play(true);
        }

        private void Update()
        {
            float target = running ? maxSpeed : 0f;
            speed = Mathf.MoveTowards(speed, target, (running ? acceleration : deceleration) * Time.deltaTime);
            if (rotor && speed > 0.01f) rotor.Rotate(axis, speed * Time.deltaTime, Space.World);
        }
    }
}
