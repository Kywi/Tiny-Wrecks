using System;
using TinyWrecks.Arena;
using UnityEngine;

namespace TinyWrecks.Vehicles
{
    /// <summary>
    /// Vulnerable driver head collider. Triggers instant knockout when struck by an opponent vehicle,
    /// arena terrain/walls, or a KillHazard (lava/trap), while staying immune to its own vehicle.
    /// </summary>
    public class DriverHead : MonoBehaviour
    {
        [SerializeField] private CircleCollider2D headCollider;
        [SerializeField] private SpriteRenderer headRenderer;

        public VehicleController OwnerVehicle { get; private set; }

        public event Action<VehicleController, Vector2> OnHeadKnockedOut;

        private void Awake()
        {
            if (headCollider == null)
            {
                headCollider = GetComponent<CircleCollider2D>();
            }

            if (headRenderer == null)
            {
                headRenderer = GetComponent<SpriteRenderer>();
            }
        }

        public void BindOwner(VehicleController owner)
        {
            OwnerVehicle = owner;
        }

        public void ForceTriggerKnockout(Vector2 impactPoint)
        {
            if (OwnerVehicle == null || OwnerVehicle.IsDead)
            {
                return;
            }

            OnHeadKnockedOut?.Invoke(OwnerVehicle, impactPoint);
        }

        public void SetWreckedVisual(bool wrecked)
        {
            if (headCollider != null)
            {
                headCollider.enabled = !wrecked;
            }

            if (headRenderer != null)
            {
                headRenderer.enabled = !wrecked;
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision == null || collision.collider == null)
            {
                return;
            }

            Vector2 hitPoint = collision.contactCount > 0
                ? collision.GetContact(0).point
                : (Vector2)transform.position;

            HandleContact(collision.collider, hitPoint);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null)
            {
                return;
            }

            HandleContact(other, transform.position);
        }

        private void HandleContact(Collider2D otherCollider, Vector2 impactPoint)
        {
            if (OwnerVehicle == null || OwnerVehicle.IsDead)
            {
                return;
            }

            // Never die from own chassis, wheels, or attached parts.
            VehicleController otherVehicle = otherCollider.GetComponentInParent<VehicleController>();
            if (otherVehicle == OwnerVehicle)
            {
                return;
            }

            // Ignore non-solid triggers unless they are explicit kill hazards (e.g. Sudden Death lava).
            bool isHazard = otherCollider.GetComponentInParent<KillHazard>() != null;
            if (otherCollider.isTrigger && !isHazard)
            {
                return;
            }

            OnHeadKnockedOut?.Invoke(OwnerVehicle, impactPoint);
        }
    }
}
