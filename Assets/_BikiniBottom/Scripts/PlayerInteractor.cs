using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Raycast dari tengah kamera. Jika mengenai Interactable dalam jarak tertentu,
    /// tampilkan petunjuk "[E] ..." dan jalankan Interact() saat E ditekan.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField, Tooltip("Jarak maksimum interaksi (m)")] private float interactDistance = 3.5f;
        [SerializeField] private LayerMask interactMask = ~0;

        private Interactable current;
        private Camera cam;

        private void Awake() => cam = GetComponent<Camera>();

        private void Update()
        {
            current = null;
            if (cam == null || !cam.enabled) return;
            Interactable busy = SeatInteractable.Current != null ? SeatInteractable.Current : (Interactable)BedInteractable.Current;
            if (busy != null)                              // sedang duduk / tidur: E selalu = berdiri / bangun
            {
                current = busy;
                if (InputCompat.KeyDown(KeyCode.E)) current.Interact();
                return;
            }
            var ray = new Ray(transform.position, transform.forward);
            if (Physics.Raycast(ray, out var hit, interactDistance, interactMask, QueryTriggerInteraction.Collide))
                current = hit.collider.GetComponentInParent<Interactable>();

            if (current != null && InputCompat.KeyDown(KeyCode.E))
                current.Interact();
        }

        private void OnGUI()
        {
            if (cam == null || !cam.enabled) return;
            var center = new Vector2(Screen.width / 2f, Screen.height / 2f);
            GUI.Label(new Rect(center.x - 5, center.y - 11, 20, 22), "+", HudStyle.Crosshair);
            if (current == null) return;
            var r = new Rect(center.x - 200, center.y + 40, 400, 36);
            GUI.Box(r, GUIContent.none, HudStyle.Panel);
            GUI.Label(r, "[E]  " + current.Prompt, HudStyle.Prompt);
        }
    }
}
