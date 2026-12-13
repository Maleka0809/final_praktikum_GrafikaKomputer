using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BikiniBottom
{
    /// <summary>
    /// Kontrol untuk demo video:
    ///  1      = kamera player, 2-5 = kamera shot (komposisi scene)
    ///  P      = post-processing ON/OFF (sudut kamera sama -> perbandingan)
    ///  F      = Depth of Field ON/OFF
    /// </summary>
    public class ViewControls : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Camera[] shotCameras;
        [SerializeField] private GameObject depthOfFieldVolume;
        [SerializeField] private bool postProcessingOn = true;

        public static bool PostOn { get; private set; } = true;
        public static bool DofOn { get; private set; }
        public static string ActiveCamera { get; private set; } = "Player";

        private void Start()
        {
            Activate(-1);
            SetPost(postProcessingOn);
            SetDof(false);
        }

        private void Update()
        {
            if (InputCompat.KeyDown(KeyCode.Alpha1)) Activate(-1);
            if (InputCompat.KeyDown(KeyCode.Alpha2)) Activate(0);
            if (InputCompat.KeyDown(KeyCode.Alpha3)) Activate(1);
            if (InputCompat.KeyDown(KeyCode.Alpha4)) Activate(2);
            if (InputCompat.KeyDown(KeyCode.Alpha5)) Activate(3);
            if (InputCompat.KeyDown(KeyCode.Alpha6)) Activate(4);    // Treedome_Demo: kamera Jellyfish Fields
            if (InputCompat.KeyDown(KeyCode.P)) SetPost(!PostOn);
            if (InputCompat.KeyDown(KeyCode.F)) SetDof(!DofOn);
        }

        private void Activate(int index)
        {
            if (shotCameras == null || index >= shotCameras.Length) index = -1;
            if (playerCamera) playerCamera.enabled = index < 0;
            for (int i = 0; shotCameras != null && i < shotCameras.Length; i++)
                if (shotCameras[i]) shotCameras[i].enabled = i == index;
            ActiveCamera = index < 0 ? "Player" : shotCameras[index].name;
        }

        private void SetPost(bool on)
        {
            PostOn = on;
            Set(playerCamera, on);
            if (shotCameras != null) foreach (var c in shotCameras) Set(c, on);
        }

        private static void Set(Camera c, bool on)
        {
            if (!c) return;
            c.GetUniversalAdditionalCameraData().renderPostProcessing = on;
        }

        private void SetDof(bool on)
        {
            DofOn = on;
            if (depthOfFieldVolume) depthOfFieldVolume.SetActive(on);
        }
    }
}
