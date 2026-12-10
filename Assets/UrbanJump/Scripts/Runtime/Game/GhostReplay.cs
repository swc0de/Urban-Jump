using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Records the player's position and view at a fixed tick rate during every run, and
    /// replays the personal-best run as a translucent-looking ghost synchronised to the timer.
    /// The PB ghost is saved to Application.persistentDataPath. Toggle visibility with G.
    /// </summary>
    public class GhostReplay : MonoBehaviour
    {
        struct Frame
        {
            public Vector3 pos;
            public float yaw, pitch;
        }

        public PlayerMotor player;
        public CameraFeel cameraFeel;
        public SpeedrunTimer timer;
        [Tooltip("Samples per second recorded.")]
        public float tickRate = 30f;
        public Material ghostMaterial;
        public bool ghostVisible = true;

        readonly List<Frame> _recording = new List<Frame>(4096);
        List<Frame> _best;
        float _accum;
        Transform _ghost;

        string FilePath => Path.Combine(Application.persistentDataPath, "ghost_" + (timer != null ? timer.levelId : "level") + ".bin");

        void Start()
        {
            BuildGhostVisual();
            Load();
            if (timer != null) timer.RunFinished += OnRunFinished;
        }

        void BuildGhostVisual()
        {
            var mb = new MeshBuilder();
            mb.AddCylinder(Matrix4x4.Translate(Vector3.up * 0.1f), 0.28f, 0.22f, 1.35f, 8, true);  // body
            mb.AddBevelBox(Matrix4x4.Translate(Vector3.up * 1.62f), new Vector3(0.24f, 0.26f, 0.26f), 0.04f); // head
            mb.AddBox(Matrix4x4.Translate(new Vector3(0f, 1.62f, 0.14f)), new Vector3(0.2f, 0.04f, 0.04f));   // visor: shows facing

            var go = new GameObject("PB Ghost");
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh("Ghost");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = ghostMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ghost = go.transform;
            _ghost.gameObject.SetActive(false);
        }

        void FixedUpdate()
        {
            if (timer == null || timer.State != SpeedrunTimer.TimerState.Running) return;
            _accum += Time.fixedDeltaTime;
            float step = 1f / tickRate;
            while (_accum >= step)
            {
                _accum -= step;
                _recording.Add(new Frame
                {
                    pos = player.transform.position,
                    yaw = cameraFeel != null ? cameraFeel.Yaw : player.transform.eulerAngles.y,
                    pitch = cameraFeel != null ? cameraFeel.Pitch : 0f
                });
            }
        }

        void Update()
        {
            if (player != null && player.Input.GhostPressedThisFrame) ghostVisible = !ghostVisible;

            bool show = ghostVisible && _best != null && _best.Count > 1 && timer != null && timer.State == SpeedrunTimer.TimerState.Running;
            if (_ghost.gameObject.activeSelf != show) _ghost.gameObject.SetActive(show);
            if (!show) return;

            float f = (float)timer.Elapsed * tickRate;
            int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, _best.Count - 1);
            int j = Mathf.Min(i + 1, _best.Count - 1);
            float t = Mathf.Clamp01(f - i);
            Frame a = _best[i], b = _best[j];
            _ghost.SetPositionAndRotation(Vector3.Lerp(a.pos, b.pos, t), Quaternion.Euler(0f, Mathf.LerpAngle(a.yaw, b.yaw, t), 0f));
        }

        public void OnRestart()
        {
            _recording.Clear();
            _accum = 0f;
        }

        void OnRunFinished(double time, bool isPB)
        {
            if (!isPB) return;
            _best = new List<Frame>(_recording);
            Save();
        }

        void Save()
        {
            try
            {
                using (var w = new BinaryWriter(File.Open(FilePath, FileMode.Create)))
                {
                    w.Write(1); // version
                    w.Write(tickRate);
                    w.Write(_best.Count);
                    foreach (var f in _best)
                    {
                        w.Write(f.pos.x); w.Write(f.pos.y); w.Write(f.pos.z);
                        w.Write(f.yaw); w.Write(f.pitch);
                    }
                }
            }
            catch (IOException e)
            {
                Debug.LogWarning("[UrbanJump] Could not save ghost: " + e.Message);
            }
        }

        void Load()
        {
            if (!File.Exists(FilePath)) return;
            try
            {
                using (var r = new BinaryReader(File.OpenRead(FilePath)))
                {
                    if (r.ReadInt32() != 1) return;
                    float rate = r.ReadSingle();
                    if (!Mathf.Approximately(rate, tickRate)) return;
                    int n = r.ReadInt32();
                    _best = new List<Frame>(n);
                    for (int k = 0; k < n; k++)
                        _best.Add(new Frame
                        {
                            pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                            yaw = r.ReadSingle(),
                            pitch = r.ReadSingle()
                        });
                }
            }
            catch (IOException e)
            {
                Debug.LogWarning("[UrbanJump] Could not load ghost: " + e.Message);
                _best = null;
            }
        }

        [ContextMenu("Delete Saved Ghost")]
        public void DeleteGhost()
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
            _best = null;
        }
    }
}
