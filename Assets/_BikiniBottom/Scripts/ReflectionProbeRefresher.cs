using UnityEngine;

namespace BikiniBottom
{
    /// <summary>
    /// Reflection probe kubah (mode Realtime, refresh "Via Scripting"): dirender ulang hanya saat
    /// suasana siang/malam berganti, bukan setiap frame (hemat performa, pantulan kaca & logam tetap sesuai).
    /// </summary>
    [RequireComponent(typeof(ReflectionProbe))]
    public class ReflectionProbeRefresher : MonoBehaviour
    {
        private ReflectionProbe probe;
        private DayNightController.Mode last;
        private bool done;

        private void Start()
        {
            probe = GetComponent<ReflectionProbe>();
            Refresh();
        }

        private void LateUpdate()
        {
            if (!done || DayNightController.Current != last) Refresh();
        }

        private void Refresh()
        {
            last = DayNightController.Current;
            done = true;
            if (probe) probe.RenderProbe();
        }
    }
}
