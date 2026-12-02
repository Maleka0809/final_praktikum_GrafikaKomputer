using UnityEngine;

namespace BikiniBottom
{
    /// <summary>Dasar semua objek yang bisa diinteraksi dengan tombol E.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public abstract string Prompt { get; }
        public abstract void Interact();
    }
}
