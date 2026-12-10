using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanJump
{
    /// <summary>
    /// Procedural first-person forearms and hands (generated low-poly meshes, no rig or animation clips).
    ///
    /// Each arm is a two-bone IK chain from a fixed shoulder point under the camera to a wrist target.
    /// Wrist targets come from a pose per movement state:
    ///   - running: hands pump at the lower screen edge in step with the stride
    ///   - wall-run: the wall-side hand reaches out and plants on the wall, palm flat
    ///   - mantle: both hands plant on the ledge edge (world-fixed, so the body visibly pushes past them)
    ///   - vault: one hand plants on the obstacle
    ///   - slide: the left hand drags along the ground, the right hand balances
    /// Targets are smoothed with springs in camera space so the hands never pop.
    /// Put this on a child of the camera.
    /// </summary>
    [DefaultExecutionOrder(110)]
    public class FPArms : MonoBehaviour
    {
        public PlayerMotor motor;
        public CameraFeel cameraFeel;
        public Material sleeveMaterial;
        public Material skinMaterial;

        [Header("Rig (camera space, metres)")]
        public Vector3 shoulderOffset = new Vector3(0.2f, -0.3f, -0.1f);
        public float upperArmLength = 0.3f;
        public float forearmLength = 0.29f;

        [Header("Smoothing")]
        [Tooltip("Hand position spring frequency (Hz). Higher = hands track targets more tightly.")]
        public float handFrequency = 12f;
        public float handDamping = 0.85f;
        [Tooltip("Hand rotation follow rate (1/s).")]
        public float handRotationRate = 20f;

        [Header("Running sway")]
        public Vector3 restPose = new Vector3(0.24f, -0.52f, 0.3f);
        public Vector3 sprintPose = new Vector3(0.22f, -0.3f, 0.36f);
        public float pumpAmount = 0.06f;

        class Arm
        {
            public int side; // -1 left, +1 right
            public Transform upper, fore, hand;
            public SpringVector3 wrist;
            public Quaternion handRot = Quaternion.identity;
            public bool initialised;
        }

        Arm _left, _right;
        float _stridePhase;
        Vector3 _lastFeet;
        float _kickTime = -10f;
        Vector3 _kickPoint, _kickNormal;

        void Start()
        {
            if (motor == null) motor = FindFirstObjectByType<PlayerMotor>();
            if (cameraFeel == null) cameraFeel = FindFirstObjectByType<CameraFeel>();

            Mesh upperMesh = BuildSleeveMesh(1f, 0.062f, 0.056f);
            Mesh foreMesh = BuildSleeveMesh(forearmLength, 0.055f, 0.043f);
            Mesh handR = BuildHandMesh(false);
            Mesh handL = BuildHandMesh(true);

            _left = CreateArm(-1, upperMesh, foreMesh, handL);
            _right = CreateArm(1, upperMesh, foreMesh, handR);

            if (motor.WallRun != null)
                motor.WallRun.Kicked += (p, n) => { _kickTime = Time.time; _kickPoint = p; _kickNormal = n; };
            motor.Teleported += () => { _left.initialised = false; _right.initialised = false; };
            _lastFeet = motor.transform.position;
        }

        Arm CreateArm(int side, Mesh upperMesh, Mesh foreMesh, Mesh handMesh)
        {
            var arm = new Arm { side = side };
            string n = side < 0 ? "Left" : "Right";
            arm.upper = CreatePart(n + "UpperArm", upperMesh, sleeveMaterial);
            arm.fore = CreatePart(n + "Forearm", foreMesh, sleeveMaterial);
            arm.hand = CreatePart(n + "Hand", handMesh, skinMaterial);
            return arm;
        }

        Transform CreatePart(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.layer = gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat != null ? mat : FallbackMaterial();
            r.shadowCastingMode = ShadowCastingMode.On;
            // Per-object motion vectors: the arms move with the camera, so they stay sharp under camera motion blur.
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            return go.transform;
        }

        static Material s_fallback;
        static Material FallbackMaterial()
        {
            if (s_fallback == null)
            {
                Shader sh = Shader.Find("HDRP/Lit");
                if (sh == null) sh = Shader.Find("Standard");
                s_fallback = new Material(sh) { color = new Color(0.12f, 0.12f, 0.12f) };
            }
            return s_fallback;
        }

        void LateUpdate()
        {
            if (_left == null) return;
            float dt = Time.deltaTime;

            Vector3 feet = motor.InterpolatedPosition;
            Vector3 moved = feet - _lastFeet; moved.y = 0f;
            _lastFeet = feet;
            if (motor.State == MoveState.Grounded)
                _stridePhase += moved.magnitude / Mathf.Max(0.2f, motor.settings.strideLength) * Mathf.PI;

            Solve(_left, dt, feet);
            Solve(_right, dt, feet);
        }

        // ------------------------------------------------------------------ Poses

        void Solve(Arm arm, float dt, Vector3 feet)
        {
            GetTarget(arm, feet, out Vector3 localTarget, out Quaternion localRot);

            if (!arm.initialised)
            {
                arm.wrist.Reset(localTarget);
                arm.handRot = localRot;
                arm.initialised = true;
            }
            arm.wrist.Step(localTarget, handFrequency, handDamping, dt);
            arm.handRot = Quaternion.Slerp(arm.handRot, localRot, 1f - Mathf.Exp(-handRotationRate * dt));

            ApplyIK(arm, arm.wrist.Value, arm.handRot);
        }

        void GetTarget(Arm arm, Vector3 feet, out Vector3 local, out Quaternion rot)
        {
            int side = arm.side;
            Vector3 fwd = motor.FlatForward;
            Vector3 right = motor.FlatRight;

            // Default: running sway, hands pumping in opposition to the stride.
            float speed01 = Mathf.Clamp01(motor.HorizontalSpeed / motor.settings.sprintSpeed);
            bool grounded = motor.State == MoveState.Grounded;
            float pump = grounded ? Mathf.Sin(_stridePhase + (side > 0 ? 0f : Mathf.PI)) * pumpAmount * speed01 : 0f;
            Vector3 pose = Vector3.Lerp(restPose, sprintPose, grounded ? speed01 * (0.4f + 0.6f * motor.SprintFactor) : 0.2f);
            local = new Vector3(pose.x * side, pose.y + pump * 0.6f, pose.z + pump);
            rot = Quaternion.Euler(-35f, -15f * side, -70f * side); // fingers forward-up, palms facing in

            // ---- Wall-run: the wall-side hand plants on the wall.
            var wr = motor.WallRun;
            if (motor.State == MoveState.WallRunning && wr != null)
            {
                if (wr.Side == side)
                {
                    Vector3 p = wr.WallPoint + wr.WallTangent * 0.4f + Vector3.up * 0.25f + wr.WallNormal * 0.035f;
                    Vector3 fingers = (Vector3.up * 0.75f + wr.WallTangent * 0.45f).normalized;
                    WorldToLocal(p, Quaternion.LookRotation(fingers, wr.WallNormal), out local, out rot);
                }
                else
                {
                    local = new Vector3(0.28f * side, -0.3f, 0.34f); // free hand out for balance
                    rot = Quaternion.Euler(-10f, 0f, -80f * side);
                }
                return;
            }

            // ---- Wall kick: brief palm plant.
            if (Time.time - _kickTime < 0.18f && side > 0)
            {
                Vector3 p = _kickPoint + _kickNormal * 0.03f;
                WorldToLocal(p, Quaternion.LookRotation(Vector3.up, _kickNormal), out local, out rot);
                return;
            }

            // ---- Mantle / vault: hands planted on the ledge edge.
            var mantle = motor.Mantle;
            if (motor.State == MoveState.Mantling && mantle != null)
            {
                Vector3 inward = -mantle.LedgeNormal;
                Vector3 ledgeRight = Vector3.Cross(Vector3.up, inward).normalized;
                bool planted = mantle.IsVault ? side < 0 : true;
                float release = mantle.IsVault ? 0.8f : 0.78f;
                if (planted && mantle.Progress < release)
                {
                    float spread = mantle.IsVault ? 0.05f : 0.27f;
                    Vector3 p = mantle.LedgePoint + ledgeRight * (spread * side) + inward * 0.1f + Vector3.up * 0.035f;
                    Vector3 fingers = (inward + ledgeRight * 0.25f * side).normalized;
                    WorldToLocal(p, Quaternion.LookRotation(fingers, Vector3.up), out local, out rot);
                }
                else
                {
                    local = new Vector3(0.26f * side, -0.34f, 0.38f);
                }
                return;
            }

            // ---- Slide: left hand drags on the ground, right hand forward for balance.
            if (motor.State == MoveState.Sliding)
            {
                if (side < 0)
                {
                    float jitter = Mathf.PerlinNoise(Time.time * 9f, 0.37f) - 0.5f;
                    Vector3 p = feet - right * 0.42f + fwd * (0.25f + jitter * 0.05f) + Vector3.up * 0.045f;
                    Vector3 fingers = (fwd - right * 0.4f).normalized;
                    WorldToLocal(p, Quaternion.LookRotation(fingers, Vector3.up), out local, out rot);
                }
                else
                {
                    local = new Vector3(0.24f, -0.28f, 0.42f);
                    rot = Quaternion.Euler(-20f, 0f, -60f);
                }
            }
        }

        void WorldToLocal(Vector3 worldPos, Quaternion worldRot, out Vector3 local, out Quaternion localRot)
        {
            local = transform.InverseTransformPoint(worldPos);
            localRot = Quaternion.Inverse(transform.rotation) * worldRot;
        }

        // ------------------------------------------------------------------ Two-bone IK

        void ApplyIK(Arm arm, Vector3 wrist, Quaternion handRot)
        {
            float a = upperArmLength, b = forearmLength;
            Vector3 shoulder = new Vector3(shoulderOffset.x * arm.side, shoulderOffset.y, shoulderOffset.z);
            Vector3 toTarget = wrist - shoulder;
            float dist = toTarget.magnitude;
            Vector3 dir = dist > 1e-4f ? toTarget / dist : Vector3.forward;
            float d = Mathf.Clamp(dist, Mathf.Abs(a - b) + 0.01f, a + b - 0.001f);

            // Law of cosines for the shoulder angle; the elbow bends outward and down.
            float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 pole = Vector3.ProjectOnPlane(new Vector3(arm.side * 1f, -1.2f, -0.3f), dir).normalized;
            Vector3 elbow = shoulder + dir * (a * cosA) + pole * (a * sinA);
            Vector3 reachedWrist = shoulder + dir * d;

            Vector3 upperDir = elbow - shoulder;
            Vector3 foreDir = reachedWrist - elbow;

            // Segment meshes run along local +Y.
            arm.upper.localPosition = shoulder;
            arm.upper.localRotation = Quaternion.FromToRotation(Vector3.up, upperDir.normalized);
            arm.upper.localScale = new Vector3(1f, upperDir.magnitude, 1f);

            arm.fore.localPosition = elbow;
            arm.fore.localRotation = Quaternion.FromToRotation(Vector3.up, foreDir.normalized);

            arm.hand.localPosition = reachedWrist;
            arm.hand.localRotation = handRot;
        }

        // ------------------------------------------------------------------ Meshes

        static Mesh BuildSleeveMesh(float length, float r0, float r1)
        {
            var mb = new MeshBuilder();
            mb.AddCylinder(Matrix4x4.identity, r0, r1, length, 7, true);
            // A slightly wider cuff near the wrist end.
            mb.AddCylinder(Matrix4x4.Translate(Vector3.up * length * 0.86f), r1 * 1.12f, r1 * 1.08f, length * 0.14f, 7, true);
            return mb.ToMesh("FPSleeve");
        }

        /// <summary>
        /// Low-poly hand with the wrist at the origin, fingers along +Z, back of the hand along +Y.
        /// The left hand mirrors the thumb side.
        /// </summary>
        static Mesh BuildHandMesh(bool left)
        {
            var mb = new MeshBuilder();
            float m = left ? -1f : 1f;

            // Palm
            mb.AddBevelBox(Matrix4x4.TRS(new Vector3(0f, 0f, 0.05f), Quaternion.identity, Vector3.one), new Vector3(0.08f, 0.028f, 0.1f), 0.006f);

            // Fingers: two segments each, slightly curled.
            float[] xs = { -0.03f, -0.01f, 0.01f, 0.03f };
            float[] lens = { 0.072f, 0.085f, 0.08f, 0.062f };
            for (int i = 0; i < 4; i++)
            {
                float x = xs[i] * m;
                float l = lens[i];
                Quaternion curl0 = Quaternion.Euler(12f, 0f, 0f);
                Vector3 baseP = new Vector3(x, -0.002f, 0.1f);
                Vector3 mid = baseP + curl0 * new Vector3(0f, 0f, l * 0.5f);
                mb.AddBevelBox(Matrix4x4.TRS(baseP + curl0 * new Vector3(0f, 0f, l * 0.25f), curl0, Vector3.one), new Vector3(0.017f, 0.017f, l * 0.5f), 0.003f);
                Quaternion curl1 = Quaternion.Euler(30f, 0f, 0f);
                mb.AddBevelBox(Matrix4x4.TRS(mid + curl1 * new Vector3(0f, 0f, l * 0.22f), curl1, Vector3.one), new Vector3(0.016f, 0.016f, l * 0.45f), 0.003f);
            }

            // Thumb, angled out from the palm's inner side.
            Quaternion thumbRot = Quaternion.Euler(20f, -45f * m, -30f * m);
            Vector3 thumbBase = new Vector3(-0.042f * m, -0.008f, 0.03f);
            mb.AddBevelBox(Matrix4x4.TRS(thumbBase + thumbRot * new Vector3(0f, 0f, 0.03f), thumbRot, Vector3.one), new Vector3(0.02f, 0.019f, 0.06f), 0.004f);

            return mb.ToMesh(left ? "FPHandL" : "FPHandR");
        }
    }
}
