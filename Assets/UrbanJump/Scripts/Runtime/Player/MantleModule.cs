using System;
using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Automatic ledge climbing on "Mantleable" surfaces.
    ///
    /// Mantle: when you move forward into a ledge whose top is within reach (chest-high when
    /// grounded, up to ~head-high when airborne), the body follows a fast curved arc up and over
    /// (≈0.34 s), both hands plant on the edge, and you exit with part of your speed.
    ///
    /// Vault: a waist-high obstacle hit at running speed is cleared in a quick, flat hop that
    /// keeps full speed, so it doesn't break your stride. Thin obstacles are vaulted over; deep ones
    /// are stepped onto.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor))]
    public class MantleModule : MonoBehaviour
    {
        public bool IsActive { get; private set; }
        public bool IsVault { get; private set; }
        /// <summary>0..1 progress through the current mantle/vault.</summary>
        public float Progress { get; private set; }
        /// <summary>Point on the top edge of the ledge, centred in front of the player.</summary>
        public Vector3 LedgePoint { get; private set; }
        /// <summary>Horizontal normal of the ledge face (pointing back toward the player).</summary>
        public Vector3 LedgeNormal { get; private set; }

        /// <summary>Raised when a mantle (false) or vault (true) starts.</summary>
        public event Action<bool> Started;
        public event Action Finished;

        PlayerMotor _motor;
        MovementSettings S => _motor.settings;

        Vector3 _start, _end;
        float _duration, _t;
        float _exitSpeed;
        Vector3 _exitDir;
        float _cooldownUntil;

        static readonly float[] ProbeHeights = { 0.55f, 0.95f, 1.35f, 1.7f };

        void Awake() => _motor = GetComponent<PlayerMotor>();

        public bool TryBegin()
        {
            if (IsActive || Time.time < _cooldownUntil) return false;

            var input = _motor.Input;
            if (input.Move.y < 0.1f) return false;               // must be pushing forward
            if (_motor.Slide != null && _motor.Slide.IsActive) return false; // slides go under, not over

            Vector3 pos = transform.position;
            Vector3 fwd = _motor.FlatForward;
            Vector3 flatVel = new Vector3(_motor.Velocity.x, 0f, _motor.Velocity.z);
            if (Vector3.Dot(flatVel, fwd) < -1f) return false;     // moving away from it

            float reach = S.radius + S.ledgeReach;

            // ---- 1. Is there a face in front of us?
            RaycastHit face = default;
            bool found = false;
            foreach (float h in ProbeHeights)
            {
                if (Physics.Raycast(pos + Vector3.up * h, fwd, out face, reach, GameLayers.SolidMask, QueryTriggerInteraction.Ignore))
                {
                    found = true;
                    break;
                }
            }
            if (!found) return false;

            Vector3 faceNormal = face.normal;
            faceNormal.y = 0f;
            if (faceNormal.sqrMagnitude < 0.25f) return false;   // not a vertical-ish face
            faceNormal.Normalize();
            if (Vector3.Dot(-faceNormal, fwd) < 0.5f) return false; // must face it within ~60 degrees
            Vector3 inward = -faceNormal;

            // ---- 2. Find the top surface just behind the edge.
            float maxH = _motor.IsGrounded ? S.mantleMaxGroundedHeight : S.mantleMaxHeight;
            Vector3 topProbe = face.point + inward * 0.25f;
            topProbe.y = pos.y + maxH + 0.35f;

            if (Physics.CheckSphere(topProbe, 0.1f, GameLayers.SolidMask, QueryTriggerInteraction.Ignore))
                return false; // the wall continues above our reach

            if (!Physics.SphereCast(topProbe, 0.1f, Vector3.down, out RaycastHit top, maxH + 0.35f, GameLayers.SolidMask, QueryTriggerInteraction.Ignore))
                return false;
            if (top.normal.y < 0.75f) return false;
            if (((1 << top.collider.gameObject.layer) & GameLayers.MantleMask) == 0) return false;

            float ledgeY = top.point.y;
            float height = ledgeY - pos.y;
            if (height < S.mantleMinHeight || height > maxH) return false;

            Vector3 edge = new Vector3(face.point.x, ledgeY, face.point.z);
            float speed = flatVel.magnitude;
            bool vault = height <= S.vaultMaxHeight && speed >= S.vaultMinSpeed;

            // ---- 3. Pick a destination and make sure we fit there.
            Vector3 dest;
            if (vault && MeasureThinObstacle(edge, inward, ledgeY, out float thickness))
            {
                // Clear a thin obstacle: land on the far side in the air and keep running.
                dest = edge + inward * (thickness + S.radius + 0.15f);
                dest.y = ledgeY + 0.08f;
            }
            else
            {
                dest = edge + inward * (S.radius + 0.2f);
                dest.y = ledgeY + 0.02f;
            }

            bool fitsStanding = _motor.CapsuleFits(dest, S.standingHeight);
            bool fitsCrouched = fitsStanding || _motor.CapsuleFits(dest, S.crouchHeight);
            if (!fitsCrouched) return false;

            // The column we rise through (in front of the face) must be clear too.
            Vector3 riseCheck = new Vector3(pos.x, ledgeY + 0.05f, pos.z);
            if (!_motor.CapsuleFits(riseCheck, S.crouchHeight)) return false;

            // ---- Begin
            IsActive = true;
            IsVault = vault;
            Progress = 0f;
            _t = 0f;
            _start = pos;
            _end = dest;
            _duration = vault ? S.vaultDuration : S.mantleDuration;
            _exitDir = inward;
            _exitSpeed = vault
                ? Mathf.Max(speed, S.runSpeed)
                : Mathf.Max(speed * S.mantleSpeedKeep, S.mantleMinExitSpeed);

            LedgePoint = edge;
            LedgeNormal = faceNormal;

            if (_motor.WallRun != null && _motor.WallRun.IsActive) _motor.WallRun.Cancel();
            if (!fitsStanding) _motor.ForceCrouch(true);

            _motor.Controller.enabled = false;
            _motor.Velocity = Vector3.zero;
            Started?.Invoke(vault);
            return true;
        }

        /// <summary>Probes behind the edge: returns true if the top surface ends within ~1.3 m (a thin wall / railing / box).</summary>
        bool MeasureThinObstacle(Vector3 edge, Vector3 inward, float ledgeY, out float thickness)
        {
            thickness = 0f;
            for (float d = 0.2f; d <= 1.31f; d += 0.15f)
            {
                Vector3 p = edge + inward * d;
                p.y = ledgeY + 0.3f;
                bool stillTop = Physics.Raycast(p, Vector3.down, out RaycastHit hit, 0.5f, GameLayers.SolidMask, QueryTriggerInteraction.Ignore)
                                && hit.point.y > ledgeY - 0.25f;
                if (!stillTop)
                {
                    thickness = d;
                    return true;
                }
            }
            return false;
        }

        public void Tick(float dt)
        {
            _t += dt;
            Progress = Mathf.Clamp01(_t / _duration);
            float t = Progress;

            Vector3 p;
            if (IsVault)
            {
                // Flat and fast: horizontal progress is linear (keeps stride), vertical pops up early.
                float h = 1f - (1f - Mathf.Clamp01(t * 1.6f)) * (1f - Mathf.Clamp01(t * 1.6f));
                p = Vector3.Lerp(_start, _end, t);
                p.y = Mathf.Lerp(_start.y, _end.y, h) + Mathf.Sin(t * Mathf.PI) * 0.12f;
            }
            else
            {
                // Up first, then over: vertical eases out quickly, horizontal eases in.
                float v = 1f - Mathf.Pow(1f - t, 2.4f);
                float hz = t * t * (3f - 2f * t);
                hz = Mathf.Pow(hz, 1.4f);
                Vector3 flatStart = new Vector3(_start.x, 0f, _start.z);
                Vector3 flatEnd = new Vector3(_end.x, 0f, _end.z);
                Vector3 flat = Vector3.Lerp(flatStart, flatEnd, hz);
                float y = Mathf.Lerp(_start.y, _end.y, v) + Mathf.Sin(t * Mathf.PI) * S.mantleArcHeight * (1f - t);
                p = new Vector3(flat.x, y, flat.z);
            }

            _motor.SetPositionDirect(p);

            if (t >= 1f) Finish();
        }

        void Finish()
        {
            IsActive = false;
            _motor.Controller.enabled = true;
            _motor.Velocity = _exitDir * _exitSpeed;
            _cooldownUntil = Time.time + 0.15f;
            Finished?.Invoke();
        }

        public void Cancel()
        {
            if (!IsActive) return;
            IsActive = false;
            _motor.Controller.enabled = true;
        }
    }
}
