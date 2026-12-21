using TinyWrecks.Config;
using TinyWrecks.Gameplay;
using TinyWrecks.Vehicles;
using UnityEngine;

namespace TinyWrecks.Arena
{
    /// <summary>
    /// Cyclic overhead hydraulic press hazard: Idle -> Warning (shudder + strobe) -> Slamming -> Holding -> Retracting.
    /// Crushes exposed driver heads, ejects/damages pinned chassis, and updates its hydraulic piston shaft in LateUpdate.
    /// </summary>
    public class HydraulicCrusherHazard : MonoBehaviour
    {
        public enum CrusherPhase
        {
            Idle = 0,
            Warning = 1,
            Slamming = 2,
            Holding = 3,
            Retracting = 4
        }

        [SerializeField] private Rigidbody2D headRb;
        [SerializeField] private Transform headTransform;
        [SerializeField] private Transform shaftTransform;
        [SerializeField] private SpriteRenderer headRenderer;
        [SerializeField] private SpriteRenderer warningStripeRenderer;
        [SerializeField] private float ceilingAnchorY = 6.2f;
        [SerializeField] private float retractedY = 3.35f;
        [SerializeField] private float extendedY = -2.35f;
        [SerializeField] private float idleDuration = 2.4f;
        [SerializeField] private float warningDuration = 0.90f;
        [SerializeField] private float holdDuration = 0.42f;
        [SerializeField] private float slamSpeed = 18.5f;
        [SerializeField] private float retractSpeed = 4.2f;
        [SerializeField] private float phaseOffset = 0f;
        [SerializeField] private float dangerHalfWidth = 1.55f;
        [SerializeField] private float headHalfHeight = 0.65f;

        private CrusherPhase _phase = CrusherPhase.Idle;
        private float _phaseTimer;
        private float _currentY;
        private float _anchorX;
        private bool _hasAnchor;

        public CrusherPhase Phase => _phase;
        public bool IsDangerous => _phase == CrusherPhase.Warning || _phase == CrusherPhase.Slamming;
        public bool IsWarningImminent => _phase == CrusherPhase.Idle && (idleDuration - _phaseTimer) <= 0.65f;
        public bool IsHolding => _phase == CrusherPhase.Holding;
        public Vector2 CurrentPosition => headRb != null ? headRb.position : (Vector2)transform.position;
        public float DangerHalfWidth => dangerHalfWidth;
        public float ExtendedY => extendedY;

        private void Awake()
        {
            if (headRb == null)
            {
                headRb = GetComponent<Rigidbody2D>();
            }

            if (headTransform == null)
            {
                headTransform = transform;
            }

            _anchorX = headTransform.localPosition.x;
            _hasAnchor = true;
        }

        private void OnEnable()
        {
            ResetHazard();
        }

        private void FixedUpdate()
        {
            if (!_hasAnchor)
            {
                _anchorX = transform.localPosition.x;
                _hasAnchor = true;
            }

            _phaseTimer += Time.fixedDeltaTime;
            float xOffset = 0f;

            switch (_phase)
            {
                case CrusherPhase.Idle:
                    _currentY = retractedY;
                    if (_phaseTimer >= idleDuration)
                    {
                        _phase = CrusherPhase.Warning;
                        _phaseTimer = 0f;
                    }
                    break;

                case CrusherPhase.Warning:
                    _currentY = retractedY;
                    xOffset = Mathf.Sin(Time.time * 55f) * 0.08f;
                    if (_phaseTimer >= warningDuration)
                    {
                        _phase = CrusherPhase.Slamming;
                        _phaseTimer = 0f;
                    }
                    break;

                case CrusherPhase.Slamming:
                    _currentY = Mathf.MoveTowards(_currentY, extendedY, slamSpeed * Time.fixedDeltaTime);
                    if (Mathf.Abs(_currentY - extendedY) <= 0.01f)
                    {
                        _currentY = extendedY;
                        _phase = CrusherPhase.Holding;
                        _phaseTimer = 0f;
                        ArenaVfxManager.Instance?.EmitSparks(new Vector2(CurrentPosition.x, _currentY - headHalfHeight), 14);
                        ArcadeAudioManager.Instance?.PlayCrusherSlam();
                        MatchManager.Instance?.TriggerCameraShake(0.26f);
                    }
                    break;

                case CrusherPhase.Holding:
                    _currentY = extendedY;
                    if (_phaseTimer >= holdDuration)
                    {
                        _phase = CrusherPhase.Retracting;
                        _phaseTimer = 0f;
                    }
                    break;

                case CrusherPhase.Retracting:
                    _currentY = Mathf.MoveTowards(_currentY, retractedY, retractSpeed * Time.fixedDeltaTime);
                    if (Mathf.Abs(_currentY - retractedY) <= 0.01f)
                    {
                        _currentY = retractedY;
                        _phase = CrusherPhase.Idle;
                        _phaseTimer = 0f;
                    }
                    break;
            }

            Vector2 localTarget = new Vector2(_anchorX + xOffset, _currentY);
            if (headRb != null)
            {
                Vector2 worldTarget = transform.parent != null
                    ? (Vector2)transform.parent.TransformPoint(localTarget)
                    : localTarget;
                headRb.MovePosition(worldTarget);
            }
            else if (headTransform != null)
            {
                headTransform.localPosition = new Vector3(localTarget.x, localTarget.y, 0f);
            }

            UpdateWarningVisual();
        }

        private void LateUpdate()
        {
            if (shaftTransform == null)
            {
                return;
            }

            float headTopY = _currentY + headHalfHeight * 0.85f;
            float span = Mathf.Max(0.25f, ceilingAnchorY - headTopY);
            shaftTransform.localPosition = new Vector3(_anchorX, (ceilingAnchorY + headTopY) * 0.5f, 0.05f);
            shaftTransform.localScale = new Vector3(0.46f, span, 1f);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision == null || collision.collider == null || _phase != CrusherPhase.Slamming)
            {
                return;
            }

            Vector2 hitPoint = collision.contactCount > 0
                ? collision.GetContact(0).point
                : (Vector2)collision.collider.transform.position;

            DriverHead head = collision.collider.GetComponent<DriverHead>();
            if (head != null)
            {
                ArenaVfxManager.Instance?.EmitSparks(hitPoint, 18);
                ArcadeAudioManager.Instance?.PlayCrusherSlam();
                head.ForceTriggerKnockout(hitPoint);
                return;
            }

            VehicleController vehicle = collision.collider.GetComponentInParent<VehicleController>();
            if (vehicle == null || vehicle.IsDead)
            {
                return;
            }

            if (vehicle.DriverHead != null)
            {
                Vector2 headPos = vehicle.DriverHead.transform.position;
                if (Mathf.Abs(headPos.x - CurrentPosition.x) <= dangerHalfWidth * 1.05f &&
                    headPos.y < CurrentPosition.y + 0.15f &&
                    _currentY <= extendedY + 1.35f)
                {
                    ArenaVfxManager.Instance?.EmitSparks(headPos, 18);
                    ArcadeAudioManager.Instance?.PlayCrusherSlam();
                    vehicle.DriverHead.ForceTriggerKnockout(headPos);
                    return;
                }
            }

            float ejectDirX = vehicle.ChassisPosition.x >= CurrentPosition.x ? 1f : -1f;
            if (vehicle.ChassisRb != null)
            {
                vehicle.ChassisRb.AddForce(new Vector2(ejectDirX * 14f, 4.5f), ForceMode2D.Impulse);
            }

            if (collision.rigidbody == vehicle.RearWheelRb || collision.rigidbody == vehicle.FrontWheelRb)
            {
                if (vehicle.TrySeverWheel(
                    collision.rigidbody,
                    new Vector2(ejectDirX, 0.45f).normalized,
                    12.5f,
                    ejectDirX * -540f))
                {
                    ArcadeAudioManager.Instance?.PlayPartSever();
                }
            }
        }

        public void ResetHazard()
        {
            _phase = CrusherPhase.Idle;
            _phaseTimer = -phaseOffset;
            _currentY = retractedY;

            if (headTransform != null)
            {
                Vector3 localPos = new Vector3(_anchorX, _currentY, 0f);
                headTransform.localPosition = localPos;
                if (headRb != null)
                {
                    Vector2 worldPos = transform.parent != null
                        ? (Vector2)transform.parent.TransformPoint(localPos)
                        : (Vector2)localPos;
                    headRb.position = worldPos;
                }
            }

            UpdateWarningVisual();
        }

        private void UpdateWarningVisual()
        {
            if (warningStripeRenderer == null)
            {
                return;
            }

            if (_phase == CrusherPhase.Warning)
            {
                bool flash = Mathf.Sin(Time.time * 22f) >= 0f;
                warningStripeRenderer.color = flash ? Palette.SawDanger : Palette.StarGold;
            }
            else if (_phase == CrusherPhase.Slamming || _phase == CrusherPhase.Holding)
            {
                warningStripeRenderer.color = Palette.LavaCore;
            }
            else
            {
                warningStripeRenderer.color = new Color(0.75f, 0.52f, 0.16f, 0.85f);
            }
        }
    }
}
