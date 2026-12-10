using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// The giant ventilation fan in the night zone: slowly spins its rotor and, optionally,
    /// pushes the player with its airflow. The airflow is a cylinder in front of the fan along
    /// its local +Z; strength falls off with distance from the axis and from the fan face.
    /// </summary>
    public class RotatingFan : MonoBehaviour
    {
        public Transform rotor;
        [Tooltip("Rotor speed in revolutions per minute.")]
        public float rpm = 9f;

        [Header("Airflow (optional mechanic)")]
        public bool airflowEnabled = true;
        public PlayerMotor player;
        [Tooltip("Radius of the airflow column (m).")]
        public float airflowRadius = 7f;
        [Tooltip("Length of the airflow column in front of the fan (m).")]
        public float airflowLength = 16f;
        [Tooltip("Acceleration at the fan face, on the axis (m/s^2).")]
        public float airflowStrength = 14f;
        [Tooltip("Extra upward component added to the push direction (gives a little lift).")]
        public float upwardBias = 0.45f;

        void Update()
        {
            if (rotor != null) rotor.Rotate(0f, 0f, rpm * 6f * Time.deltaTime, Space.Self);
        }

        void FixedUpdate()
        {
            if (!airflowEnabled || player == null) return;

            Vector3 axis = transform.forward;
            Vector3 p = player.transform.position + Vector3.up * 0.9f - transform.position;
            float along = Vector3.Dot(p, axis);
            if (along < 0f || along > airflowLength) return;
            float radial = (p - axis * along).magnitude;
            if (radial > airflowRadius) return;

            float falloff = (1f - along / airflowLength) * (1f - radial / airflowRadius);
            Vector3 dir = (axis + Vector3.up * upwardBias).normalized;
            player.AddAcceleration(dir * (airflowStrength * falloff));
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.6f, 0.9f, 1f, 0.4f);
            Gizmos.DrawLine(transform.position, transform.position + transform.forward * airflowLength);
        }
    }
}
