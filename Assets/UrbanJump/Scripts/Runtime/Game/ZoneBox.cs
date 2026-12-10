using UnityEngine;

namespace UrbanJump
{
    /// <summary>An axis-aligned (in local space) box used for kill volumes and the finish line.</summary>
    public class ZoneBox : MonoBehaviour
    {
        public enum Kind { Kill, Finish }
        public Kind kind;
        public Vector3 size = new Vector3(10f, 4f, 10f);

        public bool Contains(Vector3 p)
        {
            Vector3 local = Quaternion.Inverse(transform.rotation) * (p - transform.position);
            Vector3 h = size * 0.5f;
            return Mathf.Abs(local.x) <= h.x && Mathf.Abs(local.y) <= h.y && Mathf.Abs(local.z) <= h.z;
        }

        void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = kind == Kind.Kill ? new Color(1f, 0.2f, 0.2f, 0.3f) : new Color(0.3f, 1f, 0.4f, 0.5f);
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}
