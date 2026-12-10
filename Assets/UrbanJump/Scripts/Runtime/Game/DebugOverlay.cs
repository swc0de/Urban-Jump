using System.Text;
using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// F1 tuning overlay: speed, movement state, wall-run timer, grounded / coyote flags, sprint
    /// momentum, plus a short speed graph. Meant for tuning MovementSettings while playing.
    /// </summary>
    public class DebugOverlay : MonoBehaviour
    {
        public PlayerMotor motor;
        public CameraFeel cameraFeel;
        public GameBootstrap bootstrap;
        public bool visible;

        GUIStyle _style;
        readonly StringBuilder _sb = new StringBuilder(512);
        readonly float[] _speedHistory = new float[180];
        int _historyIndex;
        float _fps, _fpsTimer;
        int _fpsFrames;
        float _peakSpeed;
        Texture2D _pixel;

        void Update()
        {
            if (motor == null) return;
            if (motor.Input.DebugPressedThisFrame) visible = !visible;

            _fpsFrames++;
            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 0.5f)
            {
                _fps = _fpsFrames / _fpsTimer;
                _fpsFrames = 0;
                _fpsTimer = 0f;
            }

            float hs = motor.HorizontalSpeed;
            _speedHistory[_historyIndex] = hs;
            _historyIndex = (_historyIndex + 1) % _speedHistory.Length;
            _peakSpeed = Mathf.Max(_peakSpeed * Mathf.Exp(-Time.deltaTime * 0.2f), hs);
        }

        void OnGUI()
        {
            if (!visible || motor == null) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { font = MonoFont.Get(15), fontSize = 15, richText = true };
                _style.normal.textColor = new Color(0.9f, 0.95f, 0.9f, 0.95f);
                _pixel = new Texture2D(1, 1);
                _pixel.SetPixel(0, 0, Color.white);
                _pixel.Apply();
            }

            var wr = motor.WallRun;
            var s = motor.settings;
            _sb.Clear();
            _sb.AppendLine("<b>URBAN JUMP - movement debug (F1)</b>");
            _sb.AppendFormat("fps            {0,6:0}\n", _fps);
            _sb.AppendFormat("speed (h)      {0,6:0.00} m/s   peak {1:0.0}\n", motor.HorizontalSpeed, _peakSpeed);
            _sb.AppendFormat("speed (v)      {0,6:0.00} m/s\n", motor.Velocity.y);
            _sb.AppendFormat("state          {0}\n", motor.State);
            _sb.AppendFormat("grounded       {0}\n", Flag(motor.IsGrounded));
            _sb.AppendFormat("coyote         {0}  ({1:0.000}s since ground)\n", Flag(motor.CoyoteAvailable), Mathf.Min(9.999f, Time.time - motor.LastGroundedTime));
            _sb.AppendFormat("jump buffered  {0}\n", Flag(motor.Input.JumpBuffered(s.jumpBufferTime)));
            _sb.AppendFormat("crouched       {0}\n", Flag(motor.IsCrouched));
            _sb.AppendFormat("sprint         {0,6:0.00}\n", motor.SprintFactor);
            if (wr != null)
            {
                _sb.AppendFormat("wall-run time  {0,6:0.00} / {1:0.00} s  side {2}\n", wr.IsActive ? wr.Elapsed : 0f, s.wallRunMaxDuration, wr.IsActive ? (wr.Side > 0 ? "R" : "L") : "-");
                _sb.AppendFormat("wall kick used {0}\n", Flag(wr.KickUsed));
            }
            if (motor.Slide != null) _sb.AppendFormat("slide          {0}  {1:0.00}s\n", Flag(motor.Slide.IsActive), motor.Slide.ActiveTime);
            if (motor.Mantle != null) _sb.AppendFormat("mantle         {0}  {1}\n", Flag(motor.Mantle.IsActive), motor.Mantle.IsActive ? (motor.Mantle.IsVault ? "vault" : "climb") : "");
            _sb.AppendFormat("landing pen.   {0}\n", Flag(motor.LandingPenaltyActive));
            if (cameraFeel != null) _sb.AppendFormat("h-fov          {0,6:0.0}\n", cameraFeel.CurrentHorizontalFov);
            if (bootstrap != null) _sb.AppendFormat("quality (F2)   {0}\n", bootstrap.HighQuality ? "high (volumetrics + AO)" : "low");
            if (bootstrap != null) _sb.AppendFormat("lighting (F3)  {0}\n", bootstrap.TestLighting ? "test (blue sky)" : "dusk / night");
            _sb.AppendFormat("position       {0:0.0} {1:0.0} {2:0.0}\n", motor.transform.position.x, motor.transform.position.y, motor.transform.position.z);

            var box = new Rect(16, 16, 460, 400);
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(box, _pixel);
            GUI.color = Color.white;
            GUI.Label(new Rect(28, 24, 440, 330), _sb.ToString(), _style);

            // Speed graph (0..20 m/s) with run / sprint reference lines.
            var g = new Rect(28, 336, 436, 70);
            GUI.color = new Color(1f, 1f, 1f, 0.15f);
            DrawHLine(g, s.runSpeed / 20f);
            DrawHLine(g, s.sprintSpeed / 20f);
            GUI.color = new Color(0.6f, 1f, 0.7f, 0.9f);
            int n = _speedHistory.Length;
            float bw = g.width / n;
            for (int i = 0; i < n; i++)
            {
                float v = _speedHistory[(_historyIndex + i) % n] / 20f;
                float h = Mathf.Clamp01(v) * g.height;
                GUI.DrawTexture(new Rect(g.x + i * bw, g.yMax - h, Mathf.Max(1f, bw), 2f), _pixel);
            }
            GUI.color = Color.white;
        }

        void DrawHLine(Rect g, float v)
        {
            GUI.DrawTexture(new Rect(g.x, g.yMax - Mathf.Clamp01(v) * g.height, g.width, 1f), _pixel);
        }

        static string Flag(bool b) => b ? "<color=#8f8>yes</color>" : "<color=#888>no</color>";
    }
}
