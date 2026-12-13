using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Duduk di bangku meja piknik: tekan E pada bangku/meja -> pemain duduk di kursi terdekat menghadap meja
    /// (gerak dikunci, kamera turun, tetap bisa melihat sekeliling). Tekan E lagi untuk berdiri.
    /// Transisi duduk/berdiri dianimasikan halus.
    /// </summary>
    public class SeatInteractable : Interactable
    {
        [SerializeField, Tooltip("Titik duduk (permukaan dudukan, world)")] private Vector3[] seats;
        [SerializeField, Tooltip("Arah hadap saat duduk: menghadap titik ini (meja)")] private Vector3 faceTarget;
        [SerializeField, Tooltip("Kamera turun sebanyak ini saat duduk (m)")] private float cameraDrop = 0.75f;
        [SerializeField] private float transition = 0.6f;
        [SerializeField] private string seatName = "bangku";

        public static SeatInteractable Current { get; private set; }

        private CharacterController cc;
        private Transform camPivot;
        private Vector3 standPos, camLocal;
        private Vector3 fromPos, toPos;
        private Quaternion fromRot, toRot;
        private float fromDrop, toDrop, t = 1f;
        private bool sitting;

        public override string Prompt => sitting ? "Berdiri dari " + seatName : "Duduk di " + seatName;

        public override void Interact()
        {
            if (cc == null)
            {
                cc = FindAnyObjectByType<CharacterController>();
                if (cc == null) return;
                var cam = cc.GetComponentInChildren<Camera>();
                camPivot = cam ? cam.transform : null;
                if (camPivot) camLocal = camPivot.localPosition;
            }
            if (!sitting) Sit(); else Stand();
        }

        private void Sit()
        {
            if (Current != null && Current != this) return;
            if (seats == null || seats.Length == 0) return;
            Vector3 p = cc.transform.position, best = seats[0];
            foreach (var s in seats) if ((s - p).sqrMagnitude < (best - p).sqrMagnitude) best = s;
            standPos = p;
            var look = faceTarget - best; look.y = 0f;
            Begin(best, look.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(look) : cc.transform.rotation, cameraDrop);
            sitting = true;
            Current = this;
            FirstPersonController.Locked = true;
            cc.enabled = false;
        }

        private void Stand()
        {
            Begin(standPos, cc.transform.rotation, 0f);
            sitting = false;
        }

        private void Begin(Vector3 pos, Quaternion rot, float drop)
        {
            fromPos = cc.transform.position; toPos = pos;
            fromRot = cc.transform.rotation; toRot = rot;
            fromDrop = camPivot ? camLocal.y - camPivot.localPosition.y : 0f; toDrop = drop;
            t = 0f;
        }

        private void Update()
        {
            if (t >= 1f || cc == null) return;
            t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.05f, transition));
            float e = t * t * (3f - 2f * t);
            cc.transform.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, e), Quaternion.Slerp(fromRot, toRot, e));
            if (camPivot) camPivot.localPosition = camLocal - Vector3.up * Mathf.Lerp(fromDrop, toDrop, e);
            if (t >= 1f && !sitting)
            {
                cc.enabled = true;
                FirstPersonController.Locked = false;
                Current = null;
            }
        }

        private void OnDisable()
        {
            if (Current == this) { Current = null; FirstPersonController.Locked = false; }
        }
    }
}
