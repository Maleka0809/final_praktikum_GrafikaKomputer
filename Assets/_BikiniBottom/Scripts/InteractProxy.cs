using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Meneruskan interaksi ke Interactable lain. Dipakai jendela bundar rumah pohon: bingkai jendela di dalam
    /// ruangan membuka/menutup daun jendela yang sama (yang terpasang di sisi luar batang pohon).
    /// </summary>
    public class InteractProxy : Interactable
    {
        [SerializeField] private Interactable target;
        public override string Prompt => target ? target.Prompt : "";
        public override void Interact() { if (target) target.Interact(); }
    }
}
