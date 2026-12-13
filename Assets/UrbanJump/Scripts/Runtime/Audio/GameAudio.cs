using System.Collections.Generic;
using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// All game sound, driven by the movement and world events.
    ///
    /// Almost every sound is a real CC0 recording in Assets/UrbanJump/Audio (sources in
    /// CREDITS.md there), assigned by "Urban Jump > Build Everything". The checkpoint boop and the
    /// finish chimes are synthesised. <see cref="ProceduralAudio"/> is also the fallback for any
    /// recording that is missing, so the game is never silent.
    ///
    ///   - footsteps on the head-bob's down beat (so sound and camera agree)
    ///   - a wall-run patter loop while running along a wall
    ///   - jacket whoosh on jumps; landings built from both feet plus a concrete thud that grows
    ///     with impact speed; hands planting on ledges and a hard breath when you climb up
    ///   - a skid when a slide starts and a scrape loop that follows the slide speed
    ///   - wind loop whose volume and pitch rise with speed (the main sense-of-speed cue)
    ///   - rain loop while it rains, thunder a moment after each lightning flash
    ///   - the fan's hum as a 3D sound at the fan; a low boop at checkpoints; chimes at the finish
    /// </summary>
    [DefaultExecutionOrder(120)]
    public class GameAudio : MonoBehaviour
    {
        public PlayerMotor motor;
        public CameraFeel cameraFeel;
        public ZoneBlender zoneBlender;
        public SpeedrunTimer timer;
        public CheckpointSystem checkpoints;

        [Header("Volumes")]
        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [Range(0f, 1f)] public float footstepVolume = 0.55f;
        [Tooltip("Jumps, landings, ledge grabs and slides.")]
        [Range(0f, 1f)] public float movementVolume = 0.7f;
        [Range(0f, 1f)] public float windVolume = 0.6f;
        [Range(0f, 1f)] public float rainVolume = 0.4f;
        [Range(0f, 1f)] public float thunderVolume = 0.9f;
        [Range(0f, 1f)] public float fanVolume = 0.8f;
        [Range(0f, 1f)] public float breathVolume = 0.6f;
        [Range(0f, 1f)] public float checkpointVolume = 0.6f;

        [Header("Recorded clips (empty = synthesised fallback)")]
        public AudioClip[] footstepClips;
        public AudioClip[] breathClips;
        public AudioClip[] jumpClips;
        public AudioClip landThud;
        public AudioClip ledgeGrab;
        public AudioClip slideStart;
        public AudioClip slideLoop;
        public AudioClip wallRunLoop;
        public AudioClip windLoop;
        public AudioClip rainLoop;
        public AudioClip[] thunderClips;
        public AudioClip checkpointClip;
        public AudioClip fanLoop;

        [Header("Tuning")]
        [Tooltip("Pitch of the fan recording. Below 1 makes it sound bigger and slower.")]
        [Range(0.5f, 1.5f)] public float fanPitch = 0.85f;
        [Tooltip("Minimum seconds between climbing breaths, so chained mantles don't stack up.")]
        public float breathCooldown = 1.2f;

        AudioSource _wind, _rain, _slide, _wallRun, _fan;
        AudioSource[] _voices, _thunderVoices;
        int _nextVoice, _nextThunder;
        float _windVol, _rainVol, _slideVol, _wallRunVol;
        float _wallStepDistance;
        Vector3 _lastFeet;
        int _lastStep = -1, _lastBreath = -1, _lastJump = -1, _lastThunder = -1;
        float _nextBreathTime;
        readonly List<(float time, float volume, float pitch)> _pendingThunder = new List<(float, float, float)>();

        void Start()
        {
            // Pools of one-shot voices (round robin). Thunder gets its own so long rumbles aren't cut off.
            _voices = new AudioSource[16];
            for (int i = 0; i < _voices.Length; i++) _voices[i] = MakeSource("Voice" + i, null, false);
            _thunderVoices = new AudioSource[3];
            for (int i = 0; i < _thunderVoices.Length; i++) _thunderVoices[i] = MakeSource("Thunder" + i, null, false);
            _wind = MakeSource("Wind", windLoop != null ? windLoop : ProceduralAudio.Wind, true);
            _rain = MakeSource("Rain", rainLoop != null ? rainLoop : ProceduralAudio.Rain, true);
            _slide = MakeSource("Slide", slideLoop != null ? slideLoop : ProceduralAudio.Slide, true);
            if (wallRunLoop != null) _wallRun = MakeSource("WallRun", wallRunLoop, true);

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
                if (motor.Mantle != null)
                {
                    motor.Mantle.Started += OnMantle;
                    motor.Mantle.Finished += () => Step(0.8f, 1f);   // feet arriving on top
                }
                if (motor.WallRun != null)
                {
                    motor.WallRun.Started += _ => Step(1.1f, 1.08f);
                    motor.WallRun.Kicked += (_, __) => { Step(1.2f, 0.95f); Whoosh(0.8f, 0.92f); };
                }
                if (motor.Slide != null) motor.Slide.Started += () =>
                {
                    if (slideStart != null) Play(slideStart, 0.75f * movementVolume, Random.Range(0.95f, 1.05f));
                    else Play(ProceduralAudio.Land, 0.35f, 1.25f);
                };
                _lastFeet = motor.transform.position;
            }
            if (cameraFeel != null) cameraFeel.Footstep += () => Step(1f, 1f);
            if (zoneBlender != null) zoneBlender.LightningStruck += OnLightning;
            if (timer != null) timer.RunFinished += (_, pb) => Play(pb ? ProceduralAudio.FinishPB : ProceduralAudio.Finish, 0.7f, 1f);
            if (checkpoints != null) checkpoints.CheckpointReached += _ =>
                Play(checkpointClip != null ? checkpointClip : ProceduralAudio.Checkpoint, checkpointVolume, 1f);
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
            _wind.pitch = windLoop != null
                ? Mathf.Lerp(0.8f, 1.25f, Mathf.InverseLerp(0f, 22f, speed))   // a recording tolerates less shifting
                : Mathf.Lerp(0.75f, 1.35f, Mathf.InverseLerp(0f, 22f, speed));

            // Rain fades in and out (stops inside the tunnel).
            bool raining = zoneBlender != null && zoneBlender.IsRaining;
            _rainVol = Mathf.MoveTowards(_rainVol, raining ? rainVolume : 0f, dt * 0.8f);
            _rain.volume = _rainVol * masterVolume;

            // Slide scrape.
            var slide = motor.Slide;
            float slideTarget = slide != null && slide.IsActive ? (0.35f + 0.55f * slide.Intensity) * movementVolume : 0f;
            _slideVol = Mathf.MoveTowards(_slideVol, slideTarget, dt * 6f);
            _slide.volume = _slideVol * masterVolume;
            _slide.pitch = slide != null ? 0.85f + 0.3f * slide.Intensity : 1f;

            if (_fan != null) _fan.volume = fanVolume * masterVolume;

            // Wall-run: the patter loop if we have it, otherwise quick, light footsteps.
            bool wallRunning = motor.WallRun != null && motor.WallRun.IsActive;
            Vector3 feet = motor.transform.position;
            if (_wallRun != null)
            {
                _wallRunVol = Mathf.MoveTowards(_wallRunVol, wallRunning ? 0.8f * footstepVolume : 0f, dt * (wallRunning ? 12f : 5f));
                _wallRun.volume = _wallRunVol * masterVolume;
                Vector3 flat = new Vector3(v.x, 0f, v.z);
                _wallRun.pitch = Mathf.Lerp(0.9f, 1.15f, Mathf.InverseLerp(6f, 13f, flat.magnitude));
            }
            else if (wallRunning)
            {
                Vector3 d = feet - _lastFeet; d.y = 0f;
                _wallStepDistance += d.magnitude;
                if (_wallStepDistance > 1.7f) { _wallStepDistance = 0f; Step(0.9f, 1.12f); }
            }
            if (!wallRunning) _wallStepDistance = 0f;
            _lastFeet = feet;

            // Thunder arrives a moment after the flash (sound is slower than light).
            for (int i = _pendingThunder.Count - 1; i >= 0; i--)
            {
                if (Time.time < _pendingThunder[i].time) continue;
                var tv = _thunderVoices[_nextThunder];
                _nextThunder = (_nextThunder + 1) % _thunderVoices.Length;
                AudioClip thunder = Pick(thunderClips, ref _lastThunder);
                tv.clip = thunder != null ? thunder : ProceduralAudio.Thunder;
                tv.volume = _pendingThunder[i].volume * thunderVolume * masterVolume;
                tv.pitch = _pendingThunder[i].pitch;
                tv.Play();
                _pendingThunder.RemoveAt(i);
            }
        }

        void OnJumped(JumpKind kind)
        {
            Step(kind == JumpKind.Ground ? 1f : 0.8f, 0.95f);
            Whoosh(kind == JumpKind.WallRun || kind == JumpKind.WallKick ? 0.8f : 0.6f, 1f);
        }

        void Whoosh(float volume, float pitch)
        {
            var clip = Pick(jumpClips, ref _lastJump);
            if (clip != null) Play(clip, volume * movementVolume, pitch * Random.Range(0.94f, 1.08f));
            else Play(ProceduralAudio.Jump, volume * 0.7f, pitch * Random.Range(0.95f, 1.1f));
        }

        void OnLanded(float impactSpeed, LandingKind kind)
        {
            float k = Mathf.InverseLerp(2f, 16f, impactSpeed);
            if (landThud == null)
            {
                // Synthesised fallback.
                if (kind == LandingKind.Hard) Play(ProceduralAudio.Land, 1f, 0.82f);
                else if (kind == LandingKind.Roll) { Play(ProceduralAudio.Land, 0.55f, 1.05f); Play(ProceduralAudio.Slide, 0.5f, 1.2f); }
                else Play(ProceduralAudio.Land, Mathf.Lerp(0.25f, 0.8f, k), Mathf.Lerp(1.15f, 0.92f, k));
                return;
            }

            // Both feet a few milliseconds apart, plus the body's thud on the concrete.
            float m = movementVolume;
            switch (kind)
            {
                case LandingKind.Hard:
                    Play(landThud, 1f * m, Random.Range(0.8f, 0.88f));
                    Step(1.1f, 0.9f);
                    Step(1f, 0.94f, 0.035f);
                    break;
                case LandingKind.Roll:
                    Play(landThud, 0.6f * m, Random.Range(0.95f, 1.05f));
                    Step(0.9f, 1f);
                    if (slideStart != null) Play(slideStart, 0.7f * m, 1.1f, 0.05f);
                    break;
                default:
                    Play(landThud, Mathf.Lerp(0.12f, 0.75f, k) * m, Mathf.Lerp(1.15f, 0.95f, k) * Random.Range(0.96f, 1.04f));
                    Step(Mathf.Lerp(0.65f, 1f, k), 1f);
                    Step(Mathf.Lerp(0.5f, 0.9f, k), 1.04f, Random.Range(0.025f, 0.05f));
                    break;
            }
        }

        void OnMantle(bool vault)
        {
            if (ledgeGrab != null) Play(ledgeGrab, (vault ? 0.45f : 0.8f) * movementVolume, Random.Range(0.94f, 1.06f) * (vault ? 1.1f : 1f));
            else Play(ProceduralAudio.Grab, vault ? 0.5f : 0.7f, Random.Range(0.92f, 1.08f));

            if (vault || breathClips == null || breathClips.Length == 0 || Time.time < _nextBreathTime) return;
            _nextBreathTime = Time.time + breathCooldown;
            Play(Pick(breathClips, ref _lastBreath), breathVolume, Random.Range(0.96f, 1.04f));
        }

        void OnLightning(float amplitude)
        {
            // 0.3-3 s delay: some strikes are close (loud, early), some far.
            float delay = Random.Range(0.3f, 3f);
            float volume = amplitude * Mathf.Lerp(1f, 0.45f, delay / 3f);
            float pitch = thunderClips != null && thunderClips.Length > 0 ? Random.Range(0.9f, 1.05f) : Random.Range(0.8f, 1.1f);
            _pendingThunder.Add((Time.time + delay, volume, pitch));
        }

        void Step(float volume, float pitch, float delay = 0f)
        {
            var steps = footstepClips != null && footstepClips.Length > 0 ? footstepClips : ProceduralAudio.Steps;
            Play(Pick(steps, ref _lastStep), volume * footstepVolume, pitch * Random.Range(0.94f, 1.06f), delay);
        }

        /// <summary>A random clip from the set, never the same one twice in a row. Null if the set is empty.</summary>
        static AudioClip Pick(AudioClip[] clips, ref int last)
        {
            if (clips == null || clips.Length == 0) return null;
            int i = Random.Range(0, clips.Length);
            if (i == last && clips.Length > 1) i = (i + 1) % clips.Length;
            last = i;
            return clips[i];
        }

        bool IsBreath(AudioClip clip)
        {
            if (clip == null || breathClips == null) return false;
            foreach (var b in breathClips) if (b == clip) return true;
            return false;
        }

        void Play(AudioClip clip, float volume, float pitch, float delay = 0f)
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
            if (delay > 0f) src.PlayDelayed(delay);
            else src.Play();
        }
    }
}
