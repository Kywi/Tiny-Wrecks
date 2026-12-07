using TinyWrecks.Gameplay;
using TinyWrecks.Vehicles;
using UnityEngine;

namespace TinyWrecks.Arena
{
    /// <summary>
    /// Spinning and optionally oscillating circular sawblade hazard.
    /// Instakills drivers on head contact and violently flings tires or chassis on graze.
    /// </summary>
    public class SpinningSawHazard : MonoBehaviour
    {
        [SerializeField] private Rigidbody2D bodyRb;
        [SerializeField] private Transform bladeVisual;
        [SerializeField] private float spinDegreesPerSecond = -540f;
        [SerializeField] private bool oscillate = true;
        [SerializeField] private Vector2 anchorPos;
        [SerializeField] private Vector2 oscillateOffset = new Vector2(5.0f, 0f);
        [SerializeField] private float oscillateSpeed = 0.42f;
        [SerializeField] private float tireFlingImpulse = 15.5f;

        private float _lastFlingTime;

        public Vector2 CurrentPosition => bodyRb != null ? bodyRb.position : (Vector2)transform.position;
        public float DangerRadius => 1.15f;

        private void Awake()
        {
            if (bodyRb == null)
            {
                bodyRb = GetComponent<Rigidbody2D>();
            }
        }

        private void OnEnable()
        {
            _lastFlingTime = -10f;
            if (bodyRb != null)
            {
                bodyRb.position = anchorPos;
            }
            else
            {
                transform.localPosition = anchorPos;
            }
        }

        private void Update()
        {
            if (bladeVisual != null)
            {
                bladeVisual.Rotate(0f, 0f, spinDegreesPerSecond * Time.deltaTime);
            }
        }

        private void FixedUpdate()
        {
            if (!oscillate)
            {
                return;
            }

            Vector2 target = anchorPos + oscillateOffset * Mathf.Sin(Time.time * oscillateSpeed * Mathf.PI * 2f);
            if (bodyRb != null)
            {
                bodyRb.MovePosition(target);
            }
            else
            {
                transform.localPosition = target;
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
                : (Vector2)collision.collider.transform.position;

            DriverHead head = collision.collider.GetComponent<DriverHead>();
            if (head != null)
            {
                ArenaVfxManager.Instance?.EmitSparks(hitPoint, 16);
                ArcadeAudioManager.Instance?.PlaySawHit();
                head.ForceTriggerKnockout(hitPoint);
                return;
            }

            Vector2 center = CurrentPosition;
            Vector2 bodyPos = collision.rigidbody != null ? collision.rigidbody.position : hitPoint;
            Vector2 away = bodyPos - center;
            if (away.sqrMagnitude < 0.01f)
            {
                away = Vector2.up;
            }

            Vector2 awayNorm = away.normalized;
            float cwSign = spinDegreesPerSecond <= 0f ? 1f : -1f;
            Vector2 tangent = new Vector2(awayNorm.y, -awayNorm.x) * cwSign;
            Vector2 launchDir = (awayNorm * 0.65f + tangent * 0.55f + Vector2.up * 0.35f).normalized;

            VehicleController vehicle = collision.collider.GetComponentInParent<VehicleController>();
            if (vehicle != null && !vehicle.IsDead && collision.rigidbody != null)
            {
                if (collision.rigidbody == vehicle.RearWheelRb || collision.rigidbody == vehicle.FrontWheelRb)
                {
                    if (vehicle.TrySeverWheel(
                        collision.rigidbody,
                        launchDir,
                        tireFlingImpulse * 1.22f,
                        spinDegreesPerSecond * 1.6f))
                    {
                        _lastFlingTime = Time.time + 0.08f;
                        ArenaVfxManager.Instance?.EmitSparks(hitPoint, 18);
                        ArcadeAudioManager.Instance?.PlaySawHit();
                        ArcadeAudioManager.Instance?.PlayPartSever();
                        MatchManager.Instance?.TriggerCameraShake(0.20f);
                        return;
                    }
                }

                if (collision.collider == vehicle.FrontWedgeCollider)
                {
                    if (vehicle.TrySeverFrontWedge(
                        hitPoint,
                        launchDir,
                        tireFlingImpulse * 1.18f,
                        spinDegreesPerSecond * 1.8f))
                    {
                        _lastFlingTime = Time.time + 0.08f;
                        ArenaVfxManager.Instance?.EmitSparks(hitPoint, 18);
                        ArcadeAudioManager.Instance?.PlaySawHit();
                        ArcadeAudioManager.Instance?.PlayPartSever();
                        MatchManager.Instance?.TriggerCameraShake(0.22f);
                        return;
                    }
                }
            }

            if (collision.rigidbody != null && Time.time >= _lastFlingTime)
            {
                _lastFlingTime = Time.time + 0.10f;
                ArenaVfxManager.Instance?.EmitSparks(hitPoint, 12);
                ArcadeAudioManager.Instance?.PlaySawHit();
                collision.rigidbody.AddForce(launchDir * tireFlingImpulse, ForceMode2D.Impulse);
            }
        }
    }
}
