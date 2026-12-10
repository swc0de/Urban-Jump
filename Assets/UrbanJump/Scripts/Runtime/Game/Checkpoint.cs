using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Invisible checkpoint volume. Reaching it sets the respawn point to this transform
    /// (position = feet, yaw = view direction). Checkpoints only advance forward (by order).
    /// </summary>
    public class Checkpoint : MonoBehaviour
    {
        [Tooltip("Checkpoints are only taken in increasing order.")]
        public int order;
        [Tooltip("Size of the activation box, centred on this transform.")]
        public Vector3 size = new Vector3(8f, 6f, 4f);
        [Tooltip("Respawn offset from this transform (feet position).")]
        public Vector3 spawnOffset = Vector3.zero;

        public Vector3 SpawnPosition => transform.position + spawnOffset;

        public bool Contains(Vector3 p)
        {
            Vector3 local = Quaternion.Inverse(transform.rotation) * (p - transform.position);
            Vector3 h = size * 0.5f;
            return Mathf.Abs(local.x) <= h.x && Mathf.Abs(local.y) <= h.y && Mathf.Abs(local.z) <= h.z;
        }

        void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.35f);
            Gizmos.DrawWireCube(Vector3.zero, size);
            Gizmos.DrawLine(spawnOffset, spawnOffset + Vector3.forward * 1.5f);
        }
    }
}
