using System;
using System.Collections.Generic;
using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Restart, checkpoints, kill zones and the finish line.
    ///
    /// Zones are plain axis-aligned boxes polled every physics step (no trigger colliders), which
    /// is deterministic and also catches the player while the CharacterController is disabled
    /// during a mantle.
    ///   - R: instant restart. Teleports to the start, resets the timer, checkpoints and ghost, all
    ///     in the same frame (no scene reload), so it is well under 0.2 s.
    ///   - Falling into a kill zone (the fog sea / the streets) or below killHeight respawns you
    ///     at the last checkpoint reached. The timer keeps running.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class CheckpointSystem : MonoBehaviour
    {
        public PlayerMotor player;
        public SpeedrunTimer timer;
        public GhostReplay ghost;
        [Tooltip("Spawn point at the start of the run. Its yaw is the starting view direction.")]
        public Transform startPoint;
        [Tooltip("Anything below this height respawns at the last checkpoint (safety net).")]
        public float killHeight = -30f;

        public int CurrentCheckpoint { get; private set; } = -1;
        public int RespawnCount { get; private set; }

        public event Action Restarted;
        public event Action Respawned;
        public event Action<int> CheckpointReached;

        readonly List<Checkpoint> _checkpoints = new List<Checkpoint>();
        readonly List<ZoneBox> _killZones = new List<ZoneBox>();
        readonly List<ZoneBox> _finishZones = new List<ZoneBox>();

        void Start()
        {
            Refresh();
            Restart();
        }

        /// <summary>Collects every checkpoint / kill / finish zone in the scene.</summary>
        public void Refresh()
        {
            _checkpoints.Clear(); _killZones.Clear(); _finishZones.Clear();
            _checkpoints.AddRange(FindObjectsByType<Checkpoint>(FindObjectsSortMode.None));
            _checkpoints.Sort((a, b) => a.order.CompareTo(b.order));
            foreach (var z in FindObjectsByType<ZoneBox>(FindObjectsSortMode.None))
            {
                if (z.kind == ZoneBox.Kind.Kill) _killZones.Add(z);
                else if (z.kind == ZoneBox.Kind.Finish) _finishZones.Add(z);
            }
        }

        void Update()
        {
            if (player != null && player.Input.RestartPressedThisFrame) Restart();
        }

        void FixedUpdate()
        {
            if (player == null) return;
            Vector3 p = player.transform.position + Vector3.up * 0.9f;

            foreach (var cp in _checkpoints)
                if (cp.order > CurrentCheckpoint && cp.Contains(p))
                {
                    CurrentCheckpoint = cp.order;
                    CheckpointReached?.Invoke(cp.order);
                }

            if (timer != null)
                foreach (var f in _finishZones)
                    if (f.Contains(p)) timer.Finish();

            bool dead = p.y < killHeight;
            if (!dead)
                foreach (var k in _killZones)
                    if (k.Contains(p)) { dead = true; break; }
            if (dead) Respawn();
        }

        public void Restart()
        {
            CurrentCheckpoint = -1;
            RespawnCount = 0;
            Transform s = startPoint != null ? startPoint : transform;
            player.Teleport(s.position, s.eulerAngles.y);
            if (timer != null) timer.ResetTimer();
            if (ghost != null) ghost.OnRestart();
            Restarted?.Invoke();
        }

        public void Respawn()
        {
            Checkpoint cp = null;
            foreach (var c in _checkpoints) if (c.order == CurrentCheckpoint) cp = c;

            if (cp == null)
            {
                // No checkpoint yet: back to the start without resetting the timer.
                Transform s = startPoint != null ? startPoint : transform;
                player.Teleport(s.position, s.eulerAngles.y);
            }
            else
            {
                player.Teleport(cp.SpawnPosition, cp.transform.eulerAngles.y);
            }
            RespawnCount++;
            Respawned?.Invoke();
        }
    }
}
