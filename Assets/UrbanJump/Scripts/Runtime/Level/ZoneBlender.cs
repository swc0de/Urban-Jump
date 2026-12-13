using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace UrbanJump
{
    /// <summary>
    /// Drives the weather and the storm-to-night change as the player moves through the transition tunnel.
    ///
    /// Progress t is the player's position projected onto the tunnel axis (0 at the entrance,
    /// 1 at the exit). It drives:
    ///   - the night Volume's weight (the storm volume stays at weight 1 underneath; night has higher
    ///     priority, so weight t lerps every overridden parameter: sky, fog, grade, exposure...)
    ///   - rain and lightning outside the tunnel (both ends: the storm carries on into the night)
    ///   - the single directional light: diffuse overcast daylight to a pale moon (rotation,
    ///     colour and intensity; the swap is hidden while you're inside the tunnel).
    ///
    /// Before the tunnel it also runs the storm: rain that follows the player and lightning
    /// flashes that briefly multiply the key light (which lights the volumetric clouds too).
    ///
    /// Test lighting (F3, see GameBootstrap): a temporary clear-day mode for testing movement.
    /// It turns on a top-priority volume (blue gradient sky, no fog or clouds, fixed exposure),
    /// puts the sun high behind the player and stops the rain. Turn it off for the real look.
    /// </summary>
    [ExecuteAlways]
    public class ZoneBlender : MonoBehaviour
    {
        public Transform player;
        public Transform tunnelStart;
        public Transform tunnelEnd;
        public Volume nightVolume;
        public Light keyLight;

        [Header("Storm daylight")]
        [Tooltip("High sun hidden behind the clouds: it only gives soft, faint shadows (see the light's shadow dimmer).")]
        [FormerlySerializedAs("duskEuler")] public Vector3 dayEuler = new Vector3(52f, 160f, 0f);
        [FormerlySerializedAs("duskColor")] public Color dayColor = new Color(0.86f, 0.9f, 0.95f);
        [Tooltip("Lux. Balanced against the storm sky (gradient sky exposure 12, scene exposure EV 10.9).")]
        [FormerlySerializedAs("duskIntensity")] public float dayIntensity = 12000f;

        [Header("Storm effects")]
        [Tooltip("Rain particle system. Plays before the tunnel only (it would fall through roofs indoors).")]
        public ParticleSystem rain;
        [Tooltip("How far ahead of the player (in seconds of their movement) the rain is centred, so it fills the view at speed.")]
        public float rainLead = 0.5f;
        public bool lightning = true;
        [Tooltip("Seconds between lightning flashes (random in this range).")]
        public Vector2 lightningInterval = new Vector2(7f, 18f);
        [Tooltip("Key light multiplier at the peak of a flash.")]
        public float lightningBoost = 6f;

        [Header("Night moon")]
        [Tooltip("Behind and to the left of the run, so the faces of pillars and the giant wall you're heading toward are lit.")]
        public Vector3 nightEuler = new Vector3(35f, 30f, 0f);
        public Color nightColor = new Color(0.88f, 0.9f, 0.95f);
        [Tooltip("Lux. Stylised: far brighter than a real moon so the course reads (night exposure is EV 0.5).")]
        public float nightIntensity = 13f;

        [Header("Test lighting (F3)")]
        [Tooltip("Clear blue-sky daylight for testing movement. Toggle in play with F3.")]
        public bool brightMode = false;
        public Volume brightVolume;
        public Vector3 brightEuler = new Vector3(50f, 30f, 0f);
        public Color brightColor = new Color(1f, 0.97f, 0.92f);
        [Tooltip("Lux.")]
        public float brightIntensity = 30000f;

        [Tooltip("Override progress in edit mode to preview the blend (-1 = follow player / off).")]
        [Range(-1f, 1f)] public float previewT = -1f;

        public float Progress { get; private set; }
        public bool IsRaining => rain != null && rain.isPlaying;
        /// <summary>Raised when a lightning flash starts, with its strength (0..1). GameAudio plays the thunder.</summary>
        public event System.Action<float> LightningStruck;

        float _nextFlashTime = -1f, _flashStart = -10f, _flashAmp = 1f;
        Vector3 _lastPlayerPos;
        bool _hasLastPos;

        void LateUpdate()
        {
            float raw;
            if (previewT >= 0f) raw = previewT;
            else if (player == null || tunnelStart == null || tunnelEnd == null) raw = -1f;
            else
            {
                Vector3 a = tunnelStart.position, b = tunnelEnd.position;
                Vector3 ab = b - a;
                raw = Vector3.Dot(player.position - a, ab) / Mathf.Max(0.001f, ab.sqrMagnitude);
            }
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(raw));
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
                keyLight.transform.rotation = Quaternion.Slerp(Quaternion.Euler(dayEuler), Quaternion.Euler(nightEuler), t);
                keyLight.color = Color.Lerp(dayColor, nightColor, t);
                // Interpolate intensity in log space so the fade is perceptually even across 3 orders of magnitude.
                float li = Mathf.Lerp(Mathf.Log(Mathf.Max(0.001f, dayIntensity)), Mathf.Log(Mathf.Max(0.001f, nightIntensity)), t);
                // The storm carries on after the tunnel: lightning everywhere except inside it.
                keyLight.intensity = Mathf.Exp(li) * LightningFactor(OutsideWeight(raw));
            }

            // Rain before and after the tunnel (it would fall through the roof inside).
            UpdateRain(Application.isPlaying && !brightMode && (raw < 0f || raw > 1.02f));
        }

        /// <summary>1 outside the tunnel (before or after it), fading to 0 just inside each end.</summary>
        static float OutsideWeight(float raw)
        {
            if (raw <= 0f || raw >= 1f) return 1f;
            return Mathf.Clamp01(1f - Mathf.Min(raw, 1f - raw) * 8f);
        }

        /// <summary>Key light multiplier from lightning; 1 when no flash is happening.</summary>
        float LightningFactor(float stormWeight)
        {
            if (!Application.isPlaying || !lightning || stormWeight <= 0.01f) return 1f;

            float now = Time.time;
            if (_nextFlashTime < 0f) _nextFlashTime = now + Random.Range(3f, lightningInterval.x);
            if (now >= _nextFlashTime)
            {
                _flashStart = now;
                _flashAmp = Random.Range(0.55f, 1f);
                LightningStruck?.Invoke(_flashAmp * stormWeight);
                _nextFlashTime = now + Random.Range(lightningInterval.x, Mathf.Max(lightningInterval.x, lightningInterval.y));
            }

            // Three quick pulses with sharp attack and short decay: the stutter of real lightning.
            float tau = now - _flashStart;
            if (tau > 0.8f) return 1f;
            float f = Pulse(tau, 0f, 0.07f, 1f) + Pulse(tau, 0.13f, 0.05f, 0.6f) + Pulse(tau, 0.3f, 0.16f, 0.85f);
            return 1f + lightningBoost * _flashAmp * Mathf.Min(1f, f) * stormWeight;
        }

        static float Pulse(float tau, float start, float decay, float amp)
        {
            if (tau < start) return 0f;
            return amp * Mathf.Exp(-(tau - start) / decay);
        }

        void UpdateRain(bool wanted)
        {
            if (rain == null) return;

            if (player != null)
            {
                Vector3 p = player.position;
                Vector3 vel = Vector3.zero;
                if (_hasLastPos && Time.deltaTime > 0f) vel = (p - _lastPlayerPos) / Time.deltaTime;
                // Ignore teleports (restart / respawn).
                if (vel.sqrMagnitude > 60f * 60f) vel = Vector3.zero;
                _lastPlayerPos = p;
                _hasLastPos = true;
                vel.y = 0f;
                rain.transform.position = p + Vector3.up * 14f + vel * rainLead;
            }

            if (!Application.isPlaying) return;
            if (wanted && !rain.isPlaying) rain.Play(true);
            else if (!wanted && rain.isPlaying) rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
