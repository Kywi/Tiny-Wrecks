using System.Collections.Generic;
using TinyWrecks.Gameplay;
using TinyWrecks.Vehicles;
using UnityEngine;

namespace TinyWrecks.Arena
{
    /// <summary>
    /// Marks a trigger hazard (such as Sudden Death rising lava or acid sea) that produces
    /// dynamic spring-wave splashes, surface-band wakes, viscous drag, sizzle audio, and instant driver KOs,
    /// with strict per-vehicle / dead-wreck guards so sinking objects never spam splash audio or particles.
    /// </summary>
    public class KillHazard : MonoBehaviour
    {
        [SerializeField] private BoxCollider2D hazardCollider;

        private ArenaController _arena;
        private readonly Dictionary<Rigidbody2D, float> _lastSplashTime = new Dictionary<Rigidbody2D, float>();
        private readonly Dictionary<VehicleController, float> _lastVehicleSplashTime = new Dictionary<VehicleController, float>();
        private readonly Dictionary<Rigidbody2D, float> _lastWakeTime = new Dictionary<Rigidbody2D, float>();

        public int SplashEventCount { get; private set; }

        private void Awake()
        {
            if (hazardCollider == null)
            {
                hazardCollider = GetComponent<BoxCollider2D>();
            }

            _arena = GetComponentInParent<ArenaController>();
        }

        private void OnDisable()
        {
            _lastSplashTime.Clear();
            _lastVehicleSplashTime.Clear();
            _lastWakeTime.Clear();
            SplashEventCount = 0;
        }

        public float TopY => hazardCollider != null
            ? hazardCollider.bounds.max.y
            : transform.position.y;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null)
            {
                return;
            }

            // Ignore objects entering well beneath the liquid surface
            if (other.bounds.max.y < TopY - 1.2f)
            {
                return;
            }

            Rigidbody2D rb = other.attachedRigidbody;
            if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic)
            {
                return;
            }

            VehicleController vehicle = other.GetComponentInParent<VehicleController>();
            if (vehicle != null && vehicle.IsDead)
            {
                return;
            }

            float now = Time.time;
            if (vehicle != null)
            {
                if (_lastVehicleSplashTime.TryGetValue(vehicle, out float lastVeh) && now - lastVeh < 0.45f)
                {
                    return;
                }

                _lastVehicleSplashTime[vehicle] = now;
            }
            else
            {
                if (_lastSplashTime.TryGetValue(rb, out float last) && now - last < 0.45f)
                {
                    return;
                }

                _lastSplashTime[rb] = now;
            }

            bool isChassis = other.gameObject.name.Contains("Chassis") || other.GetComponent<DriverHead>() != null;
            float impactSpeed = rb.linearVelocity.magnitude;
            float intensity = Mathf.Clamp(impactSpeed / 7.5f, 0.5f, 1.6f) * (isChassis ? 1.15f : 0.78f);
            float radius = isChassis ? 1.35f : 0.85f;
            float impulse = -Mathf.Clamp(impactSpeed * 0.95f, 3.2f, 11.5f) * (isChassis ? 1.0f : 0.72f);

            TriggerSplash(other.bounds.center.x, intensity, impulse, radius, isChassis ? 16 : 9);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (other == null)
            {
                return;
            }

            DriverHead head = other.GetComponent<DriverHead>();
            if (head != null)
            {
                // Critical anti-spam guard: already-dead sinking helmets must never re-trigger splashes.
                if (head.OwnerVehicle == null || head.OwnerVehicle.IsDead)
                {
                    return;
                }

                TriggerSplash(other.transform.position.x, 1.45f, -10.5f, 1.4f, 20);
                head.ForceTriggerKnockout(other.transform.position, KnockoutCause.Liquid);
                return;
            }

            VehicleController vehicle = other.GetComponentInParent<VehicleController>();
            if (vehicle != null && vehicle.IsDead)
            {
                // Let wrecked chassis & wheels sink quietly without wake/sizzle/drag spam.
                return;
            }

            // Loose debris wheels & collapsed bridge slabs only splash once on entry.
            if (other.GetComponentInParent<KothDebrisPart>() != null ||
                other.GetComponentInParent<BreakableBridgeSegment>() != null)
            {
                return;
            }

            bool nearSurface = other.bounds.max.y >= TopY - 0.55f && other.bounds.min.y <= TopY + 0.35f;
            Rigidbody2D rb = other.attachedRigidbody;
            if (nearSurface && rb != null && rb.bodyType == RigidbodyType2D.Dynamic)
            {
                bool isChassis = other.gameObject.name.Contains("Chassis");
                float dt = Time.fixedDeltaTime;
                Vector2 v = rb.linearVelocity;

                // Gentle thick-liquid viscous drag strictly while wading at the surface
                float hDrag = isChassis ? 1.6f : 1.0f;
                v.x *= Mathf.Clamp01(1f - hDrag * dt);
                if (v.y < 0f)
                {
                    v.y *= Mathf.Clamp01(1f - 1.4f * dt);
                }

                rb.linearVelocity = v;

                if (Mathf.Abs(v.x) > 1.0f)
                {
                    float now = Time.time;
                    if (!_lastWakeTime.TryGetValue(rb, out float lastWake) || now - lastWake >= 0.07f)
                    {
                        _lastWakeTime[rb] = now;
                        float surfX = other.bounds.center.x;
                        if (_arena != null)
                        {
                            _arena.LiquidSurfaceSim?.Wake(surfX, v.x, isChassis ? 0.95f : 0.65f);
                            ArenaVfxManager.Instance?.EmitLiquidWake(
                                new Vector2(surfX, TopY),
                                v.x,
                                _arena.LiquidCoreColor,
                                _arena.LiquidCrustColor,
                                Mathf.Abs(v.x));
                            ArcadeAudioManager.Instance?.PlayLiquidSizzle(_arena.IsAcidLiquid);
                        }
                    }
                }
            }

            // Failsafe: if a live vehicle chassis is submerged below the liquid surface, trigger KO promptly.
            if (vehicle != null && !vehicle.IsDead && vehicle.DriverHead != null)
            {
                if (vehicle.ChassisPosition.y < TopY - 0.70f)
                {
                    TriggerSplash(vehicle.ChassisPosition.x, 1.5f, -11.0f, 1.5f, 22);
                    vehicle.DriverHead.ForceTriggerKnockout(vehicle.DriverHead.transform.position, KnockoutCause.Liquid);
                }
            }
        }

        private void TriggerSplash(float worldX, float intensity, float waveImpulse, float radius, int dropletCount)
        {
            SplashEventCount++;
            Color core = _arena != null ? _arena.LiquidCoreColor : new Color(1f, 0.30f, 0.08f, 0.9f);
            Color crust = _arena != null ? _arena.LiquidCrustColor : new Color(1f, 0.69f, 0.12f, 1f);
            bool isAcid = _arena != null && _arena.IsAcidLiquid;

            _arena?.LiquidSurfaceSim?.Disturb(worldX, waveImpulse, radius);
            ArenaVfxManager.Instance?.EmitLiquidSplash(new Vector2(worldX, TopY), core, crust, intensity, dropletCount);
            ArcadeAudioManager.Instance?.PlayLiquidSplash(intensity, isAcid);
        }
    }
}
