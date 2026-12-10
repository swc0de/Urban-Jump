using System;
using System.Globalization;
using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Millisecond speedrun timer. Arms on (re)start, begins on the first gameplay input, stops at
    /// the finish zone. The personal best is saved locally (PlayerPrefs, stored as a string so no
    /// precision is lost). Drawn as a thin, low-opacity monospace readout in the top-right corner;
    /// this is the only HUD element.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class SpeedrunTimer : MonoBehaviour
    {
        public enum TimerState { Ready, Running, Finished }

        public PlayerInputHandler input;
        [Tooltip("Key used to store the personal best. Change it if the course changes.")]
        public string levelId = "Level1";
        public bool showTimer = true;
        [Range(0f, 1f)] public float opacity = 0.55f;
        public int fontSize = 20;

        public TimerState State { get; private set; } = TimerState.Ready;
        public double Elapsed { get; private set; }
        public double PersonalBest { get; private set; }
        public bool LastRunWasPB { get; private set; }

        /// <summary>Raised on the frame the run starts (after the first input).</summary>
        public event Action RunStarted;
        /// <summary>Raised at the finish: (time, isNewPersonalBest).</summary>
        public event Action<double, bool> RunFinished;

        double _startTime;
        GUIStyle _style, _styleSmall;

        string PBKey => "UrbanJump.PB." + levelId;

        void Awake()
        {
            string s = PlayerPrefs.GetString(PBKey, "");
            PersonalBest = double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double pb) ? pb : 0.0;
        }

        void Update()
        {
            if (State == TimerState.Ready && input != null && input.AnyGameplayInput)
            {
                State = TimerState.Running;
                _startTime = Time.timeAsDouble;
                LastRunWasPB = false;
                RunStarted?.Invoke();
            }
            if (State == TimerState.Running) Elapsed = Time.timeAsDouble - _startTime;
        }

        public void Finish()
        {
            if (State != TimerState.Running) return;
            Elapsed = Time.timeAsDouble - _startTime;
            State = TimerState.Finished;

            LastRunWasPB = PersonalBest <= 0.0 || Elapsed < PersonalBest;
            if (LastRunWasPB)
            {
                PersonalBest = Elapsed;
                PlayerPrefs.SetString(PBKey, Elapsed.ToString("R", CultureInfo.InvariantCulture));
                PlayerPrefs.Save();
            }
            RunFinished?.Invoke(Elapsed, LastRunWasPB);
        }

        public void ResetTimer()
        {
            State = TimerState.Ready;
            Elapsed = 0.0;
            LastRunWasPB = false;
        }

        [ContextMenu("Clear Personal Best")]
        public void ClearPersonalBest()
        {
            PlayerPrefs.DeleteKey(PBKey);
            PersonalBest = 0.0;
        }

        public static string Format(double seconds)
        {
            if (seconds < 0) seconds = 0;
            int minutes = (int)(seconds / 60.0);
            double rest = seconds - minutes * 60.0;
            return minutes.ToString("00") + ":" + rest.ToString("00.000", CultureInfo.InvariantCulture);
        }

        void OnGUI()
        {
            if (!showTimer) return;
            if (_style == null)
            {
                Font mono = MonoFont.Get(fontSize);
                _style = new GUIStyle(GUI.skin.label) { font = mono, fontSize = fontSize, alignment = TextAnchor.UpperRight };
                _styleSmall = new GUIStyle(_style) { fontSize = Mathf.RoundToInt(fontSize * 0.7f) };
            }

            float scale = Screen.height / 1080f;
            _style.fontSize = Mathf.RoundToInt(fontSize * scale);
            _styleSmall.fontSize = Mathf.RoundToInt(fontSize * 0.7f * scale);

            Color c = State == TimerState.Finished && LastRunWasPB ? new Color(0.75f, 1f, 0.8f) : new Color(0.92f, 0.94f, 0.9f);
            c.a = State == TimerState.Finished ? Mathf.Min(1f, opacity + 0.35f) : opacity;
            _style.normal.textColor = c;
            _styleSmall.normal.textColor = new Color(c.r, c.g, c.b, c.a * 0.75f);

            float w = 420f * scale, m = 28f * scale;
            var r = new Rect(Screen.width - w - m, m, w, 40f * scale);
            GUI.Label(r, Format(Elapsed), _style);

            r.y += 32f * scale;
            string sub = PersonalBest > 0 ? "PB " + Format(PersonalBest) : "PB --:--.---";
            if (State == TimerState.Finished) sub = (LastRunWasPB ? "NEW PB   " : "") + sub + "   [R] restart";
            GUI.Label(r, sub, _styleSmall);
        }
    }

    /// <summary>Thin monospace OS font for the timer / debug overlay, with fallbacks.</summary>
    public static class MonoFont
    {
        static Font s_font;
        public static Font Get(int size)
        {
            if (s_font == null)
            {
                s_font = Font.CreateDynamicFontFromOSFont(new[]
                {
                    "JetBrains Mono Light", "Consolas", "Menlo", "SF Mono", "DejaVu Sans Mono", "Liberation Mono", "Courier New"
                }, size);
            }
            return s_font;
        }
    }
}
