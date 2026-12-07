using UnityEngine;

namespace TinyWrecks.Vehicles
{
    /// <summary>
    /// Forwards 2D collision callbacks from the Chassis Rigidbody2D child to VehicleController.
    /// </summary>
    public class ChassisImpactRelay : MonoBehaviour
    {
        [SerializeField] private VehicleController owner;

        private void Awake()
        {
            if (owner == null)
            {
                owner = GetComponentInParent<VehicleController>();
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (owner != null)
            {
                owner.NotifyChassisCollision(collision);
            }
        }
    }
}
