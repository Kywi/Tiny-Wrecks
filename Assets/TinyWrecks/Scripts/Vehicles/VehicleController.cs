using TinyWrecks.Config;
using TinyWrecks.Input;
using UnityEngine;

namespace TinyWrecks.Vehicles
{
    /// <summary>
    /// Controls a 2D physics vehicle built from sibling Rigidbody2D parts (Chassis, RearWheel, FrontWheel, DriverHead)
    /// joined by WheelJoint2D suspension and a HingeJoint2D neck. Supports driving, wheelies, jumping, and air flips.
    /// </summary>
    public class VehicleController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private VehicleConfig config;

        [Header("Physics Bodies & Joints")]
        [SerializeField] private Rigidbody2D chassisRb;
        [SerializeField] private Rigidbody2D rearWheelRb;
        [SerializeField] private Rigidbody2D frontWheelRb;
        [SerializeField] private Rigidbody2D headRb;
        [SerializeField] private WheelJoint2D rearWheelJoint;
        [SerializeField] private WheelJoint2D frontWheelJoint;
        [SerializeField] private HingeJoint2D headJoint;
        [SerializeField] private DriverHead driverHead;
        [SerializeField] private HeadWobble2D headWobble;

        [Header("Motor Calibration")]
        [Tooltip("Sign multiplier converting +X drive axis to WheelJoint2D motorSpeed.")]
        [SerializeField] private float wheelMotorSign = -1f;

        [Header("Visual Renderers")]
        [SerializeField] private BoxCollider2D chassisCollider;
        [SerializeField] private SpriteRenderer[] primaryTintRenderers;
        [SerializeField] private SpriteRenderer[] secondaryTintRenderers;
        [SerializeField] private SpriteRenderer helmetRenderer;
        [SerializeField] private Transform bodyVisual;
        [SerializeField] private Transform driverTorsoVisual;
        [SerializeField] private Transform frontAccentVisual;
        [SerializeField] private Transform rearAccentVisual;
        [SerializeField] private Transform rearWheelVisual;
        [SerializeField] private Transform frontWheelVisual;

        private PlayerInputFrame _currentInput;
        private float _currentMotorSpeed;
        private readonly Collider2D[] _wheelContactBuffer = new Collider2D[8];

        public int PlayerIndex { get; private set; }
        public int FacingDirection { get; private set; } = 1;
        public bool IsDead { get; private set; }
        public bool IsGrounded => IsWheelGrounded(rearWheelRb) || IsWheelGrounded(frontWheelRb);
        public VehicleConfig Config => config;
        public Rigidbody2D ChassisRb => chassisRb;
        public Rigidbody2D RearWheelRb => rearWheelRb;
        public Rigidbody2D FrontWheelRb => frontWheelRb;
        public Rigidbody2D HeadRb => headRb;
        public DriverHead DriverHead => driverHead;
        public Vector2 ChassisPosition => chassisRb != null ? chassisRb.position : Vector2.zero;
        public Vector2 ChassisVelocity => chassisRb != null ? chassisRb.linearVelocity : Vector2.zero;
        public float ChassisAngularVelocity => chassisRb != null ? chassisRb.angularVelocity : 0f;

        public void Initialize(int playerIndex, int facingDirection, VehicleConfig overrideConfig = null)
        {
            PlayerIndex = playerIndex;
            FacingDirection = facingDirection >= 0 ? 1 : -1;
            IsDead = false;

            if (overrideConfig != null)
            {
                config = overrideConfig;
            }

            if (config == null)
            {
                Debug.LogError($"VehicleController on {name} has no VehicleConfig assigned.");
                return;
            }

            ApplyGeometryAndMass();
            ApplyJointSetup();
            ApplySelfCollisionIgnores();
            ApplyTeamVisuals();

            if (driverHead != null)
            {
                driverHead.BindOwner(this);
                driverHead.SetWreckedVisual(false);
            }

            if (headWobble != null)
            {
                headWobble.Configure(
                    headRb,
                    chassisRb,
                    config.headWobbleFrequency,
                    config.headWobbleDampingRatio,
                    config.headRadius * 0.65f);
            }

            _currentInput = default;
            _currentMotorSpeed = 0f;
        }

        public void SetInput(PlayerInputFrame input)
        {
            _currentInput = input;
        }

        public void ExplodeAndWreck(Vector2 impactPoint)
        {
            if (IsDead)
            {
                return;
            }

            IsDead = true;
            _currentInput = default;
            _currentMotorSpeed = 0f;

            SetWheelMotors(0f, false);

            if (headJoint != null)
            {
                headJoint.enabled = false;
            }

            if (headWobble != null)
            {
                headWobble.SetActive(false);
            }

            if (driverHead != null)
            {
                driverHead.SetWreckedVisual(true);
            }

            if (primaryTintRenderers != null)
            {
                foreach (SpriteRenderer sr in primaryTintRenderers)
                {
                    if (sr != null)
                    {
                        sr.color = sr.color * 0.48f;
                    }
                }
            }

            // Scatter chassis and wheels upward/outward from the KO point for dramatic slow-mo wreckage.
            if (chassisRb != null)
            {
                Vector2 blastDir = ((Vector2)chassisRb.position - impactPoint);
                if (blastDir.sqrMagnitude < 0.01f)
                {
                    blastDir = new Vector2(-FacingDirection * 0.5f, 1f);
                }

                blastDir = (blastDir.normalized + Vector2.up * 0.9f).normalized;
                chassisRb.AddForce(blastDir * 26f, ForceMode2D.Impulse);
                chassisRb.AddTorque(-FacingDirection * 14f, ForceMode2D.Impulse);
            }

            if (rearWheelRb != null)
            {
                rearWheelRb.AddForce(new Vector2(-FacingDirection * 5f, 10f), ForceMode2D.Impulse);
            }

            if (frontWheelRb != null)
            {
                frontWheelRb.AddForce(new Vector2(FacingDirection * 5f, 10f), ForceMode2D.Impulse);
            }
        }

        private void FixedUpdate()
        {
            if (IsDead || config == null || chassisRb == null)
            {
                return;
            }

            bool rearGrounded = IsWheelGrounded(rearWheelRb);
            bool frontGrounded = IsWheelGrounded(frontWheelRb);
            bool anyWheelGrounded = rearGrounded || frontGrounded;

            float axis = _currentInput.Axis;

            // 1. Progressive wheel drive motor
            if (Mathf.Abs(axis) > 0.01f)
            {
                float targetSpeed = axis * wheelMotorSign * config.maxWheelMotorSpeed;
                float accel = config.wheelAcceleration > 0f ? config.wheelAcceleration : 3200f;
                _currentMotorSpeed = Mathf.MoveTowards(_currentMotorSpeed, targetSpeed, accel * Time.fixedDeltaTime);
                SetWheelMotors(_currentMotorSpeed, true);
            }
            else
            {
                _currentMotorSpeed = Mathf.MoveTowards(_currentMotorSpeed, 0f, 2400f * Time.fixedDeltaTime);
                SetWheelMotors(0f, false);
            }

            // 2. Air pitch rotation (and subtle wheelie pop while grounded)
            if (Mathf.Abs(axis) > 0.01f)
            {
                float torque = anyWheelGrounded ? config.groundedWheelieTorque : config.airPitchTorque;
                bool belowMaxSpin = Mathf.Abs(chassisRb.angularVelocity) < config.maxAngularSpeed ||
                                    Mathf.Sign(chassisRb.angularVelocity) != Mathf.Sign(axis);
                if (belowMaxSpin)
                {
                    chassisRb.AddTorque(axis * torque, ForceMode2D.Force);
                }
            }

            // 3. Prevent physics pinch spikes from launching vehicles upward
            if (config.maxUpwardVelocity > 0f && chassisRb.linearVelocity.y > config.maxUpwardVelocity)
            {
                chassisRb.linearVelocity = new Vector2(chassisRb.linearVelocity.x, config.maxUpwardVelocity);
            }
        }

        private bool IsWheelGrounded(Rigidbody2D wheel)
        {
            if (wheel == null)
            {
                return false;
            }

            ContactFilter2D filter = new ContactFilter2D
            {
                useTriggers = false
            };

            int hitCount = wheel.GetContacts(filter, _wheelContactBuffer);
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = _wheelContactBuffer[i];
                if (hit != null && hit.GetComponentInParent<VehicleController>() != this)
                {
                    return true;
                }
            }

            return false;
        }

        private void SetWheelMotors(float motorSpeed, bool enabled)
        {
            if (rearWheelJoint != null)
            {
                rearWheelJoint.useMotor = enabled;
                if (enabled)
                {
                    rearWheelJoint.motor = new JointMotor2D
                    {
                        motorSpeed = motorSpeed,
                        maxMotorTorque = config.maxMotorTorque
                    };
                }
            }

            if (frontWheelJoint != null)
            {
                frontWheelJoint.useMotor = enabled;
                if (enabled)
                {
                    frontWheelJoint.motor = new JointMotor2D
                    {
                        motorSpeed = motorSpeed,
                        maxMotorTorque = config.maxMotorTorque
                    };
                }
            }
        }

        private void ApplyGeometryAndMass()
        {
            // Keep all physics scales positive (1,1,1) so 2D joints never invert.
            transform.localScale = Vector3.one;

            if (chassisRb != null)
            {
                chassisRb.transform.localPosition = Vector3.zero;
                chassisRb.transform.localRotation = Quaternion.identity;
                chassisRb.transform.localScale = Vector3.one;
                chassisRb.mass = config.chassisMass;
                chassisRb.linearDamping = config.chassisLinearDamping;
                chassisRb.angularDamping = config.chassisAngularDamping;
                chassisRb.centerOfMass = new Vector2(FacingDirection * config.centerOfMassOffset.x, config.centerOfMassOffset.y);
            }

            if (chassisCollider != null)
            {
                chassisCollider.edgeRadius = 0.04f;
                chassisCollider.size = new Vector2(
                    Mathf.Max(0.2f, config.chassisSize.x - 0.08f),
                    Mathf.Max(0.2f, config.chassisSize.y - 0.08f));
            }

            if (bodyVisual != null)
            {
                bodyVisual.localPosition = Vector3.zero;
                bodyVisual.localRotation = Quaternion.identity;
                bodyVisual.localScale = new Vector3(config.chassisSize.x, config.chassisSize.y, 1f);
            }

            float wheelVisScale = config.wheelRadius / 0.44f;

            if (rearWheelRb != null)
            {
                rearWheelRb.transform.localPosition = new Vector3(-FacingDirection * config.wheelBaseHalfWidth, config.wheelMountY, 0f);
                rearWheelRb.transform.localRotation = Quaternion.identity;
                rearWheelRb.transform.localScale = Vector3.one;
                rearWheelRb.mass = config.wheelMass;
                CircleCollider2D rearCol = rearWheelRb.GetComponent<CircleCollider2D>();
                if (rearCol != null)
                {
                    rearCol.radius = config.wheelRadius;
                }

                if (rearWheelVisual != null)
                {
                    rearWheelVisual.localScale = new Vector3(wheelVisScale, wheelVisScale, 1f);
                }
            }

            if (frontWheelRb != null)
            {
                frontWheelRb.transform.localPosition = new Vector3(FacingDirection * config.wheelBaseHalfWidth, config.wheelMountY, 0f);
                frontWheelRb.transform.localRotation = Quaternion.identity;
                frontWheelRb.transform.localScale = Vector3.one;
                frontWheelRb.mass = config.wheelMass;
                CircleCollider2D frontCol = frontWheelRb.GetComponent<CircleCollider2D>();
                if (frontCol != null)
                {
                    frontCol.radius = config.wheelRadius;
                }

                if (frontWheelVisual != null)
                {
                    frontWheelVisual.localScale = new Vector3(wheelVisScale, wheelVisScale, 1f);
                }
            }

            if (headRb != null)
            {
                headRb.transform.localPosition = new Vector3(
                    FacingDirection * config.driverNeckOffset.x,
                    config.driverNeckOffset.y,
                    0f);
                headRb.transform.localRotation = Quaternion.identity;
                headRb.transform.localScale = Vector3.one;
                headRb.mass = config.headMass;
                headRb.linearDamping = 0.25f;
                headRb.angularDamping = 6.0f;
                headRb.gravityScale = 0.35f;
                CircleCollider2D headCol = headRb.GetComponent<CircleCollider2D>();
                if (headCol != null)
                {
                    headCol.radius = config.headRadius;
                }
            }

            if (driverTorsoVisual != null)
            {
                driverTorsoVisual.localPosition = new Vector3(
                    FacingDirection * config.driverNeckOffset.x,
                    config.chassisSize.y * 0.42f,
                    0f);
            }

            ApplySilhouetteAccents();
        }

        private void ApplySilhouetteAccents()
        {
            float w = config.chassisSize.x;
            float h = config.chassisSize.y;
            float dir = FacingDirection;

            Vector3 frontPos = new Vector3(dir * (0.30f * w), 0.16f * h, 0f);
            Vector3 frontScale = new Vector3(0.34f * w, 0.38f * h, 1f);
            float frontRotZ = -8f * dir;

            Vector3 rearPos = new Vector3(-dir * (0.38f * w), 0.42f * h, 0f);
            Vector3 rearScale = new Vector3(0.28f * w, 0.16f * h, 1f);
            float rearRotZ = 18f * dir;

            switch (config.visualStyle)
            {
                case VehicleVisualStyle.MonsterTruck:
                    frontPos = new Vector3(dir * (0.46f * w), -0.05f * h, 0f);
                    frontScale = new Vector3(0.16f * w, 0.55f * h, 1f);
                    frontRotZ = 0f;
                    rearPos = new Vector3(-dir * (0.26f * w), 0.36f * h, 0f);
                    rearScale = new Vector3(0.20f * w, 0.42f * h, 1f);
                    rearRotZ = 0f;
                    break;

                case VehicleVisualStyle.Formula:
                    frontPos = new Vector3(dir * (0.44f * w), -0.18f * h, 0f);
                    frontScale = new Vector3(0.28f * w, 0.28f * h, 1f);
                    frontRotZ = 0f;
                    rearPos = new Vector3(-dir * (0.44f * w), 0.65f * h, 0f);
                    rearScale = new Vector3(0.18f * w, 0.75f * h, 1f);
                    rearRotZ = 0f;
                    break;

                case VehicleVisualStyle.HeavyTruck:
                    frontPos = new Vector3(dir * (0.45f * w), 0.02f * h, 0f);
                    frontScale = new Vector3(0.14f * w, 0.68f * h, 1f);
                    frontRotZ = 0f;
                    rearPos = new Vector3(-dir * (0.24f * w), 0.36f * h, 0f);
                    rearScale = new Vector3(0.48f * w, 0.42f * h, 1f);
                    rearRotZ = 0f;
                    break;

                case VehicleVisualStyle.StuntBike:
                    frontPos = new Vector3(dir * (0.26f * w), 0.38f * h, 0f);
                    frontScale = new Vector3(0.14f * w, 0.50f * h, 1f);
                    frontRotZ = 16f * dir;
                    rearPos = new Vector3(-dir * (0.36f * w), 0.22f * h, 0f);
                    rearScale = new Vector3(0.28f * w, 0.22f * h, 1f);
                    rearRotZ = -14f * dir;
                    break;
            }

            if (frontAccentVisual != null)
            {
                frontAccentVisual.localPosition = frontPos;
                frontAccentVisual.localRotation = Quaternion.Euler(0f, 0f, frontRotZ);
                frontAccentVisual.localScale = frontScale;
            }

            if (rearAccentVisual != null)
            {
                rearAccentVisual.localPosition = rearPos;
                rearAccentVisual.localRotation = Quaternion.Euler(0f, 0f, rearRotZ);
                rearAccentVisual.localScale = rearScale;
            }
        }

        private void ApplyJointSetup()
        {
            JointSuspension2D suspension = new JointSuspension2D
            {
                frequency = config.suspensionFrequency,
                dampingRatio = config.suspensionDampingRatio,
                angle = config.suspensionAngle
            };

            if (rearWheelJoint != null && rearWheelRb != null)
            {
                rearWheelJoint.connectedBody = rearWheelRb;
                rearWheelJoint.autoConfigureConnectedAnchor = false;
                rearWheelJoint.anchor = new Vector2(-FacingDirection * config.wheelBaseHalfWidth, config.wheelMountY);
                rearWheelJoint.connectedAnchor = Vector2.zero;
                rearWheelJoint.suspension = suspension;
                rearWheelJoint.enableCollision = false;
                rearWheelJoint.useMotor = false;
            }

            if (frontWheelJoint != null && frontWheelRb != null)
            {
                frontWheelJoint.connectedBody = frontWheelRb;
                frontWheelJoint.autoConfigureConnectedAnchor = false;
                frontWheelJoint.anchor = new Vector2(FacingDirection * config.wheelBaseHalfWidth, config.wheelMountY);
                frontWheelJoint.connectedAnchor = Vector2.zero;
                frontWheelJoint.suspension = suspension;
                frontWheelJoint.enableCollision = false;
                frontWheelJoint.useMotor = false;
            }

            if (headJoint != null && chassisRb != null)
            {
                headJoint.enabled = true;
                headJoint.connectedBody = chassisRb;
                headJoint.autoConfigureConnectedAnchor = false;
                headJoint.anchor = new Vector2(0f, -config.headRadius * 0.65f);
                headJoint.connectedAnchor = new Vector2(
                    FacingDirection * config.driverNeckOffset.x,
                    config.driverNeckOffset.y - config.headRadius * 0.65f);
                headJoint.useLimits = true;
                headJoint.limits = new JointAngleLimits2D
                {
                    min = -config.headAngleLimit,
                    max = config.headAngleLimit
                };
                headJoint.enableCollision = false;
            }
        }

        private void ApplySelfCollisionIgnores()
        {
            Collider2D[] colliders = GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                for (int j = i + 1; j < colliders.Length; j++)
                {
                    if (colliders[i] != null && colliders[j] != null)
                    {
                        Physics2D.IgnoreCollision(colliders[i], colliders[j], true);
                    }
                }
            }
        }

        private void ApplyTeamVisuals()
        {
            Color primary = PlayerIndex == 0 ? Palette.Player1Primary : Palette.Player2Primary;
            Color secondary = PlayerIndex == 0 ? Palette.Player1Secondary : Palette.Player2Secondary;

            if (primaryTintRenderers != null)
            {
                foreach (SpriteRenderer sr in primaryTintRenderers)
                {
                    if (sr != null)
                    {
                        sr.color = primary;
                    }
                }
            }

            if (secondaryTintRenderers != null)
            {
                foreach (SpriteRenderer sr in secondaryTintRenderers)
                {
                    if (sr != null)
                    {
                        sr.color = secondary;
                    }
                }
            }

            if (helmetRenderer != null)
            {
                helmetRenderer.color = Palette.HelmetWhite;
                helmetRenderer.flipX = FacingDirection < 0;
            }
        }
    }
}
