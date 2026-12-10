using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Damped harmonic springs used for every camera / arm effect so nothing ever snaps.
    /// Parameterised by frequency (Hz) and damping ratio (1 = critically damped, &lt;1 = slight overshoot).
    /// Integrated with a semi-implicit step that stays stable at low frame rates.
    /// </summary>
    public struct SpringFloat
    {
        public float Value;
        public float Velocity;

        public void Step(float target, float frequency, float damping, float dt)
        {
            if (dt <= 0f) return;
            float omega = 2f * Mathf.PI * Mathf.Max(0.01f, frequency);
            // Implicit Euler form (Ryan Juckett) - unconditionally stable.
            float f = 1f + 2f * dt * damping * omega;
            float oo = omega * omega;
            float hoo = dt * oo;
            float hhoo = dt * hoo;
            float detInv = 1f / (f + hhoo);
            float detX = f * Value + dt * Velocity + hhoo * target;
            float detV = Velocity + hoo * (target - Value);
            Value = detX * detInv;
            Velocity = detV * detInv;
        }

        public void Reset(float value)
        {
            Value = value;
            Velocity = 0f;
        }
    }

    public struct SpringVector3
    {
        public Vector3 Value;
        public Vector3 Velocity;

        public void Step(Vector3 target, float frequency, float damping, float dt)
        {
            if (dt <= 0f) return;
            float omega = 2f * Mathf.PI * Mathf.Max(0.01f, frequency);
            float f = 1f + 2f * dt * damping * omega;
            float oo = omega * omega;
            float hoo = dt * oo;
            float hhoo = dt * hoo;
            float detInv = 1f / (f + hhoo);
            Vector3 detX = f * Value + dt * Velocity + hhoo * target;
            Vector3 detV = Velocity + hoo * (target - Value);
            Value = detX * detInv;
            Velocity = detV * detInv;
        }

        public void Reset(Vector3 value)
        {
            Value = value;
            Velocity = Vector3.zero;
        }
    }
}
