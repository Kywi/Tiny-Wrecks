using TinyWrecks.Gameplay;
using TinyWrecks.Vehicles;
using UnityEngine;

namespace TinyWrecks.Arena
{
    /// <summary>
    /// Collapsible steel bridge slab (Intact -> Cracked -> Collapsed).
    /// Accumulates stress from vehicle weight/hard landings or shatters immediately on explosion blast.
    /// </summary>
    public class BreakableBridgeSegment : MonoBehaviour
    {
        public enum BridgeState
        {
            Intact = 0,
            Cracked = 1,
            Collapsed = 2
        }

        [SerializeField] private Rigidbody2D bodyRb;
        [SerializeField] private BoxCollider2D boxCollider;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite intactSprite;
        [SerializeField] private Sprite crackedSprite;
        [SerializeField] private float crackAfterDriveTime = 0.55f;
        [SerializeField] private float collapseAfterDriveTime = 1.25f;
        [SerializeField] private float hardLandingCrackImpulse = 9.5f;

        private Vector3 _initialLocalPosition;
        private Quaternion _initialLocalRotation;
        private Color _initialColor = Color.white;
        private float _stressTimer;
        private int _touchingFrames;
        private float _lastLoadFactor = 1f;
        private bool _cachedInitial;

        public BridgeState State { get; private set; } = BridgeState.Intact;
        public bool IsCollapsed => State == BridgeState.Collapsed;
        public float InitialWorldX { get; private set; }

        private void Awake()
        {
            if (bodyRb == null)
            {
                bodyRb = GetComponent<Rigidbody2D>();
            }

            if (boxCollider == null)
            {
                boxCollider = GetComponent<BoxCollider2D>();
            }

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            CacheInitialTransform();
        }

        private void OnEnable()
        {
            CacheInitialTransform();
            ResetHazard();
        }

        private void FixedUpdate()
        {
            if (State == BridgeState.Collapsed)
            {
                if (transform.position.y < -12f && spriteRenderer != null)
                {
                    spriteRenderer.enabled = false;
                }

                return;
            }

            if (_touchingFrames > 0)
            {
                _touchingFrames--;
                _stressTimer += Time.fixedDeltaTime * _lastLoadFactor;
                EvaluateStressState();
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (State == BridgeState.Collapsed || collision == null || collision.collider == null)
            {
                return;
            }

            VehicleController vehicle = collision.collider.GetComponentInParent<VehicleController>();
            if (vehicle == null)
            {
                return;
            }

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed >= hardLandingCrackImpulse)
            {
                _stressTimer = Mathf.Max(_stressTimer + 0.45f, crackAfterDriveTime + 0.05f);
                EvaluateStressState();
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (State == BridgeState.Collapsed || collision == null || collision.collider == null)
            {
                return;
            }

            VehicleController vehicle = collision.collider.GetComponentInParent<VehicleController>();
            if (vehicle == null || vehicle.IsDead)
            {
                return;
            }

            float massLoad = Mathf.Clamp(vehicle.CurrentTotalMass / 6.2f, 0.85f, 1.65f);
            _lastLoadFactor = Mathf.Max(_lastLoadFactor, massLoad);
            _touchingFrames = 2;
        }

        public void ApplyBlastDamage(float force, Vector2 explosionCenter)
        {
            if (State == BridgeState.Collapsed)
            {
                return;
            }

            Vector2 dir = ((Vector2)transform.position - explosionCenter);
            if (dir.sqrMagnitude < 0.01f)
            {
                dir = Vector2.down;
            }

            Collapse(dir.normalized * (force * 0.25f) + Vector2.down * 3.5f);
        }

        public void ResetHazard()
        {
            CacheInitialTransform();
            State = BridgeState.Intact;
            _stressTimer = 0f;
            _touchingFrames = 0;
            _lastLoadFactor = 1f;

            transform.localPosition = _initialLocalPosition;
            transform.localRotation = _initialLocalRotation;
            InitialWorldX = transform.position.x;

            if (bodyRb != null)
            {
                bodyRb.bodyType = RigidbodyType2D.Kinematic;
                bodyRb.linearVelocity = Vector2.zero;
                bodyRb.angularVelocity = 0f;
            }

            if (boxCollider != null)
            {
                boxCollider.enabled = true;
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
                if (intactSprite != null)
                {
                    spriteRenderer.sprite = intactSprite;
                }

                spriteRenderer.color = _initialColor;
            }
        }

        private void EvaluateStressState()
        {
            if (State == BridgeState.Intact && _stressTimer >= crackAfterDriveTime)
            {
                State = BridgeState.Cracked;
                if (spriteRenderer != null)
                {
                    if (crackedSprite != null)
                    {
                        spriteRenderer.sprite = crackedSprite;
                    }
                    else
                    {
                        spriteRenderer.color = new Color(0.92f, 0.62f, 0.34f, 1f);
                    }
                }

                ArenaVfxManager.Instance?.EmitSparks(transform.position, 8);
                ArcadeAudioManager.Instance?.PlayBridgeCrack();
            }

            if (State != BridgeState.Collapsed && _stressTimer >= collapseAfterDriveTime)
            {
                Collapse(Vector2.down * 2.2f);
            }
        }

        private void Collapse(Vector2 impulse)
        {
            if (State == BridgeState.Collapsed)
            {
                return;
            }

            State = BridgeState.Collapsed;
            if (spriteRenderer != null && crackedSprite != null)
            {
                spriteRenderer.sprite = crackedSprite;
            }

            if (boxCollider != null)
            {
                boxCollider.enabled = false;
            }

            if (bodyRb != null)
            {
                bodyRb.bodyType = RigidbodyType2D.Dynamic;
                bodyRb.gravityScale = 1.15f;
                bodyRb.linearVelocity = Vector2.zero;
                bodyRb.AddForce(impulse, ForceMode2D.Impulse);
                bodyRb.angularVelocity = Random.Range(-115f, 115f);
            }

            ArenaVfxManager.Instance?.EmitSparks(transform.position, 14);
            ArcadeAudioManager.Instance?.PlayBridgeCrack();
            MatchManager.Instance?.TriggerCameraShake(0.18f);
        }

        private void CacheInitialTransform()
        {
            if (_cachedInitial)
            {
                return;
            }

            _cachedInitial = true;
            _initialLocalPosition = transform.localPosition;
            _initialLocalRotation = transform.localRotation;
            InitialWorldX = transform.position.x;
            if (spriteRenderer != null)
            {
                _initialColor = spriteRenderer.color;
            }
        }
    }
}
