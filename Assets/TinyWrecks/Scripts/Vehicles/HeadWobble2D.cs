using UnityEngine;

namespace TinyWrecks.Vehicles
{
    /// <summary>
    /// Applies an inertia-scaled, implicitly damped torsional spring toward the chassis rotation
    /// so the driver's head nods smoothly on impacts and landings with zero discrete-step jitter.
    /// </summary>
    public class HeadWobble2D : MonoBehaviour
    {
        [SerializeField] private Rigidbody2D headRb;
        [SerializeField] private Rigidbody2D chassisRb;
        [SerializeField] private float frequencyHz = 3.4f;
        [SerializeField] private float dampingRatio = 0.88f;
        [SerializeField] private float neckPivotOffset = 0.18f;

        private bool _active = true;

        public void Configure(Rigidbody2D head, Rigidbody2D chassis, float frequency, float damping, float pivotOffset)
        {
            headRb = head;
            chassisRb = chassis;
            frequencyHz = Mathf.Max(0.5f, frequency);
            dampingRatio = Mathf.Clamp(damping, 0.1f, 1.5f);
            neckPivotOffset = Mathf.Max(0f, pivotOffset);
            _active = true;
        }

        public void SetActive(bool active)
        {
            _active = active;
        }

        private void FixedUpdate()
        {
            if (!_active || headRb == null || chassisRb == null)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;
            if (dt <= 0f)
            {
                return;
            }

            float baseInertia = headRb.inertia > 0.0001f
                ? headRb.inertia
                : 0.5f * headRb.mass * 0.28f * 0.28f;
            float effectiveInertia = baseInertia + (headRb.mass * neckPivotOffset * neckPivotOffset);

            float omega = Mathf.Min(2f * Mathf.PI * frequencyHz, 0.45f / Mathf.Max(dt, 0.005f));
            float zeta = Mathf.Clamp(dampingRatio, 0.1f, 1.5f);

            float angleErrorRad = Mathf.DeltaAngle(chassisRb.rotation, headRb.rotation) * Mathf.Deg2Rad;
            float relAngVelRad = (headRb.angularVelocity - chassisRb.angularVelocity) * Mathf.Deg2Rad;

            float denom = 1f + (2f * zeta * omega * dt) + (omega * omega * dt * dt);
            float angularAccelRad = ((-omega * omega * angleErrorRad) - (2f * zeta * omega * relAngVelRad)) / denom;

            headRb.AddTorque(angularAccelRad * effectiveInertia, ForceMode2D.Force);
        }
    }
}
