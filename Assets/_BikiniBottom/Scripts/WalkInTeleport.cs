using UnityEngine;

namespace BikiniBottom
{
    /// <summary>Trigger di depan pintu: pemain cukup berjalan masuk (pintu harus terbuka) untuk berpindah ruangan.</summary>
    [RequireComponent(typeof(Collider))]
    public class WalkInTeleport : MonoBehaviour
    {
        [SerializeField] private TeleportInteractable teleport;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (teleport && other.GetComponent<CharacterController>()) teleport.TryWalkIn();
        }
    }
}
