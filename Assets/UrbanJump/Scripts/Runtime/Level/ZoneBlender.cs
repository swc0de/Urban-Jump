using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanJump
{
    /// <summary>
    /// Blends the dusk zone into the night zone as the player moves through the transition tunnel.
    ///
    /// Progress t is the player's position projected onto the tunnel axis (0 at the entrance,
    /// 1 at the exit). It drives:
    ///   - the night Volume's weight (dusk volume stays at weight 1 underneath; night has higher
    ///     priority, so weight t lerps every overridden parameter: sky, fog, grade, exposure...)
    ///   - the single directional light: low warm-pink sun to cold blue-green moon (rotation,
    ///     colour and intensity; the swap is hidden while you're inside the tunnel).
    ///
    /// Test lighting (F3, see GameBootstrap): a temporary clear-day mode for testing movement.
    /// It turns on a top-priority volume (blue gradient sky, no fog, fixed exposure) and puts the
    /// sun high behind the player. Turn it off to see the real dusk / night look.
    /// </summary>
    [ExecuteAlways]
    public class ZoneBlender : MonoBehaviour
    {
        public Transform player;
        public Transform tunnelStart;
        public Transform tunnelEnd;
        public Volume nightVolume;
        public Light keyLight;

        [Header("Dusk sun")]
        public Vector3 duskEuler = new Vector3(8f, 160f, 0f);
        public Color duskColor = new Color(1f, 0.86f, 0.76f);
        [Tooltip("Lux. A real sun's intensity: the physically based sky reddens and dims it near the horizon " +
                 "and takes its own brightness (the scene's ambient light) from it, so a weak sun means a black scene.")]
        public float duskIntensity = 80000f;

        [Header("Night moon")]
        public Vector3 nightEuler = new Vector3(38f, 120f, 0f);
        public Color nightColor = new Color(0.62f, 0.8f, 0.82f);
        [Tooltip("Lux. Stylised: brighter than a real moon so the course reads.")]
        public float nightIntensity = 6f;

        [Header("Test lighting (F3)")]
        [Tooltip("Clear blue-sky daylight for testing movement. Toggle in play with F3.")]
        public bool brightMode = true;
        public Volume brightVolume;
        public Vector3 brightEuler = new Vector3(50f, 30f, 0f);
        public Color brightColor = new Color(1f, 0.97f, 0.92f);
        [Tooltip("Lux.")]
        public float brightIntensity = 30000f;

        [Tooltip("Override progress in edit mode to preview the blend (-1 = follow player / off).")]
        [Range(-1f, 1f)] public float previewT = -1f;

        public float Progress { get; private set; }

        void LateUpdate()
        {
            float t;
            if (previewT >= 0f || player == null || tunnelStart == null || tunnelEnd == null)
            {
                t = Mathf.Max(0f, previewT);
            }
            else
            {
                Vector3 a = tunnelStart.position, b = tunnelEnd.position;
                Vector3 ab = b - a;
                t = Mathf.Clamp01(Vector3.Dot(player.position - a, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
            }
            t = Mathf.SmoothStep(0f, 1f, t);
            Progress = t;

            if (nightVolume != null) nightVolume.weight = t;
            if (brightVolume != null) brightVolume.weight = brightMode ? 1f : 0f;
            if (keyLight != null && brightMode)
            {
                keyLight.transform.rotation = Quaternion.Euler(brightEuler);
                keyLight.color = brightColor;
                keyLight.intensity = brightIntensity;
            }
            else if (keyLight != null)
            {
                keyLight.transform.rotation = Quaternion.Slerp(Quaternion.Euler(duskEuler), Quaternion.Euler(nightEuler), t);
                keyLight.color = Color.Lerp(duskColor, nightColor, t);
                // Interpolate intensity in log space so the fade is perceptually even across 3 orders of magnitude.
                float li = Mathf.Lerp(Mathf.Log(Mathf.Max(0.001f, duskIntensity)), Mathf.Log(Mathf.Max(0.001f, nightIntensity)), t);
                keyLight.intensity = Mathf.Exp(li);
            }
        }
    }
}
