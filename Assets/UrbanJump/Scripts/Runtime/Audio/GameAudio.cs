using System.Collections.Generic;
using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// All game sound, driven by the movement and world events.
    ///
    /// Footsteps, climbing breaths, the checkpoint chime and the fan are real CC0 recordings in
    /// Assets/UrbanJump/Audio (see CREDITS.md there), assigned by "Urban Jump > Build Everything".
    /// Everything else is synthesised by <see cref="ProceduralAudio"/>, which is also the fallback
    /// for any recorded clip that is missing.
    ///
    ///   - footsteps on the head-bob's down beat (so sound and camera agree), wall-run steps
    ///   - a hard breath when you climb up a ledge
    ///   - jump whoosh, landing thud scaled by impact speed, hands on ledges, wall kicks
    ///   - slide scrape loop following slide speed
    ///   - wind loop whose volume and pitch rise with speed (the main sense-of-speed cue)
    ///   - rain loop while it rains, thunder a moment after each lightning flash
    ///   - the fan's hum as a 3D sound at the fan; chimes for checkpoints and the finish
    /// </summary>
    [DefaultExecutionOrder(120)]
    public class GameAudio : MonoBehaviour
    {
        public PlayerMotor motor;
        public CameraFeel cameraFeel;
        public ZoneBlender zoneBlender;
        public SpeedrunTimer timer;
        public CheckpointSystem checkpoints;

        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [Range(0f, 1f)] public float footstepVolume = 0.55f;
        [Range(0f, 1f)] public float windVolume = 0.6f;
        [Range(0f, 1f)] public float rainVolume = 0.4f;
        [Range(0f, 1f)] public float thunderVolume = 0.9f;
        [Range(0f, 1f)] public float fanVolume = 0.8f;
        [Range(0f, 1f)] public float breathVolume = 0.6f;
        [Range(0f, 1f)] public float checkpointVolume = 0.45f;

        [Header("Recorded clips (empty = synthesised fallback)")]
        public AudioClip[] footstepClips;
        public AudioClip[] breathClips;
        public AudioClip checkpointClip;
        public AudioClip fanLoop;
        [Tooltip("Pitch of the fan recording. Below 1 makes it sound bigger and slower.")]
        [Range(0.5f, 1.5f)] public float fanPitch = 0.85f;
        [Tooltip("Minimum seconds between climbing breaths, so chained mantles don't stack up.")]
        public float breathCooldown = 1.2f;

        AudioSource _wind, _rain, _slide, _fan;
        AudioSource[] _voices, _thunderVoices;
        int _nextVoice, _nextThunder;
        float _windVol, _rainVol, _slideVol;
        float _wallStepDistance;
        Vector3 _lastFeet;
        int _lastStep = -1, _lastBreath = -1;
        float _nextBreathTime;
        readonly List<(float time, float volume, float pitch)> _pendingThunder = new List<(float, float, float)>();

        void Start()
        {
            // Pools of one-shot voices (round robin). Thunder gets its own so long rumbles aren't cut off.
            _voices = new AudioSource[16];
            for (int i = 0; i < _voices.Length; i++) _voices[i] = MakeSource("Voice" + i, null, false);
            _thunderVoices = new AudioSource[2];
            for (int i = 0; i < _thunderVoices.Length; i++) _thunderVoices[i] = MakeSource("Thunder" + i, null, false);
            _wind = MakeSource("Wind", ProceduralAudio.Wind, true);
            _rain = MakeSource("Rain", ProceduralAudio.Rain, true);
            _slide = MakeSource("Slide", ProceduralAudio.Slide, true);

            var fan = FindFirstObjectByType<RotatingFan>();
            if (fan != null)
            {
                _fan = MakeSource("FanHum", fanLoop != null ? fanLoop : ProceduralAudio.FanHum, true, fan.transform);
                if (fanLoop != null) _fan.pitch = fanPitch;
                _fan.spatialBlend = 1f;
                _fan.rolloffMode = AudioRolloffMode.Logarithmic;
                _fan.minDistance = 8f;
                _fan.maxDistance = 90f;
                _fan.dopplerLevel = 0f;
                _fan.volume = fanVolume * masterVolume;
            }

            if (motor != null)
            {
                motor.Jumped += OnJumped;
                motor.Landed += OnLanded;
                motor.Teleported += () => { _wallStepDistance = 0f; _lastFeet = motor.transform.position; };
                if (motor.Mantle != null) motor.Mantle.Started += OnMantle;
                if (motor.WallRun != null)
                {
                    motor.WallRun.Started += _ => Step(1.1f, 1.08f);
                    motor.WallRun.Kicked += (_, __) => { Step(1.2f, 0.95f); Play(ProceduralAudio.Jump, 0.5f, 0.9f); };
                }
                if (motor.Slide != null) motor.Slide.Started += () => Play(ProceduralAudio.Land, 0.35f, 1.25f);
                _lastFeet = motor.transform.position;
            }
            if (cameraFeel != null) cameraFeel.Footstep += () => Step(1f, 1f);
            if (zoneBlender != null) zoneBlender.LightningStruck += OnLightning;
            if (timer != null) timer.RunFinished += (_, pb) => Play(pb ? ProceduralAudio.FinishPB : ProceduralAudio.Finish, 0.7f, 1f);
            if (checkpoints != null) checkpoints.CheckpointReached += _ =>
            {
                if (checkpointClip != null) Play(checkpointClip, checkpointVolume, 0.9f);
                else Play(ProceduralAudio.Checkpoint, checkpointVolume * 0.8f, 1f);
            };
        }

        AudioSource MakeSource(string name, AudioClip clip, bool loop, Transform parent = null)
        {
            var go = new GameObject("Audio_" + name);
            go.transform.SetParent(parent != null ? parent : transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.loop = loop;
            src.clip = clip;
            if (loop && clip != null)
            {
                src.volume = 0f;
                src.time = Random.Range(0f, clip.length * 0.9f);
                src.Play();
            }
            return src;
        }

        void Update()
        {
            if (motor == null) return;
            float dt = Time.deltaTime;
            Vector3 v = motor.Velocity;
            float speed = v.magnitude;

            // Wind: barely there standing still, a rush at full speed and when falling.
            float windTarget = (0.07f + 0.93f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 20f, speed))) * windVolume;
            _windVol = Mathf.MoveTowards(_windVol, windTarget, dt * 1.5f);
            _wind.volume = _windVol * masterVolume;
            _wind.pitch = Mathf.Lerp(0.75f, 1.35f, Mathf.InverseLerp(0f, 22f, speed));

            // Rain fades in and out (stops inside the tunnel).
            bool raining = zoneBlender != null && zoneBlender.IsRaining;
            _rainVol = Mathf.MoveTowards(_rainVol, raining ? rainVolume : 0f, dt * 0.8f);
            _rain.volume = _rainVol * masterVolume;

            // Slide scrape.
            var slide = motor.Slide;
            float slideTarget = slide != null && slide.IsActive ? 0.35f + 0.55f * slide.Intensity : 0f;
            _slideVol = Mathf.MoveTowards(_slideVol, slideTarget, dt * 6f);
            _slide.volume = _slideVol * masterVolume;
            _slide.pitch = slide != null ? 0.85f + 0.35f * slide.Intensity : 1f;

            if (_fan != null) _fan.volume = fanVolume * masterVolume;

            // Wall-run footsteps: quicker and lighter than on the ground.
            Vector3 feet = motor.transform.position;
            if (motor.WallRun != null && motor.WallRun.IsActive)
            {
                Vector3 d = feet - _lastFeet; d.y = 0f;
                _wallStepDistance += d.magnitude;
                if (_wallStepDistance > 1.7f) { _wallStepDistance = 0f; Step(0.9f, 1.12f); }
            }
            else _wallStepDistance = 0f;
            _lastFeet = feet;

            // Thunder arrives a moment after the flash (sound is slower than light).
            for (int i = _pendingThunder.Count - 1; i >= 0; i--)
            {
                if (Time.time < _pendingThunder[i].time) continue;
                var tv = _thunderVoices[_nextThunder];
                _nextThunder = (_nextThunder + 1) % _thunderVoices.Length;
                tv.clip = ProceduralAudio.Thunder;
                tv.volume = _pendingThunder[i].volume * thunderVolume * masterVolume;
                tv.pitch = _pendingThunder[i].pitch;
                tv.Play();
                _pendingThunder.RemoveAt(i);
            }
        }

        void OnJumped(JumpKind kind)
        {
            Step(kind == JumpKind.Ground ? 1f : 0.8f, 0.95f);
            Play(ProceduralAudio.Jump, kind == JumpKind.WallRun || kind == JumpKind.WallKick ? 0.55f : 0.4f, Random.Range(0.95f, 1.1f));
        }

        void OnLanded(float impactSpeed, LandingKind kind)
        {
            float k = Mathf.InverseLerp(2f, 16f, impactSpeed);
            switch (kind)
            {
                case LandingKind.Hard:
                    Play(ProceduralAudio.Land, 1f, 0.82f);
                    break;
                case LandingKind.Roll:
                    Play(ProceduralAudio.Land, 0.55f, 1.05f);
                    Play(ProceduralAudio.Slide, 0.5f, 1.2f);
                    break;
                default:
                    Play(ProceduralAudio.Land, Mathf.Lerp(0.25f, 0.8f, k), Mathf.Lerp(1.15f, 0.92f, k));
                    break;
            }
        }

        void OnMantle(bool vault)
        {
            Play(ProceduralAudio.Grab, vault ? 0.5f : 0.7f, Random.Range(0.92f, 1.08f));
            if (vault || breathClips == null || breathClips.Length == 0 || Time.time < _nextBreathTime) return;
            _nextBreathTime = Time.time + breathCooldown;
            int i = Random.Range(0, breathClips.Length);
            if (i == _lastBreath && breathClips.Length > 1) i = (i + 1) % breathClips.Length;
            _lastBreath = i;
            Play(breathClips[i], breathVolume, Random.Range(0.96f, 1.04f));
        }

        void OnLightning(float amplitude)
        {
            // 0.3-3 s delay: some strikes are close (loud, early), some far.
            float delay = Random.Range(0.3f, 3f);
            float volume = amplitude * Mathf.Lerp(1f, 0.45f, delay / 3f);
            _pendingThunder.Add((Time.time + delay, volume, Random.Range(0.8f, 1.1f)));
        }

        void Step(float volume, float pitch)
        {
            var steps = footstepClips != null && footstepClips.Length > 0 ? footstepClips : ProceduralAudio.Steps;
            int i = Random.Range(0, steps.Length);
            if (i == _lastStep) i = (i + 1) % steps.Length;   // never the same sample twice in a row
            _lastStep = i;
            Play(steps[i], volume * footstepVolume, pitch * Random.Range(0.94f, 1.06f));
        }

        bool IsBreath(AudioClip clip)
        {
            if (clip == null || breathClips == null) return false;
            foreach (var b in breathClips) if (b == clip) return true;
            return false;
        }

        void Play(AudioClip clip, float volume, float pitch)
        {
            if (clip == null || _voices == null) return;
            // A voice still playing a breath is skipped so a burst of footsteps can't cut it off.
            for (int tries = 0; tries < _voices.Length && _voices[_nextVoice].isPlaying && IsBreath(_voices[_nextVoice].clip); tries++)
                _nextVoice = (_nextVoice + 1) % _voices.Length;
            var src = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            src.clip = clip;
            src.pitch = pitch;
            src.volume = volume * masterVolume;
            src.Play();
        }
    }
}
