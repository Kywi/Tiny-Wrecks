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

            DriverHead head = collision.collider.GetComponent<DriverHead>();
            if (head != null)
            {
                Vector2 hitPoint = collision.contactCount > 0
                    ? collision.GetContact(0).point
                    : (Vector2)collision.collider.transform.position;
                head.ForceTriggerKnockout(hitPoint);
                return;
            }

            VehicleController vehicle = collision.collider.GetComponentInParent<VehicleController>();
            if (vehicle != null && !vehicle.IsDead && collision.rigidbody != null && Time.time >= _lastFlingTime)
            {
                _lastFlingTime = Time.time + 0.12f;
                Vector2 away = ((Vector2)collision.rigidbody.position - (Vector2)transform.position);
                if (away.sqrMagnitude < 0.01f)
                {
                    away = Vector2.up;
                }

                Vector2 dir = (away.normalized + Vector2.up * 0.35f).normalized;
                collision.rigidbody.AddForce(dir * tireFlingImpulse, ForceMode2D.Impulse);
            }
        }
    }
}
