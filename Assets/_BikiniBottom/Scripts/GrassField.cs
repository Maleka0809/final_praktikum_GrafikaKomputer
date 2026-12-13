using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BikiniBottom
{
    /// <summary>
    /// Menggambar ribuan rumpun rumput 3D (mesh dari project tim) dengan GPU instancing
    /// (Graphics.RenderMeshInstanced): tidak ada GameObject per rumpun, 1 draw call per sel per mesh.
    /// Rumpun dikelompokkan per sel grid supaya sel di luar pandangan kamera di-cull.
    /// Juga mengirim posisi pemain ke shader (_GrassPusher) agar rumput tersibak saat dilewati.
    /// </summary>
    [ExecuteAlways]
    public class GrassField : MonoBehaviour
    {
        [System.Serializable]
        public class Cell
        {
            public int meshIndex;
            public Bounds bounds;            // lokal terhadap GrassField
            public Matrix4x4[] matrices;     // lokal terhadap GrassField
            [System.NonSerialized] public Matrix4x4[] world;
            [System.NonSerialized] public Bounds worldBounds;
        }

        [SerializeField] private Mesh[] meshes;
        [SerializeField] private Material material;
        [SerializeField] private List<Cell> cells = new List<Cell>();
        [SerializeField, Tooltip("Rumput menerima bayangan, tetapi tidak menghasilkan bayangan (optimasi)")]
        private bool receiveShadows = true;

        private static readonly int PusherId = Shader.PropertyToID("_GrassPusher");
        private Transform pusher;
        private Matrix4x4 cachedL2W;
        private bool cacheValid;

        private void OnEnable() => cacheValid = false;

        private void RefreshWorld()
        {
            var l2w = transform.localToWorldMatrix;
            if (cacheValid && l2w == cachedL2W) return;
            foreach (var c in cells)
            {
                if (c.matrices == null) continue;
                if (c.world == null || c.world.Length != c.matrices.Length) c.world = new Matrix4x4[c.matrices.Length];
                for (int i = 0; i < c.matrices.Length; i++) c.world[i] = l2w * c.matrices[i];
                var b = new Bounds(l2w.MultiplyPoint3x4(c.bounds.center), Vector3.zero);
                var e = c.bounds.extents;
                for (int k = 0; k < 8; k++)
                    b.Encapsulate(l2w.MultiplyPoint3x4(c.bounds.center + Vector3.Scale(e, new Vector3(k & 1, (k >> 1) & 1, (k >> 2) & 1) * 2f - Vector3.one)));
                c.worldBounds = b;
            }
            cachedL2W = l2w;
            cacheValid = true;
        }

        public int InstanceCount
        {
            get { int n = 0; foreach (var c in cells) n += c.matrices.Length; return n; }
        }

        private bool materialInstanced;

        /// <summary>Salinan material khusus runtime (dipakai GrassGust) supaya aset material tidak berubah.</summary>
        public Material InstanceMaterial()
        {
            if (!materialInstanced && material != null)
            {
                material = new Material(material) { name = material.name + " (runtime)" };
                materialInstanced = true;
            }
            return material;
        }

        public void SetData(Mesh[] m, Material mat, List<Cell> c)
        {
            meshes = m;
            material = mat;
            cells = c;
            cacheValid = false;
        }

        private void Update()
        {
            if (material == null || meshes == null) return;
            if (Application.isPlaying)
            {
                if (pusher == null)
                {
                    var cc = FindAnyObjectByType<CharacterController>();
                    if (cc) pusher = cc.transform;
                }
                Shader.SetGlobalVector(PusherId, pusher ? new Vector4(pusher.position.x, pusher.position.y, pusher.position.z, 1f) : Vector4.zero);
            }
            else Shader.SetGlobalVector(PusherId, Vector4.zero);

            RefreshWorld();
            foreach (var c in cells)
            {
                var mesh = meshes[c.meshIndex];
                if (mesh == null || c.world == null || c.world.Length == 0) continue;
                var rp = new RenderParams(material)
                {
                    worldBounds = c.worldBounds,                      // dipakai Unity untuk culling per kamera
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = receiveShadows,
                    layer = gameObject.layer,
                };
                for (int start = 0; start < c.world.Length; start += 1023)
                    Graphics.RenderMeshInstanced(rp, mesh, 0, c.world, Mathf.Min(1023, c.world.Length - start), start);
            }
        }
    }
}
