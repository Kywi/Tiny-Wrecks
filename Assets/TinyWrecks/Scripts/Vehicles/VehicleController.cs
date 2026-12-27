using System.Collections;
using System.Collections.Generic;
using TinyWrecks.Config;
using TinyWrecks.Gameplay;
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
        [SerializeField] private PolygonCollider2D frontWedgeCollider;
        [SerializeField] private SpriteRenderer[] primaryTintRenderers;
        [SerializeField] private SpriteRenderer[] secondaryTintRenderers;
        [SerializeField] private SpriteRenderer helmetRenderer;
        [SerializeField] private SpriteRenderer bodyPaintRenderer;
        [SerializeField] private SpriteRenderer bodyDetailRenderer;
        [SerializeField] private SpriteRenderer rearWheelRenderer;
        [SerializeField] private SpriteRenderer frontWheelRenderer;
        [SerializeField] private Transform bodyVisual;
        [SerializeField] private Transform driverTorsoVisual;
        [SerializeField] private Transform frontAccentVisual;
        [SerializeField] private Transform rearAccentVisual;
        [SerializeField] private Transform rearWheelVisual;
        [SerializeField] private Transform frontWheelVisual;
        [SerializeField] private Transform rearStrutVisual;
        [SerializeField] private Transform frontStrutVisual;

        private PlayerInputFrame _currentInput;
        private float _currentMotorSpeed;
        private readonly Collider2D[] _wheelContactBuffer = new Collider2D[8];
        private bool _wasRearGrounded;
        private bool _wasFrontGrounded;
        private float _peelDustTimer;
        private float _scrapeSparkTimer;
        private float _nitroFlameTimer;
        private float _damageSmokeTimer;
        private float _airborneTimer;
        private float _scaleMultiplier = 1f;
        private float _motorMultiplier = 1f;
        private float _wheelieSnapTimer;
        private float _wheelieSnapCooldown;
        private bool _wasThrottleHeld;
        private float _lastDriveSign;
        private float _lastDriveTime;
        private GameObject _severedWedgeInstance;
        private Coroutine _flashRoutine;

        public int PlayerIndex { get; private set; }
        public int TeamId { get; private set; }
        public int FacingDirection { get; private set; } = 1;
        public bool IsDead { get; private set; }
        public bool IsRearWheelAttached { get; private set; } = true;
        public bool IsFrontWheelAttached { get; private set; } = true;
        public bool IsFrontWedgeAttached { get; private set; }
        public bool IsDamaged => !IsDead && (!IsRearWheelAttached || !IsFrontWheelAttached || (config != null && config.hasFrontWedgeCollider && !IsFrontWedgeAttached));
        public PolygonCollider2D FrontWedgeCollider => frontWedgeCollider;
        public bool IsGrounded =>
            IsWheelGrounded(rearWheelRb) ||
            IsWheelGrounded(frontWheelRb) ||
            ((!IsRearWheelAttached || !IsFrontWheelAttached) && IsChassisGrounded());
        public VehicleConfig Config => config;
        public Rigidbody2D ChassisRb => chassisRb;
        public Rigidbody2D RearWheelRb => rearWheelRb;
        public Rigidbody2D FrontWheelRb => frontWheelRb;
        public Rigidbody2D HeadRb => headRb;
        public DriverHead DriverHead => driverHead;
        public Vector2 ChassisPosition => chassisRb != null ? chassisRb.position : Vector2.zero;
        public Vector2 ChassisVelocity => chassisRb != null ? chassisRb.linearVelocity : Vector2.zero;
        public float ChassisAngularVelocity => chassisRb != null ? chassisRb.angularVelocity : 0f;
        public float NormalizedEngineLoad => IsDead || config == null
            ? 0f
            : Mathf.Clamp01(Mathf.Abs(_currentMotorSpeed) / Mathf.Max(1f, config.maxWheelMotorSpeed * _motorMultiplier));
        public bool HasThrottle => !IsDead && Mathf.Abs(_currentInput.Axis) > 0.05f;
        public float ScaleMultiplier => _scaleMultiplier;
        public float CurrentTotalMass => config == null
            ? 6.0f * _scaleMultiplier * _scaleMultiplier
            : (config.chassisMass + config.headMass +
               (IsRearWheelAttached ? config.wheelMass : 0f) +
               (IsFrontWheelAttached ? config.wheelMass : 0f)) * (_scaleMultiplier * _scaleMultiplier);

        public void Initialize(
            int playerIndex,
            int facingDirection,
            VehicleConfig overrideConfig = null,
            float scaleMultiplier = 1f,
            float motorMultiplier = 1f)
        {
            PlayerIndex = playerIndex;
            TeamId = playerIndex == 0 ? 0 : 1;
            FacingDirection = facingDirection >= 0 ? 1 : -1;
            _scaleMultiplier = Mathf.Clamp(scaleMultiplier, 0.5f, 2.2f);
            _motorMultiplier = Mathf.Clamp(motorMultiplier, 0.5f, 2.2f);
            _wheelieSnapTimer = 0f;
            _wheelieSnapCooldown = 0f;
            _wasThrottleHeld = false;
            _lastDriveSign = 0f;
            _lastDriveTime = -10f;
            IsDead = false;

            if (frontWheelRb != null && !frontWheelRb.gameObject.activeSelf)
            {
                frontWheelRb.gameObject.SetActive(true);
            }

            if (rearWheelRb != null && !rearWheelRb.gameObject.activeSelf)
            {
                rearWheelRb.gameObject.SetActive(true);
            }

            if (_severedWedgeInstance != null)
            {
                Destroy(_severedWedgeInstance);
                _severedWedgeInstance = null;
            }

            if (overrideConfig != null)
            {
                config = overrideConfig;
            }

            if (config == null)
            {
                Debug.LogError($"VehicleController on {name} has no VehicleConfig assigned.");
                return;
            }

            IsRearWheelAttached = true;
            IsFrontWheelAttached = true;
            IsFrontWedgeAttached = config.hasFrontWedgeCollider &&
                                   config.frontWedgePoints != null &&
                                   config.frontWedgePoints.Length >= 3;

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

            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
                _flashRoutine = null;
            }

            _currentInput = default;
            _currentMotorSpeed = 0f;
            _wasRearGrounded = false;
            _wasFrontGrounded = false;
            _peelDustTimer = 0f;
            _scrapeSparkTimer = 0f;
            _nitroFlameTimer = 0f;
            _damageSmokeTimer = 0f;
            _airborneTimer = 0f;
        }

        public void SetInput(PlayerInputFrame input)
        {
            _currentInput = input;
        }

        public void NotifyChassisCollision(Collision2D collision)
        {
            if (IsDead || collision == null || collision.collider == null)
            {
                return;
            }

            if (collision.collider.GetComponentInParent<VehicleController>() == this)
            {
                return;
            }

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < 3.2f)
            {
                return;
            }

            Vector2 hitPoint = collision.contactCount > 0
                ? collision.GetContact(0).point
                : ChassisPosition;

            ArenaVfxManager.Instance?.EmitSparks(hitPoint, impactSpeed >= 8.5f ? 11 : 5);
            ArcadeAudioManager.Instance?.PlayImpact(Mathf.InverseLerp(3.2f, 14f, impactSpeed));

            VehicleController otherVehicle = collision.collider.GetComponentInParent<VehicleController>();
            if (otherVehicle != null && otherVehicle != this && impactSpeed >= 9.5f)
            {
                MatchManager.Instance?.TriggerHitStop(0.036f, 0.16f);
            }
        }

        public void ApplyOneWheelMutator()
        {
            if (IsDead || !IsFrontWheelAttached)
            {
                return;
            }

            IsFrontWheelAttached = false;
            if (frontWheelJoint != null)
            {
                frontWheelJoint.useMotor = false;
                frontWheelJoint.enabled = false;
            }

            if (frontStrutVisual != null)
            {
                frontStrutVisual.gameObject.SetActive(false);
            }

            if (frontWheelRb != null)
            {
                frontWheelRb.gameObject.SetActive(false);
            }
        }

        public bool TrySeverWheel(Rigidbody2D wheelRb, Vector2 launchDir, float launchImpulse, float spinDegPerSec)
        {
            if (IsDead || wheelRb == null)
            {
                return false;
            }

            if (wheelRb == rearWheelRb && IsRearWheelAttached)
            {
                IsRearWheelAttached = false;
                if (rearWheelJoint != null)
                {
                    rearWheelJoint.useMotor = false;
                    rearWheelJoint.enabled = false;
                }

                if (rearStrutVisual != null)
                {
                    rearStrutVisual.gameObject.SetActive(false);
                }
            }
            else if (wheelRb == frontWheelRb && IsFrontWheelAttached)
            {
                IsFrontWheelAttached = false;
                if (frontWheelJoint != null)
                {
                    frontWheelJoint.useMotor = false;
                    frontWheelJoint.enabled = false;
                }

                if (frontStrutVisual != null)
                {
                    frontStrutVisual.gameObject.SetActive(false);
                }
            }
            else
            {
                return false;
            }

            wheelRb.linearVelocity = Vector2.zero;
            wheelRb.AddForce(launchDir * launchImpulse, ForceMode2D.Impulse);
            wheelRb.angularVelocity = spinDegPerSec;

            if (chassisRb != null)
            {
                chassisRb.AddForce((-launchDir * 4.5f + Vector2.up * 2.2f), ForceMode2D.Impulse);
            }

            MatchManager.Instance?.TriggerHitStop(0.048f, 0.24f);
            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
            }

            _flashRoutine = StartCoroutine(HitFlashRoutine());
            return true;
        }

        public bool TrySeverFrontWedge(Vector2 hitPoint, Vector2 launchDir, float launchImpulse, float spinDegPerSec)
        {
            if (IsDead || !IsFrontWedgeAttached || frontWedgeCollider == null || !frontWedgeCollider.enabled)
            {
                return false;
            }

            IsFrontWedgeAttached = false;
            frontWedgeCollider.enabled = false;

            if (bodyDetailRenderer != null && config != null && config.brokenBodyDetailSprite != null)
            {
                bodyDetailRenderer.sprite = config.brokenBodyDetailSprite;
            }

            Quaternion spawnRot = chassisRb != null ? chassisRb.transform.rotation : Quaternion.identity;
            _severedWedgeInstance = new GameObject("SeveredWedge");
            _severedWedgeInstance.transform.SetParent(transform, true);
            _severedWedgeInstance.transform.SetPositionAndRotation(hitPoint, spawnRot);

            SpriteRenderer sr = _severedWedgeInstance.AddComponent<SpriteRenderer>();
            sr.sprite = config != null ? config.severedWedgeSprite : null;
            sr.flipX = FacingDirection < 0;
            sr.sortingOrder = 5;
            sr.color = Color.white;

            Rigidbody2D wedgeRb = _severedWedgeInstance.AddComponent<Rigidbody2D>();
            wedgeRb.mass = 0.7f;
            wedgeRb.linearDamping = 0.08f;
            wedgeRb.angularDamping = 0.2f;
            wedgeRb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            wedgeRb.interpolation = RigidbodyInterpolation2D.Interpolate;

            BoxCollider2D wedgeCol = _severedWedgeInstance.AddComponent<BoxCollider2D>();
            wedgeCol.size = new Vector2(0.72f, 0.20f);
            wedgeCol.sharedMaterial = chassisCollider != null ? chassisCollider.sharedMaterial : null;

            Collider2D[] ownColliders = GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < ownColliders.Length; i++)
            {
                if (ownColliders[i] != null && ownColliders[i] != wedgeCol && ownColliders[i].enabled)
                {
                    Physics2D.IgnoreCollision(wedgeCol, ownColliders[i], true);
                }
            }

            wedgeRb.AddForce(launchDir * launchImpulse, ForceMode2D.Impulse);
            wedgeRb.angularVelocity = spinDegPerSec;

            if (chassisRb != null)
            {
                chassisRb.AddForce((-launchDir * 5.0f + Vector2.up * 2.0f), ForceMode2D.Impulse);
            }

            MatchManager.Instance?.TriggerHitStop(0.048f, 0.24f);
            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
            }

            _flashRoutine = StartCoroutine(HitFlashRoutine());
            return true;
        }

        public void ExplodeAndWreck(Vector2 impactPoint, KnockoutCause cause = KnockoutCause.Impact)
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

            if (cause == KnockoutCause.Explosive)
            {
                ArcadeAudioManager.Instance?.PlayKoExplosion();
            }
            else
            {
                ArcadeAudioManager.Instance?.PlayHeadKnockout();
            }

            if (bodyPaintRenderer != null)
            {
                bodyPaintRenderer.color = bodyPaintRenderer.color * 0.48f;
            }

            if (primaryTintRenderers != null)
            {
                foreach (SpriteRenderer sr in primaryTintRenderers)
                {
                    if (sr != null && sr != bodyPaintRenderer)
                    {
                        sr.color = sr.color * 0.48f;
                    }
                }
            }

            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
            }

            _flashRoutine = StartCoroutine(HitFlashRoutine());

            // Launch the detached helmet upward & spinning away from the hit point.
            if (headRb != null)
            {
                headRb.gravityScale = 1.0f;
                headRb.angularDamping = 0.35f;
                headRb.linearDamping = 0.08f;

                Vector2 away = headRb.position - impactPoint;
                Vector2 headLaunchDir = away.sqrMagnitude > 0.02f
                    ? (away.normalized + Vector2.up * 1.15f).normalized
                    : new Vector2(-FacingDirection * 0.45f, 1f).normalized;
                headRb.linearVelocity = Vector2.zero;
                headRb.AddForce(headLaunchDir * (headRb.mass * 10.5f), ForceMode2D.Impulse);
                headRb.angularVelocity = -FacingDirection * Random.Range(420f, 680f);
            }

            // Break apart both wheels and hide suspension struts so lines never stretch across the arena.
            IsRearWheelAttached = false;
            IsFrontWheelAttached = false;
            if (rearWheelJoint != null)
            {
                rearWheelJoint.useMotor = false;
                rearWheelJoint.enabled = false;
            }

            if (frontWheelJoint != null)
            {
                frontWheelJoint.useMotor = false;
                frontWheelJoint.enabled = false;
            }

            if (rearStrutVisual != null)
            {
                rearStrutVisual.gameObject.SetActive(false);
            }

            if (frontStrutVisual != null)
            {
                frontStrutVisual.gameObject.SetActive(false);
            }

            // Scatter chassis and detached wheels upward/outward for crisp slow-mo wreckage.
            if (chassisRb != null)
            {
                Vector2 blastDir = ((Vector2)chassisRb.position - impactPoint);
                if (blastDir.sqrMagnitude < 0.01f)
                {
                    blastDir = new Vector2(-FacingDirection * 0.5f, 1f);
                }

                blastDir = (blastDir.normalized + Vector2.up * 0.9f).normalized;
                chassisRb.AddForce(blastDir * 18f, ForceMode2D.Impulse);
                chassisRb.AddTorque(-FacingDirection * 12f, ForceMode2D.Impulse);
            }

            if (rearWheelRb != null)
            {
                rearWheelRb.AddForce(new Vector2(-FacingDirection * 6.5f - 2.0f, 9.5f), ForceMode2D.Impulse);
                rearWheelRb.angularVelocity = Random.Range(320f, 540f);
            }

            if (frontWheelRb != null)
            {
                frontWheelRb.AddForce(new Vector2(FacingDirection * 6.5f + 2.0f, 10.5f), ForceMode2D.Impulse);
                frontWheelRb.angularVelocity = -Random.Range(320f, 540f);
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
            bool crippled = !IsRearWheelAttached || !IsFrontWheelAttached;
            bool chassisScraping = crippled && IsChassisGrounded();

            if (ArenaVfxManager.Instance != null)
            {
                float vy = chassisRb.linearVelocity.y;
                if (!_wasRearGrounded && rearGrounded && vy < -2.4f && rearWheelRb != null)
                {
                    ArenaVfxManager.Instance.EmitDust(rearWheelRb.position + Vector2.down * (config.wheelRadius * 0.8f), 5);
                }

                if (!_wasFrontGrounded && frontGrounded && vy < -2.4f && frontWheelRb != null)
                {
                    ArenaVfxManager.Instance.EmitDust(frontWheelRb.position + Vector2.down * (config.wheelRadius * 0.8f), 5);
                }

                _peelDustTimer -= Time.fixedDeltaTime;
                bool isIce = ArenaVfxManager.Instance.IsIceSurface;
                if (anyWheelGrounded && Mathf.Abs(_currentInput.Axis) > 0.1f && _peelDustTimer <= 0f)
                {
                    float speedX = Mathf.Abs(chassisRb.linearVelocity.x);
                    if (isIce && speedX > 1.5f)
                    {
                        Rigidbody2D sprayWheel = rearGrounded ? rearWheelRb : frontWheelRb;
                        if (sprayWheel != null)
                        {
                            ArenaVfxManager.Instance.EmitIceSpray(
                                sprayWheel.position + Vector2.down * (config.wheelRadius * 0.8f),
                                5);
                        }

                        _peelDustTimer = 0.08f;
                    }
                    else if (speedX < 4.5f)
                    {
                        Rigidbody2D dustWheel = rearGrounded ? rearWheelRb : frontWheelRb;
                        if (dustWheel != null)
                        {
                            ArenaVfxManager.Instance.EmitDust(
                                dustWheel.position + Vector2.down * (config.wheelRadius * 0.8f),
                                3);
                        }

                        _peelDustTimer = isIce ? 0.08f : 0.12f;
                    }
                    else
                    {
                        _peelDustTimer = 0.12f;
                    }
                }

                _scrapeSparkTimer -= Time.fixedDeltaTime;
                if (chassisScraping && _scrapeSparkTimer <= 0f && chassisRb.linearVelocity.sqrMagnitude > 3.2f)
                {
                    ArenaVfxManager.Instance.EmitSparks(
                        chassisRb.position + Vector2.down * (config.chassisSize.y * 0.42f),
                        4);
                    _scrapeSparkTimer = 0.09f;
                }

                _nitroFlameTimer -= Time.fixedDeltaTime;
                if (ArenaVfxManager.Instance.IsNitroActive && HasThrottle && _nitroFlameTimer <= 0f)
                {
                    Vector2 exhaustPos = chassisRb.transform.TransformPoint(new Vector3(-FacingDirection * config.chassisSize.x * 0.48f, 0.02f, 0f));
                    Vector2 exhaustDir = -(Vector2)(chassisRb.transform.right * FacingDirection);
                    ArenaVfxManager.Instance.EmitNitroFlame(exhaustPos, exhaustDir, 2);
                    _nitroFlameTimer = 0.035f;
                }

                _damageSmokeTimer -= Time.fixedDeltaTime;
                if (IsDamaged && _damageSmokeTimer <= 0f)
                {
                    ArenaVfxManager.Instance.EmitDamageSmoke(chassisRb.position + Vector2.up * 0.15f, 1);
                    if (Random.value < 0.25f)
                    {
                        ArenaVfxManager.Instance.EmitSparks(chassisRb.position + Vector2.up * 0.08f, 2);
                    }

                    _damageSmokeTimer = 0.11f;
                }
            }

            _wasRearGrounded = rearGrounded;
            _wasFrontGrounded = frontGrounded;

            bool onSurface = anyWheelGrounded || chassisScraping;
            _airborneTimer = onSurface ? 0f : (_airborneTimer + Time.fixedDeltaTime);
            bool trueAirborne = _airborneTimer > 0.08f;

            chassisRb.angularDamping = trueAirborne
                ? config.chassisAngularDamping * 0.18f
                : config.chassisAngularDamping;

            float axis = _currentInput.Axis;

            if (trueAirborne)
            {
                _wheelieSnapTimer = 0f;
            }
            else if (_wheelieSnapTimer > 0f)
            {
                _wheelieSnapTimer = Mathf.Max(0f, _wheelieSnapTimer - Time.fixedDeltaTime);
            }

            if (_wheelieSnapCooldown > 0f)
            {
                _wheelieSnapCooldown = Mathf.Max(0f, _wheelieSnapCooldown - Time.fixedDeltaTime);
            }

            bool throttleHeld = Mathf.Abs(axis) > 0.05f;
            if (throttleHeld && !trueAirborne && anyWheelGrounded)
            {
                float driveSign = Mathf.Sign(axis);
                bool rapidReversal = _lastDriveSign != 0f &&
                                     driveSign != _lastDriveSign &&
                                     (Time.time - _lastDriveTime) < 0.34f &&
                                     _wheelieSnapCooldown <= 0f;
                bool lowSpeedRockLaunch = chassisRb.linearVelocity.x * driveSign > -3.5f;
                if (rapidReversal && lowSpeedRockLaunch)
                {
                    _wheelieSnapTimer = 0.28f;
                    _wheelieSnapCooldown = 0.60f;
                }

                _lastDriveSign = driveSign;
                _lastDriveTime = Time.time;
            }

            bool isIntentionalWheelieSnap = _wheelieSnapTimer > 0f;
            bool activelyBraking = !trueAirborne && anyWheelGrounded && !isIntentionalWheelieSnap &&
                                   Mathf.Abs(axis) > 0.05f &&
                                   chassisRb.linearVelocity.x * axis < -1.25f;

            // 1. Progressive wheel drive motor
            if (Mathf.Abs(axis) > 0.01f)
            {
                float maxSpeed = config.maxWheelMotorSpeed * _motorMultiplier;
                if (!_wasThrottleHeld && throttleHeld && anyWheelGrounded)
                {
                    float avgWheelSpin = 0f;
                    int wheelCount = 0;
                    if (rearWheelRb != null && IsRearWheelAttached) { avgWheelSpin += rearWheelRb.angularVelocity; wheelCount++; }
                    if (frontWheelRb != null && IsFrontWheelAttached) { avgWheelSpin += frontWheelRb.angularVelocity; wheelCount++; }
                    if (wheelCount > 0)
                    {
                        _currentMotorSpeed = Mathf.Clamp(avgWheelSpin / wheelCount, -maxSpeed, maxSpeed);
                    }
                }

                if (activelyBraking)
                {
                    float brakeDecel = (config.wheelAcceleration > 0f ? config.wheelAcceleration : 3200f) * 1.40f * _motorMultiplier;
                    _currentMotorSpeed = Mathf.MoveTowards(_currentMotorSpeed, 0f, brakeDecel * Time.fixedDeltaTime);
                    float brakeTorqueScale = Mathf.Clamp(0.65f + (config.chassisMass - 4.2f) * 0.09f, 0.65f, 0.96f);
                    SetWheelMotors(_currentMotorSpeed, true, brakeTorqueScale);
                }
                else
                {
                    float targetSpeed = axis * wheelMotorSign * maxSpeed;
                    float accel = (config.wheelAcceleration > 0f ? config.wheelAcceleration : 3200f) * _motorMultiplier;
                    _currentMotorSpeed = Mathf.MoveTowards(_currentMotorSpeed, targetSpeed, accel * Time.fixedDeltaTime);
                    SetWheelMotors(_currentMotorSpeed, true, 1f);
                }
            }
            else
            {
                _currentMotorSpeed = Mathf.MoveTowards(_currentMotorSpeed, 0f, 2400f * Time.fixedDeltaTime);
                SetWheelMotors(0f, false);
            }

            _wasThrottleHeld = throttleHeld;

            // 2. Mass-scaled air pitch rotation & active 1-wheel / 0-wheel stabilizer
            if (Mathf.Abs(axis) > 0.01f)
            {
                bool zeroWheels = !IsRearWheelAttached && !IsFrontWheelAttached;
                bool singleWheel = IsRearWheelAttached ^ IsFrontWheelAttached;
                bool belowMaxSpin = Mathf.Abs(chassisRb.angularVelocity) < config.maxAngularSpeed ||
                                    Mathf.Sign(chassisRb.angularVelocity) != Mathf.Sign(axis);

                if (zeroWheels)
                {
                    if (belowMaxSpin)
                    {
                        float rockTorque = GetEffectiveAirPitchTorque(axis) * (chassisScraping ? 0.55f : 1f);
                        chassisRb.AddTorque(axis * rockTorque, ForceMode2D.Force);
                    }

                    if (chassisScraping)
                    {
                        chassisRb.AddForce(new Vector2(axis * config.chassisMass * 4.8f, 0f), ForceMode2D.Force);
                    }
                }
                else if (singleWheel && !trueAirborne)
                {
                    float currentAngle = Mathf.DeltaAngle(0f, chassisRb.rotation);
                    if (Mathf.Abs(currentAngle) < 75f)
                    {
                        float missingSideX = !IsFrontWheelAttached ? FacingDirection : -FacingDirection;
                        float gravTorque = config.chassisMass * 12.5f * config.wheelBaseHalfWidth;
                        float targetAngle = missingSideX * 8f;
                        float angleErr = Mathf.DeltaAngle(currentAngle, targetAngle);
                        float ff = missingSideX * gravTorque * 0.85f * Mathf.Cos(currentAngle * Mathf.Deg2Rad);
                        float pd = (angleErr * 0.045f - chassisRb.angularVelocity * 0.012f) * gravTorque;
                        float assistTorque = Mathf.Clamp(ff + pd, -gravTorque * 1.35f, gravTorque * 1.35f);
                        chassisRb.AddTorque(assistTorque, ForceMode2D.Force);
                    }
                    else if (belowMaxSpin)
                    {
                        chassisRb.AddTorque(axis * GetEffectiveAirPitchTorque(axis), ForceMode2D.Force);
                    }
                }
                else if (!trueAirborne)
                {
                    if (isIntentionalWheelieSnap && belowMaxSpin)
                    {
                        float torque = GetGroundedWheelieTorque(axis);
                        if (torque > 0f)
                        {
                            chassisRb.AddTorque(axis * torque, ForceMode2D.Force);
                        }
                    }
                }
                else if (belowMaxSpin)
                {
                    float torque = GetEffectiveAirPitchTorque(axis);
                    chassisRb.AddTorque(axis * torque, ForceMode2D.Force);
                }
            }

            // 3. Prevent physics pinch spikes from launching vehicles upward
            if (config.maxUpwardVelocity > 0f && chassisRb.linearVelocity.y > config.maxUpwardVelocity)
            {
                chassisRb.linearVelocity = new Vector2(chassisRb.linearVelocity.x, config.maxUpwardVelocity);
            }
        }

        private void LateUpdate()
        {
            UpdateSuspensionStruts();
        }

        private float GetGroundedWheelieTorque(float axis)
        {
            if (chassisRb == null || config == null || Mathf.Abs(axis) < 0.01f)
            {
                return 0f;
            }

            if (_wheelieSnapTimer <= 0f || chassisRb.linearVelocity.y > 2.0f)
            {
                return 0f;
            }

            float currentAngle = Mathf.DeltaAngle(0f, chassisRb.rotation);
            float signedLeadTilt = currentAngle * Mathf.Sign(axis);
            float angleEnvelope = Mathf.Clamp01((25f - signedLeadTilt) / 10f);

            float forkliftForwardPenalty = 1f;
            if (config.visualStyle == VehicleVisualStyle.Forklift &&
                IsFrontWedgeAttached &&
                axis * FacingDirection > 0f)
            {
                forkliftForwardPenalty = 0.15f;
            }

            float snapMult = 1.80f;
            float scaleTorque = _scaleMultiplier * _scaleMultiplier * _scaleMultiplier;
            float gravScale = Mathf.Clamp(Mathf.Abs(Physics2D.gravity.y) / 12.5f, 0.45f, 1.15f);
            return config.groundedWheelieTorque * snapMult * angleEnvelope * forkliftForwardPenalty * scaleTorque * gravScale;
        }

        private float GetEffectiveAirPitchTorque(float axis)
        {
            const float referenceMass = 6.0f;
            float unscaledMass = config.chassisMass + config.headMass + 2f * config.wheelMass;
            float massRatio = referenceMass / Mathf.Max(2.5f, unscaledMass);
            float massScale = Mathf.Clamp(Mathf.Pow(massRatio, 0.55f), 0.45f, 1.35f);
            float scaleTorque = _scaleMultiplier * _scaleMultiplier * _scaleMultiplier;
            float torque = config.airPitchTorque * massScale * scaleTorque;

            if (chassisRb != null &&
                Mathf.Abs(chassisRb.angularVelocity) > 25f &&
                Mathf.Sign(chassisRb.angularVelocity) != Mathf.Sign(axis))
            {
                torque *= 1.30f;
            }

            return torque;
        }

        private bool IsWheelGrounded(Rigidbody2D wheel)
        {
            if (wheel == null)
            {
                return false;
            }

            if ((wheel == rearWheelRb && !IsRearWheelAttached) ||
                (wheel == frontWheelRb && !IsFrontWheelAttached))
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

        private bool IsChassisGrounded()
        {
            if (chassisRb == null)
            {
                return false;
            }

            ContactFilter2D filter = new ContactFilter2D
            {
                useTriggers = false
            };

            int hitCount = chassisRb.GetContacts(filter, _wheelContactBuffer);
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

        private void SetWheelMotors(float motorSpeed, bool enabled, float torqueScale = 1f)
        {
            bool singleWheelLeft = IsRearWheelAttached ^ IsFrontWheelAttached;
            float baseTorque = singleWheelLeft ? config.maxMotorTorque * 1.45f : config.maxMotorTorque;
            float motorTorque = baseTorque * (_scaleMultiplier * _scaleMultiplier) * _motorMultiplier * torqueScale;

            if (rearWheelJoint != null && IsRearWheelAttached && rearWheelJoint.enabled)
            {
                rearWheelJoint.useMotor = enabled;
                if (enabled)
                {
                    rearWheelJoint.motor = new JointMotor2D
                    {
                        motorSpeed = motorSpeed,
                        maxMotorTorque = motorTorque
                    };
                }
            }

            if (frontWheelJoint != null && IsFrontWheelAttached && frontWheelJoint.enabled)
            {
                frontWheelJoint.useMotor = enabled;
                if (enabled)
                {
                    frontWheelJoint.motor = new JointMotor2D
                    {
                        motorSpeed = motorSpeed,
                        maxMotorTorque = motorTorque
                    };
                }
            }
        }

        private void ApplyGeometryAndMass()
        {
            // Keep all physics scales positive (1,1,1) so 2D joints never invert.
            transform.localScale = Vector3.one;
            float s = Mathf.Max(0.5f, _scaleMultiplier);
            float massScale = s * s;

            if (chassisRb != null)
            {
                chassisRb.transform.localPosition = Vector3.zero;
                chassisRb.transform.localRotation = Quaternion.identity;
                chassisRb.transform.localScale = Vector3.one;
                chassisRb.mass = config.chassisMass * massScale;
                chassisRb.linearDamping = config.chassisLinearDamping;
                chassisRb.angularDamping = config.chassisAngularDamping;
                chassisRb.centerOfMass = new Vector2(FacingDirection * config.centerOfMassOffset.x, config.centerOfMassOffset.y) * s;
            }

            if (chassisCollider != null)
            {
                chassisCollider.edgeRadius = 0.04f;
                chassisCollider.size = new Vector2(
                    Mathf.Max(0.2f, config.chassisSize.x * s - 0.08f),
                    Mathf.Max(0.2f, config.chassisSize.y * s - 0.08f));
            }

            if (frontWedgeCollider != null)
            {
                if (config.hasFrontWedgeCollider && config.frontWedgePoints != null && config.frontWedgePoints.Length >= 3)
                {
                    Vector2[] pts = new Vector2[config.frontWedgePoints.Length];
                    for (int i = 0; i < config.frontWedgePoints.Length; i++)
                    {
                        Vector2 p = config.frontWedgePoints[i] * s;
                        pts[i] = new Vector2(FacingDirection * p.x, p.y);
                    }

                    frontWedgeCollider.points = pts;
                    frontWedgeCollider.enabled = true;
                }
                else
                {
                    frontWedgeCollider.enabled = false;
                }
            }

            bool hasPixelSprite = bodyPaintRenderer != null && config.bodyPaintSprite != null;
            if (bodyVisual != null)
            {
                bodyVisual.localRotation = Quaternion.identity;
                if (hasPixelSprite)
                {
                    bodyVisual.localPosition = new Vector3(
                        FacingDirection * config.bodyVisualOffset.x * s,
                        config.bodyVisualOffset.y * s,
                        0f);
                    bodyVisual.localScale = new Vector3(s, s, 1f);
                }
                else
                {
                    bodyVisual.localPosition = Vector3.zero;
                    bodyVisual.localScale = new Vector3(config.chassisSize.x * s, config.chassisSize.y * s, 1f);
                }
            }

            if (bodyPaintRenderer != null && hasPixelSprite)
            {
                bodyPaintRenderer.sprite = config.bodyPaintSprite;
                bodyPaintRenderer.flipX = FacingDirection < 0;
            }

            if (bodyDetailRenderer != null)
            {
                if (hasPixelSprite && config.bodyDetailSprite != null)
                {
                    bodyDetailRenderer.enabled = true;
                    bodyDetailRenderer.sprite = config.bodyDetailSprite;
                    bodyDetailRenderer.flipX = FacingDirection < 0;
                    bodyDetailRenderer.color = Color.white;
                }
                else
                {
                    bodyDetailRenderer.enabled = false;
                }
            }

            if (rearWheelRenderer != null && config.wheelSprite != null)
            {
                rearWheelRenderer.sprite = config.wheelSprite;
            }

            if (frontWheelRenderer != null && config.wheelSprite != null)
            {
                frontWheelRenderer.sprite = config.wheelSprite;
            }

            float wheelVisScale = (config.wheelRadius * s) / 0.44f;
            if (config.wheelSprite != null)
            {
                float spriteRadius = Mathf.Max(0.05f, config.wheelSprite.bounds.extents.x);
                wheelVisScale = (config.wheelRadius * s) / spriteRadius;
            }

            if (rearWheelRb != null)
            {
                rearWheelRb.transform.localPosition = new Vector3(-FacingDirection * config.wheelBaseHalfWidth * s, config.wheelMountY * s, 0f);
                rearWheelRb.transform.localRotation = Quaternion.identity;
                rearWheelRb.transform.localScale = Vector3.one;
                rearWheelRb.mass = config.wheelMass * massScale;
                CircleCollider2D rearCol = rearWheelRb.GetComponent<CircleCollider2D>();
                if (rearCol != null)
                {
                    rearCol.radius = config.wheelRadius * s;
                }

                if (rearWheelVisual != null)
                {
                    rearWheelVisual.localScale = new Vector3(wheelVisScale, wheelVisScale, 1f);
                }
            }

            if (frontWheelRb != null)
            {
                frontWheelRb.transform.localPosition = new Vector3(FacingDirection * config.wheelBaseHalfWidth * s, config.wheelMountY * s, 0f);
                frontWheelRb.transform.localRotation = Quaternion.identity;
                frontWheelRb.transform.localScale = Vector3.one;
                frontWheelRb.mass = config.wheelMass * massScale;
                CircleCollider2D frontCol = frontWheelRb.GetComponent<CircleCollider2D>();
                if (frontCol != null)
                {
                    frontCol.radius = config.wheelRadius * s;
                }

                if (frontWheelVisual != null)
                {
                    frontWheelVisual.localScale = new Vector3(wheelVisScale, wheelVisScale, 1f);
                }
            }

            if (headRb != null)
            {
                headRb.transform.localPosition = new Vector3(
                    FacingDirection * config.driverNeckOffset.x * s,
                    config.driverNeckOffset.y * s,
                    0f);
                headRb.transform.localRotation = Quaternion.identity;
                headRb.transform.localScale = Vector3.one;
                headRb.mass = config.headMass * massScale;
                headRb.linearDamping = 0.25f;
                headRb.angularDamping = 6.0f;
                headRb.gravityScale = 0.35f;
                CircleCollider2D headCol = headRb.GetComponent<CircleCollider2D>();
                if (headCol != null)
                {
                    headCol.radius = config.headRadius * s;
                }
            }

            if (helmetRenderer != null && headRb != null && helmetRenderer.transform != headRb.transform)
            {
                helmetRenderer.transform.localScale = new Vector3(s, s, 1f);
            }

            if (driverTorsoVisual != null)
            {
                driverTorsoVisual.localPosition = new Vector3(
                    FacingDirection * config.driverNeckOffset.x * s,
                    config.chassisSize.y * 0.42f * s,
                    0f);
                driverTorsoVisual.localScale = new Vector3(0.65f * s, 0.75f * s, 1f);
            }

            ApplySilhouetteAccents();
            UpdateSuspensionStruts();
        }

        private void UpdateSuspensionStruts()
        {
            if (chassisRb == null || config == null)
            {
                return;
            }

            if (IsRearWheelAttached)
            {
                UpdateSingleStrut(
                    rearStrutVisual,
                    new Vector2(-FacingDirection * config.wheelBaseHalfWidth, config.wheelMountY * 0.35f),
                    rearWheelRb);
            }
            else if (rearStrutVisual != null)
            {
                rearStrutVisual.gameObject.SetActive(false);
            }

            if (IsFrontWheelAttached)
            {
                UpdateSingleStrut(
                    frontStrutVisual,
                    new Vector2(FacingDirection * config.wheelBaseHalfWidth, config.wheelMountY * 0.35f),
                    frontWheelRb);
            }
            else if (frontStrutVisual != null)
            {
                frontStrutVisual.gameObject.SetActive(false);
            }
        }

        private void UpdateSingleStrut(Transform strut, Vector2 chassisLocalMount, Rigidbody2D wheelRb)
        {
            if (strut == null || wheelRb == null || chassisRb == null)
            {
                return;
            }

            Vector2 wheelLocal = chassisRb.transform.InverseTransformPoint(wheelRb.transform.position);
            Vector2 delta = wheelLocal - chassisLocalMount;
            float dist = delta.magnitude;
            if (dist < 0.02f)
            {
                strut.gameObject.SetActive(false);
                return;
            }

            strut.gameObject.SetActive(true);
            Vector2 mid = (chassisLocalMount + wheelLocal) * 0.5f;
            strut.localPosition = new Vector3(mid.x, mid.y, 0.05f);
            float angleDeg = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            strut.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            strut.localScale = new Vector3(dist, 1f, 1f);
        }

        private IEnumerator HitFlashRoutine()
        {
            Color prevPaint = bodyPaintRenderer != null ? bodyPaintRenderer.color : Color.white;
            Color prevDetail = bodyDetailRenderer != null ? bodyDetailRenderer.color : Color.white;
            Color prevHelmet = helmetRenderer != null ? helmetRenderer.color : Color.white;

            if (bodyPaintRenderer != null) bodyPaintRenderer.color = Color.white;
            if (bodyDetailRenderer != null) bodyDetailRenderer.color = Color.white;
            if (helmetRenderer != null) helmetRenderer.color = Color.white;

            yield return new WaitForSecondsRealtime(0.075f);

            if (bodyPaintRenderer != null) bodyPaintRenderer.color = prevPaint;
            if (bodyDetailRenderer != null) bodyDetailRenderer.color = prevDetail;
            if (helmetRenderer != null) helmetRenderer.color = prevHelmet;
            _flashRoutine = null;
        }

        private void ApplySilhouetteAccents()
        {
            bool hasPixelSprite = bodyPaintRenderer != null && config.bodyPaintSprite != null;
            if (frontAccentVisual != null)
            {
                frontAccentVisual.gameObject.SetActive(!hasPixelSprite);
            }

            if (rearAccentVisual != null)
            {
                rearAccentVisual.gameObject.SetActive(!hasPixelSprite);
            }

            if (hasPixelSprite)
            {
                return;
            }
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
            float s = Mathf.Max(0.5f, _scaleMultiplier);
            JointSuspension2D suspension = new JointSuspension2D
            {
                frequency = config.suspensionFrequency,
                dampingRatio = config.suspensionDampingRatio,
                angle = config.suspensionAngle
            };

            if (rearWheelJoint != null && rearWheelRb != null)
            {
                rearWheelJoint.enabled = true;
                rearWheelJoint.connectedBody = rearWheelRb;
                rearWheelJoint.autoConfigureConnectedAnchor = false;
                rearWheelJoint.anchor = new Vector2(-FacingDirection * config.wheelBaseHalfWidth * s, config.wheelMountY * s);
                rearWheelJoint.connectedAnchor = Vector2.zero;
                rearWheelJoint.suspension = suspension;
                rearWheelJoint.enableCollision = false;
                rearWheelJoint.useMotor = false;
            }

            if (frontWheelJoint != null && frontWheelRb != null)
            {
                frontWheelJoint.enabled = true;
                frontWheelJoint.connectedBody = frontWheelRb;
                frontWheelJoint.autoConfigureConnectedAnchor = false;
                frontWheelJoint.anchor = new Vector2(FacingDirection * config.wheelBaseHalfWidth * s, config.wheelMountY * s);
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
                headJoint.anchor = new Vector2(0f, -config.headRadius * 0.65f * s);
                headJoint.connectedAnchor = new Vector2(
                    FacingDirection * config.driverNeckOffset.x * s,
                    (config.driverNeckOffset.y - config.headRadius * 0.65f) * s);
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
                if (colliders[i] == null || !colliders[i].enabled)
                {
                    continue;
                }

                for (int j = i + 1; j < colliders.Length; j++)
                {
                    if (colliders[j] != null && colliders[j].enabled)
                    {
                        Physics2D.IgnoreCollision(colliders[i], colliders[j], true);
                    }
                }
            }
        }

        public void ApplyCustomTeamColor(Color primaryColor)
        {
            if (bodyPaintRenderer != null)
            {
                bodyPaintRenderer.color = primaryColor;
            }

            if (primaryTintRenderers != null)
            {
                foreach (SpriteRenderer sr in primaryTintRenderers)
                {
                    if (sr != null)
                    {
                        sr.color = primaryColor;
                    }
                }
            }
        }

        public List<GameObject> ExtractInteractiveWheelDebris()
        {
            List<GameObject> debris = new List<GameObject>(3);
            DetachWheelAsDebris(rearWheelRb, debris);
            rearWheelRb = null;
            DetachWheelAsDebris(frontWheelRb, debris);
            frontWheelRb = null;

            if (_severedWedgeInstance != null)
            {
                _severedWedgeInstance.transform.SetParent(null, true);
                if (_severedWedgeInstance.GetComponent<KothDebrisPart>() == null)
                {
                    _severedWedgeInstance.AddComponent<KothDebrisPart>();
                }

                debris.Add(_severedWedgeInstance);
                _severedWedgeInstance = null;
            }

            return debris;
        }

        private static void DetachWheelAsDebris(Rigidbody2D wheelRb, List<GameObject> debris)
        {
            if (wheelRb == null)
            {
                return;
            }

            wheelRb.transform.SetParent(null, true);
            wheelRb.bodyType = RigidbodyType2D.Dynamic;
            wheelRb.linearDamping = 0.25f;
            wheelRb.angularDamping = 0.45f;

            if (wheelRb.GetComponent<KothDebrisPart>() == null)
            {
                wheelRb.gameObject.AddComponent<KothDebrisPart>();
            }

            SpriteRenderer[] srs = wheelRb.GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < srs.Length; i++)
            {
                if (srs[i] != null)
                {
                    Color c = srs[i].color;
                    srs[i].color = new Color(c.r * 0.82f, c.g * 0.82f, c.b * 0.82f, c.a);
                }
            }

            debris.Add(wheelRb.gameObject);
        }

        private void ApplyTeamVisuals()
        {
            Color primary = PlayerIndex == 0 ? Palette.Player1Primary : Palette.Player2Primary;
            Color secondary = PlayerIndex == 0 ? Palette.Player1Secondary : Palette.Player2Secondary;

            if (bodyPaintRenderer != null)
            {
                bodyPaintRenderer.color = primary;
            }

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
