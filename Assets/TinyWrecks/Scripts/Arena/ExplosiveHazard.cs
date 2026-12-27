using TinyWrecks.Config;
using TinyWrecks.Gameplay;
using TinyWrecks.Vehicles;
using UnityEngine;

namespace TinyWrecks.Arena
{
    /// <summary>
    /// Interactive explosive arena prop (armed static Landmine with pulsing LED or dynamic tumbling TNT crate).
    /// Blasts nearby vehicles, severs nearby wheels/wedges, collapses bridges, and KOs exposed drivers.
    /// </summary>
    public class ExplosiveHazard : MonoBehaviour
    {
        [SerializeField] private bool isDynamicCrate;
        [SerializeField] private bool destroyOnReset;
        [SerializeField] private Rigidbody2D bodyRb;
        [SerializeField] private Collider2D mainCollider;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private SpriteRenderer ledRenderer;
        [SerializeField] private float armDelay = 0.40f;
        [SerializeField] private float crateTriggerImpactSpeed = 3.2f;
        [SerializeField] private float blastRadius = 3.6f;
        [SerializeField] private float lethalHeadRadius = 1.60f;
        [SerializeField] private float severPartRadius = 1.95f;
        [SerializeField] private float blastImpulse = 19.5f;

        private Vector3 _initialLocalPos;
        private Quaternion _initialLocalRot;
        private bool _cachedInitial;
        private float _armedTimer;

        public bool HasDetonated { get; private set; }
        public bool IsDynamicCrate => isDynamicCrate;
        public bool IsArmed => _armedTimer >= armDelay;

        private void Awake()
        {
            if (bodyRb == null)
            {
                bodyRb = GetComponent<Rigidbody2D>();
            }

            if (mainCollider == null)
            {
                mainCollider = GetComponent<Collider2D>();
            }

            if (bodyRenderer == null)
            {
                bodyRenderer = GetComponent<SpriteRenderer>();
            }

            CacheInitial();
        }

        private void OnEnable()
        {
            CacheInitial();
            if (!destroyOnReset)
            {
                ResetHazard();
            }
        }

        private void Update()
        {
            if (HasDetonated)
            {
                return;
            }

            _armedTimer += Time.deltaTime;
            if (ledRenderer != null)
            {
                bool pulseOn = !IsArmed || Mathf.Sin(Time.time * 14f) >= 0f;
                ledRenderer.color = pulseOn ? Palette.SawDanger : new Color(0.45f, 0.08f, 0.08f, 1f);
            }
        }

        public void MarkDynamicAirdrop()
        {
            isDynamicCrate = true;
            destroyOnReset = true;
            _armedTimer = 0f;
            HasDetonated = false;
            if (bodyRb != null)
            {
                bodyRb.bodyType = RigidbodyType2D.Dynamic;
                bodyRb.linearVelocity = Vector2.zero;
                bodyRb.angularVelocity = Random.Range(-35f, 35f);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (HasDetonated || other == null || !IsArmed || isDynamicCrate)
            {
                return;
            }

            if (other.GetComponentInParent<VehicleController>() != null)
            {
                Detonate(transform.position);
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (HasDetonated || collision == null || collision.collider == null || !IsArmed)
            {
                return;
            }

            bool isVehicle = collision.collider.GetComponentInParent<VehicleController>() != null;
            if (!isDynamicCrate)
            {
                if (isVehicle)
                {
                    Detonate(transform.position);
                }

                return;
            }

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (isVehicle || impactSpeed >= crateTriggerImpactSpeed)
            {
                Detonate(transform.position);
            }
        }

        public void Detonate(Vector2 origin)
        {
            if (HasDetonated)
            {
                return;
            }

            HasDetonated = true;
            SetActiveVisuals(false);

            MatchManager.Instance?.PlayWorldExplosion(origin, 0.44f);
            ArenaVfxManager.Instance?.EmitSparks(origin, 22);

            Collider2D[] hits = Physics2D.OverlapCircleAll(origin, blastRadius);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D hit = hits[i];
                if (hit == null)
                {
                    continue;
                }

                BreakableBridgeSegment bridge = hit.GetComponent<BreakableBridgeSegment>();
                if (bridge != null)
                {
                    bridge.ApplyBlastDamage(blastImpulse, origin);
                    continue;
                }

                ExplosiveHazard neighbor = hit.GetComponent<ExplosiveHazard>();
                if (neighbor != null && neighbor != this && !neighbor.HasDetonated)
                {
                    Vector2 nPos = neighbor.transform.position;
                    if (Vector2.Distance(origin, nPos) <= blastRadius * 0.72f)
                    {
                        neighbor.Detonate(nPos);
                    }

                    continue;
                }

                DriverHead head = hit.GetComponent<DriverHead>();
                if (head != null)
                {
                    float headDist = Vector2.Distance(origin, head.transform.position);
                    if (headDist <= lethalHeadRadius)
                    {
                        head.ForceTriggerKnockout(origin, KnockoutCause.Explosive);
                    }

                    continue;
                }

                VehicleController vehicle = hit.GetComponentInParent<VehicleController>();
                if (vehicle == null || vehicle.IsDead)
                {
                    continue;
                }

                Rigidbody2D hitRb = hit.attachedRigidbody;
                if (hitRb == null)
                {
                    continue;
                }

                Vector2 bodyPos = hitRb.position;
                float dist = Vector2.Distance(origin, bodyPos);
                float falloff = Mathf.Clamp01(1f - dist / Mathf.Max(0.25f, blastRadius));
                Vector2 away = bodyPos - origin;
                if (away.sqrMagnitude < 0.002f)
                {
                    away = Vector2.up;
                }

                Vector2 pushDir = (away.normalized * 0.78f + Vector2.up * 0.65f).normalized;

                if ((hitRb == vehicle.RearWheelRb || hitRb == vehicle.FrontWheelRb) && dist <= severPartRadius)
                {
                    if (vehicle.TrySeverWheel(hitRb, pushDir, blastImpulse * 0.72f, Random.Range(-520f, 520f)))
                    {
                        ArcadeAudioManager.Instance?.PlayPartSever();
                        continue;
                    }
                }

                if (hit == vehicle.FrontWedgeCollider && dist <= severPartRadius)
                {
                    if (vehicle.TrySeverFrontWedge(bodyPos, pushDir, blastImpulse * 0.70f, Random.Range(-620f, 620f)))
                    {
                        ArcadeAudioManager.Instance?.PlayPartSever();
                        continue;
                    }
                }

                if (hitRb == vehicle.ChassisRb)
                {
                    vehicle.ChassisRb.AddForce(pushDir * (blastImpulse * (0.45f + 0.55f * falloff)), ForceMode2D.Impulse);
                    float torqueDir = bodyPos.x >= origin.x ? -1f : 1f;
                    vehicle.ChassisRb.AddTorque(torqueDir * 28f * falloff, ForceMode2D.Impulse);
                }
            }

            if (destroyOnReset)
            {
                Destroy(gameObject, 0.05f);
            }
        }

        public void ResetHazard()
        {
            if (destroyOnReset)
            {
                Destroy(gameObject);
                return;
            }

            CacheInitial();
            HasDetonated = false;
            _armedTimer = 0f;
            transform.localPosition = _initialLocalPos;
            transform.localRotation = _initialLocalRot;

            if (bodyRb != null)
            {
                if (isDynamicCrate)
                {
                    bodyRb.bodyType = RigidbodyType2D.Dynamic;
                    bodyRb.linearVelocity = Vector2.zero;
                    bodyRb.angularVelocity = 0f;
                }
                else
                {
                    bodyRb.bodyType = RigidbodyType2D.Static;
                }
            }

            SetActiveVisuals(true);
        }

        private void SetActiveVisuals(bool active)
        {
            if (mainCollider != null)
            {
                mainCollider.enabled = active;
            }

            if (bodyRenderer != null)
            {
                bodyRenderer.enabled = active;
            }

            if (ledRenderer != null)
            {
                ledRenderer.enabled = active;
            }
        }

        private void CacheInitial()
        {
            if (_cachedInitial)
            {
                return;
            }

            _cachedInitial = true;
            _initialLocalPos = transform.localPosition;
            _initialLocalRot = transform.localRotation;
        }
    }
}
