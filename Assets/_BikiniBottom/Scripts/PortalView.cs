using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Membuat isi rumah pohon terlihat lewat pintu yang terbuka. Kamera portal ditempatkan di ruangan interior
    /// pada posisi yang sama relatif terhadap pintu dalam, seperti posisi kamera pemain relatif terhadap pintu pohon,
    /// lalu hasilnya ditampilkan di lubang pintu (shader BikiniBottom/PortalScreen, koordinat layar).
    /// Near plane miring (oblique) memotong dinding/pintu di belakang kamera portal.
    /// Kamera portal aktif sejak engsel mulai berayun (DoorToggle.OpenAmount > 0), saat pemain dekat dan lubang terlihat.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class PortalView : MonoBehaviour
    {
        [SerializeField] private Camera portalCamera;
        [SerializeField] private Renderer screen;
        [SerializeField, Tooltip("Frame di pintu pohon: forward = masuk ke batang")] private Transform outsideFrame;
        [SerializeField, Tooltip("Frame di pintu dalam: forward = masuk ke ruangan")] private Transform insideFrame;
        [SerializeField] private DoorToggle door;
        [SerializeField] private GameObject interiorRoot;
        [SerializeField] private float maxDistance = 30f;
        [SerializeField] private float clipOffset = 0.12f;

        private static readonly System.Collections.Generic.HashSet<PortalView> active = new System.Collections.Generic.HashSet<PortalView>();
        /// <summary>Ada portal yang sedang merender interior (interior harus tetap aktif).</summary>
        public static bool AnyActive => active.Count > 0;
        private void SetActive(bool on)
        {
            if (on && interiorRoot) active.Add(this); else active.Remove(this);
        }

        private RenderTexture rt;
        private Material mat;

        private void Start()
        {
            mat = screen.material;   // instance per pintu
            portalCamera.enabled = false;
        }

        private Camera Viewer()
        {
            Camera best = null;
            foreach (var c in Camera.allCameras)
            {
                if (c == portalCamera || c.targetTexture != null || !c.isActiveAndEnabled) continue;
                if (best == null || c.depth > best.depth) best = c;
            }
            return best;
        }

        private void LateUpdate()
        {
            var viewer = Viewer();
            float open = door ? door.OpenAmount : 1f;
            screen.enabled = open > 0.002f;          // pintu tertutup rapat: daun pintu saja yang terlihat
            bool want = open > 0.002f && viewer &&
                        (viewer.transform.position - screen.bounds.center).sqrMagnitude < maxDistance * maxDistance &&
                        Vector3.Dot(viewer.transform.position - outsideFrame.position, -outsideFrame.forward) > -0.05f &&
                        GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(viewer), screen.bounds);   // lubang terlihat
            SetActive(want);
            if (!want)
            {
                portalCamera.enabled = false;
                mat.SetFloat("_Active", 0f);
                return;
            }
            if (interiorRoot && !interiorRoot.activeSelf) interiorRoot.SetActive(true);

            int w = Mathf.Max(64, viewer.pixelWidth), h = Mathf.Max(64, viewer.pixelHeight);
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt) rt.Release();
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR) { name = "RT_PortalRumahPohon" };
                portalCamera.targetTexture = rt;
                mat.SetTexture("_MainTex", rt);
            }

            // pindahkan pose kamera pemain dari frame luar ke frame dalam
            var vt = viewer.transform;
            Vector3 localPos = outsideFrame.InverseTransformPoint(vt.position);
            Quaternion localRot = Quaternion.Inverse(outsideFrame.rotation) * vt.rotation;
            portalCamera.transform.SetPositionAndRotation(insideFrame.TransformPoint(localPos), insideFrame.rotation * localRot);
            portalCamera.fieldOfView = viewer.fieldOfView;
            portalCamera.aspect = viewer.aspect;
            portalCamera.nearClipPlane = viewer.nearClipPlane;
            portalCamera.farClipPlane = viewer.farClipPlane;
            portalCamera.ResetProjectionMatrix();

            // near plane miring tepat di belakang pintu dalam
            var plane = insideFrame.forward;
            var p = insideFrame.position + plane * clipOffset;
            var w2c = portalCamera.worldToCameraMatrix;
            Vector3 cp = w2c.MultiplyPoint(p);
            Vector3 cn = w2c.MultiplyVector(plane).normalized;   // normal menjauhi kamera (ke dalam ruangan)
            var clip = new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn));
            if (cp.z < 0f) portalCamera.projectionMatrix = portalCamera.CalculateObliqueMatrix(clip);

            portalCamera.enabled = true;
            mat.SetFloat("_Active", 1f);
        }

        private void OnDisable()
        {
            SetActive(false);
            if (portalCamera) portalCamera.enabled = false;
        }

        private void OnDestroy()
        {
            if (rt) rt.Release();
        }
    }
}
