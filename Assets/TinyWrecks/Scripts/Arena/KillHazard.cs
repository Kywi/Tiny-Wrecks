using TinyWrecks.Vehicles;
using UnityEngine;

namespace TinyWrecks.Arena
{
    /// <summary>
    /// Marks a trigger hazard (such as Sudden Death rising lava) that instantly knocks out
    /// any live driver whose head touches it or whose chassis submerges deeply inside it.
    /// </summary>
    public class KillHazard : MonoBehaviour
    {
        [SerializeField] private BoxCollider2D hazardCollider;

        private void Awake()
        {
            if (hazardCollider == null)
            {
                hazardCollider = GetComponent<BoxCollider2D>();
            }
        }

        public float TopY => hazardCollider != null
            ? hazardCollider.bounds.max.y
            : transform.position.y;

        private void OnTriggerStay2D(Collider2D other)
        {
            if (other == null)
            {
                return;
            }

            DriverHead head = other.GetComponent<DriverHead>();
            if (head != null)
            {
                head.ForceTriggerKnockout(other.transform.position);
                return;
            }

            // Failsafe: if a vehicle chassis is submerged well below the lava surface, trigger KO.
            VehicleController vehicle = other.GetComponentInParent<VehicleController>();
            if (vehicle != null && !vehicle.IsDead && vehicle.DriverHead != null)
            {
                if (vehicle.ChassisPosition.y < TopY - 0.85f)
                {
                    vehicle.DriverHead.ForceTriggerKnockout(vehicle.DriverHead.transform.position);
                }
            }
        }
    }
}
