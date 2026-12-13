using UnityEngine;

namespace BikiniBottom
{
    /// <summary>Data titik penting prefab Treedome (dipakai builder scene & sistem optimasi).</summary>
    public class TreedomeRefs : MonoBehaviour
    {
        public Light[] minorShadowLights;
        public LightSwitch gardenSwitch;
        public GameObject nightAccents;
        public Vector3 spawn, trunkCenter, doorCenter, doorOutward, airlockCenter;
    }
}
