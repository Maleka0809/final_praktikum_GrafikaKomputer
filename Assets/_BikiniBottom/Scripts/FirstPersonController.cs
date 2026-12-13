using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Player first-person: WASD bergerak, Shift lari, Space lompat, mouse untuk arah pandang.
    /// Semua parameter penting tampil di Inspector ([SerializeField]) untuk eksperimen.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Pergerakan")]
        [SerializeField, Tooltip("Kecepatan jalan (m/s). Eksperimen: 3 vs 6")]
        private float moveSpeed = 4f;
        [SerializeField] private float sprintMultiplier = 1.8f;
        [SerializeField, Tooltip("Tinggi lompatan (m)")] private float jumpHeight = 1.2f;
        [SerializeField] private float gravity = -9.81f;

        [Header("Kamera / Mouse")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField, Tooltip("Derajat rotasi per piksel gerakan mouse")]
        private float mouseSensitivity = 0.12f;
        [SerializeField] private float maxPitch = 85f;

        private CharacterController controller;
        private float pitch;
        private float verticalVelocity;

        public float MoveSpeed => moveSpeed;
        /// <summary>Gerak dikunci (mis. saat duduk); arah pandang tetap bisa digerakkan.</summary>
        public static bool Locked { get; set; }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            Locked = false;
            if (cameraPivot == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraPivot = cam.transform;
            }
        }

        private void Start() => SetCursorLocked(true);

        private void Update()
        {
            if (InputCompat.KeyDown(KeyCode.Escape))
                SetCursorLocked(Cursor.lockState != CursorLockMode.Locked);
            if (Cursor.lockState != CursorLockMode.Locked && InputCompat.MouseLeftDown())
                SetCursorLocked(true);

            Look();
            Move();
        }

        /// <summary>Atur sudut pandang atas/bawah dari script (mis. berbaring menatap langit-langit).</summary>
        public void SetPitch(float value)
        {
            pitch = Mathf.Clamp(value, -maxPitch, maxPitch);
            if (cameraPivot != null) cameraPivot.localEulerAngles = new Vector3(pitch, 0f, 0f);
        }

        public float Pitch => pitch;

        private void Look()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;
            Vector2 d = InputCompat.MouseDelta() * mouseSensitivity;
            transform.Rotate(0f, d.x, 0f, Space.Self);
            pitch = Mathf.Clamp(pitch - d.y, -maxPitch, maxPitch);
            if (cameraPivot != null) cameraPivot.localEulerAngles = new Vector3(pitch, 0f, 0f);
        }

        private void Move()
        {
            if (Locked || !controller.enabled) return;
            float x = 0f, z = 0f;
            if (InputCompat.Key(KeyCode.W) || InputCompat.Key(KeyCode.UpArrow)) z += 1f;
            if (InputCompat.Key(KeyCode.S) || InputCompat.Key(KeyCode.DownArrow)) z -= 1f;
            if (InputCompat.Key(KeyCode.D) || InputCompat.Key(KeyCode.RightArrow)) x += 1f;
            if (InputCompat.Key(KeyCode.A) || InputCompat.Key(KeyCode.LeftArrow)) x -= 1f;

            Vector3 dir = transform.right * x + transform.forward * z;
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            float speed = moveSpeed * (InputCompat.Key(KeyCode.LeftShift) ? sprintMultiplier : 1f);

            if (controller.isGrounded)
            {
                if (verticalVelocity < 0f) verticalVelocity = -2f;
                if (InputCompat.KeyDown(KeyCode.Space))
                    verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
            verticalVelocity += gravity * Time.deltaTime;

            controller.Move((dir * speed + Vector3.up * verticalVelocity) * Time.deltaTime);
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
