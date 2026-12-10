using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Scene-level settings: physics tick rate, frame pacing and the F2 quality toggle.
    ///
    /// The quality toggle switches a high-priority "Low Quality" volume that turns off volumetric
    /// fog and lowers SSAO, and disables the local volumetric fog objects. Volumetrics and AO are
    /// the two most expensive effects in the scene.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class GameBootstrap : MonoBehaviour
    {
        [Tooltip("Physics/movement tick rate. 100 Hz gives tight, low-latency movement; the camera interpolates between ticks.")]
        public int physicsRate = 100;
        [Tooltip("-1 = uncapped (vsync decides).")]
        public int targetFrameRate = -1;
        [Tooltip("Volume that disables volumetric fog / reduces AO. Enabled when quality is Low.")]
        public GameObject lowQualityVolume;
        [Tooltip("Local volumetric fog objects (fog sea, tunnel haze) to disable in Low quality.")]
        public GameObject[] volumetricObjects;
        public bool startHighQuality = true;

        public PlayerInputHandler input;
        public bool HighQuality { get; private set; }

        const string QualityKey = "UrbanJump.HighQuality";

        void Awake()
        {
            Time.fixedDeltaTime = 1f / Mathf.Max(30, physicsRate);
            Time.maximumDeltaTime = 0.1f;
            Application.targetFrameRate = targetFrameRate;
            SetQuality(PlayerPrefs.GetInt(QualityKey, startHighQuality ? 1 : 0) == 1);
        }

        void Update()
        {
            if (input != null && input.QualityPressedThisFrame)
            {
                SetQuality(!HighQuality);
                PlayerPrefs.SetInt(QualityKey, HighQuality ? 1 : 0);
            }
        }

        public void SetQuality(bool high)
        {
            HighQuality = high;
            if (lowQualityVolume != null) lowQualityVolume.SetActive(!high);
            if (volumetricObjects != null)
                foreach (var go in volumetricObjects)
                    if (go != null) go.SetActive(high);
        }
    }
}
