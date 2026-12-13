using UnityEngine;
using UnityEngine.InputSystem;

public class CameraWASD : MonoBehaviour
{
    [Header("Gerakan")]
    public float speed = 50f;
    public float runMultiplier = 2f;
    public float lookSensitivity = 0.2f;

    [Header("Ikuti Kontur Tanah (Terrain)")]
    public float heightAboveGround = 45f;  // Jarak tinggi kamera dari tanah
    public float groundSmoothSpeed = 8f;   // Kehalusan saat naik-turun gundukan

    [Header("Efek Langkah Kaki")]
    public float bobSpeed = 9f;
    public float bobAmount = 0.6f;

    private float yaw;
    private float pitch;
    private float baseY;
    private float bobTimer;
    private float currentBobOffset;

    void Start()
    {
        baseY = transform.position.y;

        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        pitch = angles.x > 180f ? angles.x - 360f : angles.x;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        // Tekan Esc untuk memunculkan kursor, Klik Kiri untuk mengunci lagi
        if (kb.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Tengok bebas pakai mouse
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 delta = mouse.delta.ReadValue() * lookSensitivity;
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, -89f, 89f);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        // Gerak mendatar WASD + Shift
        bool isRunning = kb.leftShiftKey.isPressed;
        float currentSpeed = isRunning ? speed * runMultiplier : speed;

        float h = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
        float v = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);

        Vector3 forward = transform.forward;
        forward.y = 0f;
        forward.Normalize();

        Vector3 right = transform.right;
        right.y = 0f;
        right.Normalize();

        Vector3 moveDir = right * h + forward * v;
        bool isMoving = moveDir.sqrMagnitude > 0.01f;
        if (isMoving) moveDir.Normalize();

        Vector3 pos = transform.position + moveDir * currentSpeed * Time.deltaTime;

        // Ikuti kontur semua Terrain di bawah kamera sambil menjaga jarak 45 dari tanah
        if (TryGetTerrainHeight(pos, out float groundY))
        {
            float targetY = groundY + heightAboveGround;
            baseY = Mathf.Lerp(baseY, targetY, Time.deltaTime * groundSmoothSpeed);
        }

        // Efek langkah kaki (head bobbing)
        if (isMoving)
        {
            float activeBobSpeed = isRunning ? bobSpeed * 1.4f : bobSpeed;
            bobTimer += Time.deltaTime * activeBobSpeed;
            currentBobOffset = Mathf.Sin(bobTimer) * bobAmount;
        }
        else
        {
            bobTimer = 0f;
            currentBobOffset = Mathf.Lerp(currentBobOffset, 0f, Time.deltaTime * 8f);
        }

        pos.y = baseY + currentBobOffset;
        transform.position = pos;
    }

    private bool TryGetTerrainHeight(Vector3 worldPos, out float height)
    {
        foreach (Terrain t in Terrain.activeTerrains)
        {
            if (t == null || t.terrainData == null) continue;

            Vector3 tPos = t.transform.position;
            Vector3 tSize = t.terrainData.size;

            if (worldPos.x >= tPos.x && worldPos.x <= tPos.x + tSize.x &&
                worldPos.z >= tPos.z && worldPos.z <= tPos.z + tSize.z)
            {
                height = t.SampleHeight(worldPos) + tPos.y;
                return true;
            }
        }

        height = 0f;
        return false;
    }
}