using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class SnapSplineToTerrain : MonoBehaviour
{
    public float heightOffset = 0.1f; // Sedikit di atas pasir biar tidak kedip-kedip

    [ContextMenu("Snap ke Terrain")]
    public void SnapToTerrain()
    {
        SplineContainer container = GetComponent<SplineContainer>();
        if (container == null) return;

        int snappedKnots = SnapContainerToTerrain(container, heightOffset);
        Debug.Log($"[SnapSplineToTerrain] {gameObject.name}: {snappedKnots} titik jalan ditempelkan ke Terrain.", this);
    }

    public static int SnapContainerToTerrain(SplineContainer container, float heightOffset)
    {
        if (container == null) return 0;

        Terrain[] terrains = Terrain.activeTerrains;
        if (terrains == null || terrains.Length == 0)
        {
            terrains = FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        }

        if (terrains == null || terrains.Length == 0)
        {
            Debug.LogWarning("[SnapSplineToTerrain] Tidak ditemukan objek Terrain aktif di scene.");
            return 0;
        }

#if UNITY_EDITOR
        Undo.RecordObject(container, "Snap Spline ke Terrain");
#endif

        int snappedCount = 0;
        for (int s = 0; s < container.Splines.Count; s++)
        {
            Spline spline = container.Splines[s];
            for (int i = 0; i < spline.Count; i++)
            {
                BezierKnot knot = spline[i];
                Vector3 worldPos = container.transform.TransformPoint((Vector3)knot.Position);

                if (TryGetTerrainHeight(terrains, worldPos, out float groundY))
                {
                    worldPos.y = groundY + heightOffset;
                    knot.Position = (float3)container.transform.InverseTransformPoint(worldPos);
                    spline.SetKnot(i, knot);
                    snappedCount++;
                }
            }
        }

        container.gameObject.SendMessage("LoftAllRoads", SendMessageOptions.DontRequireReceiver);

#if UNITY_EDITOR
        EditorUtility.SetDirty(container);
#endif

        return snappedCount;
    }

    private static bool TryGetTerrainHeight(Terrain[] terrains, Vector3 worldPos, out float height)
    {
        foreach (Terrain t in terrains)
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

#if UNITY_EDITOR
    [MenuItem("Tools/Snap Semua Spline ke Terrain")]
    public static void SnapAllSplinesInScene()
    {
        SplineContainer[] containers = FindObjectsByType<SplineContainer>(FindObjectsSortMode.None);
        if (containers == null || containers.Length == 0)
        {
            Debug.LogWarning("[SnapSplineToTerrain] Tidak ditemukan objek SplineContainer di scene.");
            return;
        }

        int totalKnots = 0;
        foreach (SplineContainer container in containers)
        {
            SnapSplineToTerrain comp = container.GetComponent<SnapSplineToTerrain>();
            float offset = comp != null ? comp.heightOffset : 0.1f;
            totalKnots += SnapContainerToTerrain(container, offset);
        }

        Debug.Log($"[SnapSplineToTerrain] Selesai! {containers.Length} objek Spline ({totalKnots} titik) berhasil ditempelkan ke Terrain.");
    }
#endif
}
