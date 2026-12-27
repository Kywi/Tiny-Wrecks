using System;
using TinyWrecks.Arena;
using UnityEngine;

namespace TinyWrecks.Vehicles
{
    public enum KnockoutCause
    {
        Impact = 0,
        Explosive = 1,
        Liquid = 2
    }

    /// <summary>
    /// Vulnerable driver head collider. Triggers instant knockout when struck by an opponent vehicle,
    /// arena terrain/walls, or a KillHazard (lava/trap), while staying immune to its own vehicle.
    /// On knockout, stays visible as a bouncing physical flying helmet.
    /// </summary>
    public class DriverHead : MonoBehaviour
    {
        [SerializeField] private CircleCollider2D headCollider;
        [SerializeField] private SpriteRenderer headRenderer;

        private PhysicsMaterial2D _defaultMaterial;
        private static PhysicsMaterial2D _bouncyHelmetMaterial;

        public VehicleController OwnerVehicle { get; private set; }
        public KnockoutCause LastKnockoutCause { get; private set; } = KnockoutCause.Impact;

        public event Action<VehicleController, Vector2> OnHeadKnockedOut;

        private void Awake()
        {
            if (headCollider == null)
            {
                headCollider = GetComponent<CircleCollider2D>();
            }

            if (headCollider != null)
            {
                _defaultMaterial = headCollider.sharedMaterial;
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

        public void ForceTriggerKnockout(Vector2 impactPoint, KnockoutCause cause = KnockoutCause.Impact)
        {
            if (OwnerVehicle == null || OwnerVehicle.IsDead)
            {
                return;
            }

            LastKnockoutCause = cause;
            OnHeadKnockedOut?.Invoke(OwnerVehicle, impactPoint);
        }

        public void SetWreckedVisual(bool wrecked)
        {
            if (headCollider != null)
            {
                // Keep helmet collider & sprite active so it flies off and bounces off the floor/walls.
                headCollider.enabled = true;
                if (wrecked)
                {
                    if (_bouncyHelmetMaterial == null)
                    {
                        _bouncyHelmetMaterial = new PhysicsMaterial2D("FlyingHelmetMat")
                        {
                            bounciness = 0.58f,
                            friction = 0.25f
                        };
                    }

                    headCollider.sharedMaterial = _bouncyHelmetMaterial;
                }
                else
                {
                    headCollider.sharedMaterial = _defaultMaterial;
                    LastKnockoutCause = KnockoutCause.Impact;
                }
            }

            if (headRenderer != null)
            {
                headRenderer.enabled = true;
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

            // Ignore loose interactive wheel/wedge debris left on the arena in KOTH.
            if (otherCollider.GetComponentInParent<KothDebrisPart>() != null)
            {
                return;
            }

            // Never die from own chassis, wheels, attached parts, or same-team bots.
            VehicleController otherVehicle = otherCollider.GetComponentInParent<VehicleController>();
            if (otherVehicle == OwnerVehicle || (otherVehicle != null && otherVehicle.TeamId == OwnerVehicle.TeamId))
            {
                return;
            }

            // Ignore non-solid triggers unless they are explicit kill hazards (e.g. Sudden Death lava).
            bool isHazard = otherCollider.GetComponentInParent<KillHazard>() != null;
            if (otherCollider.isTrigger && !isHazard)
            {
                return;
            }

            LastKnockoutCause = isHazard ? KnockoutCause.Liquid : KnockoutCause.Impact;
            OnHeadKnockedOut?.Invoke(OwnerVehicle, impactPoint);
        }
    }
}
