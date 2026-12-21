using UnityEngine;

namespace TinyWrecks.Config
{
    public enum VehicleVisualStyle
    {
        Buggy = 0,
        MonsterTruck = 1,
        Formula = 2,
        HeavyTruck = 3,
        StuntBike = 4,
        Forklift = 5,
        SchoolBus = 6,
        ArmoredApc = 7,
        Dozer = 8
    }

    /// <summary>
    /// Tunable 2D physics, suspension, drivetrain, and geometry profile for a vehicle archetype.
    /// Create new assets via Create -> TinyWrecks -> Vehicle Config to add vehicles without code changes.
    /// </summary>
    [CreateAssetMenu(fileName = "VehicleConfig", menuName = "TinyWrecks/Vehicle Config")]
    public class VehicleConfig : ScriptableObject
    {
        [Header("Identity & Mass")]
        public string vehicleName = "Buggy";

        public VehicleVisualStyle visualStyle = VehicleVisualStyle.Buggy;

        [Tooltip("If true, player must clear Mission #12 to select this vehicle outside campaign.")]
        public bool requiresCampaignUnlock;

        [Min(0.1f)]
        public float chassisMass = 4.2f;

        [Min(0f)]
        public float chassisLinearDamping = 0.22f;

        [Min(0f)]
        public float chassisAngularDamping = 1.4f;

        [Tooltip("Local center of mass offset relative to the chassis center (unmirrored +X facing).")]
        public Vector2 centerOfMassOffset = new Vector2(0f, -0.26f);

        [Min(0.05f)]
        public float wheelMass = 0.85f;

        [Min(0.1f)]
        public float wheelRadius = 0.44f;

        [Min(0.05f)]
        public float headMass = 0.22f;

        [Header("Geometry & Proportions")]
        public Vector2 chassisSize = new Vector2(1.9f, 0.58f);

        [Min(0.2f)]
        public float wheelBaseHalfWidth = 0.72f;

        public float wheelMountY = -0.38f;

        [Tooltip("Driver head center offset relative to chassis center when facing +X.")]
        public Vector2 driverNeckOffset = new Vector2(-0.12f, 0.52f);

        [Min(0.1f)]
        public float headRadius = 0.28f;

        [Header("Drivetrain (WheelJoint2D Motor)")]
        [Tooltip("Target wheel angular speed in deg/s at full throttle.")]
        public float maxWheelMotorSpeed = 1050f;

        [Tooltip("Rate at which wheel motor speed ramps toward target in deg/s^2.")]
        [Min(100f)]
        public float wheelAcceleration = 3200f;

        [Tooltip("Maximum torque applied by each wheel motor.")]
        public float maxMotorTorque = 380f;

        [Header("Suspension (JointSuspension2D)")]
        [Range(1f, 20f)]
        public float suspensionFrequency = 7.2f;

        [Range(0.05f, 1f)]
        public float suspensionDampingRatio = 0.58f;

        [Range(0f, 180f)]
        public float suspensionAngle = 90f;

        [Header("Air Control & Velocity Limits")]
        [Tooltip("Torque applied to chassis while airborne to flip/rotate in mid-air.")]
        public float airPitchTorque = 26f;

        [Tooltip("Wheelie torque applied while grounded and accelerating.")]
        public float groundedWheelieTorque = 1.5f;

        [Tooltip("Maximum chassis angular speed in deg/s while applying pitch torque.")]
        public float maxAngularSpeed = 310f;

        [Tooltip("Safety cap on upward chassis speed to prevent physics pinch sky-launches.")]
        public float maxUpwardVelocity = 11.2f;

        [Header("Driver Head Wobble")]
        [Range(5f, 60f)]
        public float headAngleLimit = 26f;

        [Tooltip("Natural wobble frequency of the driver's head in Hz.")]
        [Range(0.5f, 10f)]
        public float headWobbleFrequency = 3.4f;

        [Tooltip("Damping ratio of the driver's head wobble (0.8 - 1.0 = smooth settle with zero jitter).")]
        [Range(0.1f, 1.5f)]
        public float headWobbleDampingRatio = 0.88f;

        [Header("AI Counter-Pick Matchups")]
        [Tooltip("Vehicles weak against this car (AI plays hyper-aggressively against them).")]
        public VehicleConfig[] countersVehicles;

        [Tooltip("Vehicles that counter this car (AI plays extra cunning, evasive, and baity against them).")]
        public VehicleConfig[] counteredByVehicles;

        [Header("Pixel Art Visuals & Specialty Colliders")]
        [Tooltip("Team-tinted hull layer (pixel art at 32 PPU, facing +X).")]
        public Sprite bodyPaintSprite;

        [Tooltip("Untinted outline/window/chrome detail layer matching bodyPaintSprite.")]
        public Sprite bodyDetailSprite;

        [Tooltip("Optional untinted detail sprite shown once front wedge/fork is severed.")]
        public Sprite brokenBodyDetailSprite;

        [Tooltip("Pixel art wheel sprite for this vehicle (falls back to prefab sprite if null).")]
        public Sprite wheelSprite;

        [Tooltip("Pixel art sprite for the detached front wedge projectile when sliced off.")]
        public Sprite severedWedgeSprite;

        [Tooltip("Local visual offset relative to chassis center when facing +X.")]
        public Vector2 bodyVisualOffset = Vector2.zero;

        [Tooltip("If true, enables an asymmetric front polygon collider (e.g., Forklift wedge).")]
        public bool hasFrontWedgeCollider;

        [Tooltip("Polygon vertices relative to Chassis when facing +X.")]
        public Vector2[] frontWedgePoints;

        /// <summary>
        /// Returns +1 if this vehicle counters opponent, -1 if opponent counters this vehicle, or 0 if neutral.
        /// </summary>
        public int EvaluateMatchupAgainst(VehicleConfig opponent)
        {
            if (opponent == null || opponent == this)
            {
                return 0;
            }

            if (ContainsConfig(countersVehicles, opponent) || ContainsConfig(opponent.counteredByVehicles, this))
            {
                return 1;
            }

            if (ContainsConfig(counteredByVehicles, opponent) || ContainsConfig(opponent.countersVehicles, this))
            {
                return -1;
            }

            return 0;
        }

        private static bool ContainsConfig(VehicleConfig[] list, VehicleConfig target)
        {
            if (list == null || target == null)
            {
                return false;
            }

            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] == target)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
