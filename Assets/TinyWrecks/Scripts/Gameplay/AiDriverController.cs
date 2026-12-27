using TinyWrecks.Arena;
using TinyWrecks.Config;
using TinyWrecks.Input;
using TinyWrecks.Vehicles;
using UnityEngine;

namespace TinyWrecks.Gameplay
{
    public enum AiDifficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2
    }

    /// <summary>
    /// Tactical arcade AI controller with dynamic counter-pick personalities:
    /// +1 Advantage = aggressive bully pressure; -1 Disadvantage = evasive trickster baits & wall vaults;
    /// 0 Neutral = balanced tactical mix.
    /// </summary>
    public class AiDriverController : MonoBehaviour
    {
        private enum AiTactic
        {
            StalkWait = 0,
            FeintBait = 1,
            RampAmbush = 2,
            WallVault = 3,
            CounterBackstep = 4,
            FullStrike = 5,
            WheelieStrike = 6
        }

        private AiTactic _tactic = AiTactic.StalkWait;
        private float _tacticTimer;
        private float _tacticDuration;
        private float _stuckTimer;
        private float _wheelieCooldown;
        private bool _wantInstantCounter;
        private float _vaultSpinDir = 1f;
        private float _wallTargetDir = 1f;
        private float _heldAxis;

        public string CurrentTacticName => _tactic.ToString();
        public int CurrentMatchupScore { get; private set; }
        public bool IsExecutingWheelie => _tactic == AiTactic.WheelieStrike;
        public AiDifficulty Difficulty { get; set; } = AiDifficulty.Normal;

        public void ResetState()
        {
            _tactic = AiTactic.StalkWait;
            _tacticTimer = 0f;
            _tacticDuration = 0f;
            _stuckTimer = 0f;
            _wheelieCooldown = 0f;
            _wantInstantCounter = false;
            _vaultSpinDir = 1f;
            _wallTargetDir = 1f;
            _heldAxis = 0f;
            CurrentMatchupScore = 0;
        }

        public static bool CanUseWheelieStrike(VehicleController self, float dirToOpp)
        {
            if (self == null || self.Config == null || !self.IsRearWheelAttached || !self.IsFrontWheelAttached)
            {
                return false;
            }

            VehicleVisualStyle style = self.Config.visualStyle;
            if (style == VehicleVisualStyle.Formula || style == VehicleVisualStyle.SchoolBus)
            {
                return false;
            }

            if (style == VehicleVisualStyle.Forklift &&
                self.IsFrontWedgeAttached &&
                dirToOpp * self.FacingDirection > 0f)
            {
                // Forward scoop fights with low forks; rear attacks still lift rear wheel
                return false;
            }

            return true;
        }

        private static float GetWheelieStrikeChance(VehicleController self, float dirToOpp, bool isLowGravity)
        {
            if (self == null || self.Config == null)
            {
                return 0f;
            }

            bool oppBehind = dirToOpp * self.FacingDirection < 0f;
            float baseChance;
            switch (self.Config.visualStyle)
            {
                case VehicleVisualStyle.StuntBike:
                case VehicleVisualStyle.MonsterTruck:
                case VehicleVisualStyle.Buggy:
                    baseChance = 0.78f;
                    break;
                case VehicleVisualStyle.HeavyTruck:
                case VehicleVisualStyle.Dozer:
                    baseChance = 0.62f;
                    break;
                case VehicleVisualStyle.ArmoredApc:
                    baseChance = oppBehind ? 0.68f : 0.42f;
                    break;
                default:
                    baseChance = 0.68f;
                    break;
            }

            if (oppBehind && self.Config.visualStyle != VehicleVisualStyle.StuntBike)
            {
                baseChance = Mathf.Max(baseChance, 0.68f);
            }

            return Mathf.Clamp(baseChance + (isLowGravity ? 0.15f : 0f), 0f, 0.95f);
        }

        public PlayerInputFrame ComputeInput(
            VehicleController self,
            VehicleController opponent,
            ArenaController arena,
            bool isSuddenDeath,
            float dt,
            Vector2? nearestAllyPos = null)
        {
            if (self == null || self.IsDead || self.ChassisRb == null)
            {
                return default;
            }

            Vector2 pos = self.ChassisPosition;
            Vector2 vel = self.ChassisVelocity;
            float angle = Mathf.DeltaAngle(0f, self.ChassisRb.rotation);
            bool selfGrounded = self.IsGrounded;

            bool hasOpp = opponent != null && !opponent.IsDead && opponent.ChassisRb != null;
            Vector2 oppPos = hasOpp ? opponent.ChassisPosition : Vector2.zero;
            Vector2 oppVel = hasOpp ? opponent.ChassisVelocity : Vector2.zero;
            float oppAngle = hasOpp ? Mathf.DeltaAngle(0f, opponent.ChassisRb.rotation) : 0f;
            bool oppGrounded = hasOpp && opponent.IsGrounded;

            CurrentMatchupScore = (self.Config != null && hasOpp && opponent.Config != null)
                ? self.Config.EvaluateMatchupAgainst(opponent.Config)
                : 0;

            float dx = oppPos.x - pos.x;
            float absDx = Mathf.Abs(dx);
            float dirToOpp = dx >= 0f ? 1f : -1f;
            float gravityMag = Mathf.Abs(Physics2D.gravity.y);
            bool isLowGravity = gravityMag < 8.5f;
            bool isBoss = self.ScaleMultiplier > 1.15f;
            bool closedArena = arena != null && !arena.HasOpenDropEdges;

            _wheelieCooldown = Mathf.Max(0f, _wheelieCooldown - dt);

            // Priority 1: Gravity-Aware Airborne Control (Wall-Vault Flip / Formula Wedge / Dunk or Uppercut / Self-Righting)
            if (!selfGrounded)
            {
                float vaultMinVy = isLowGravity ? -2.2f : -1.2f;
                if (_tactic == AiTactic.WallVault && pos.y > -0.8f && vel.y > vaultMinVy && Mathf.Abs(angle) < 145f)
                {
                    return BuildFrame(_vaultSpinDir);
                }

                bool formulaWedge = self.Config != null &&
                                    self.Config.visualStyle == VehicleVisualStyle.Formula;

                float targetAngle = 0f;
                if (!formulaWedge && hasOpp)
                {
                    if (pos.y > oppPos.y + 0.55f && absDx < 3.6f && vel.y < 1.5f)
                    {
                        // Aerial stomp: tilt attacking wheel down onto opponent helmet
                        targetAngle = dirToOpp * -28f;
                    }
                    else if (absDx < (isLowGravity ? 5.8f : 4.2f) && CanUseWheelieStrike(self, dirToOpp))
                    {
                        // Aerial uppercut: raise leading/attacking wheel toward opponent
                        targetAngle = dirToOpp * 28f;
                    }
                }

                float lookahead = isLowGravity ? 0.24f : 0.16f;
                float deadzone = isLowGravity ? 7f : 9f;
                float predictedError = Mathf.DeltaAngle(targetAngle, angle) + self.ChassisAngularVelocity * lookahead;
                if (predictedError > deadzone)
                {
                    return BuildFrame(-1f);
                }

                if (predictedError < -deadzone)
                {
                    return BuildFrame(1f);
                }

                return BuildFrame(0f);
            }

            // Priority 2: Steep Tilt / Rollover Recovery on Ground
            if (Mathf.Abs(angle) > 56f)
            {
                return BuildFrame(angle > 0f ? -1f : 1f);
            }

            // Priority 3: Predictive Open-Edge Cliff Survival & Sumo/Bulldozer Kill Push
            if (arena != null && arena.HasOpenDropEdges)
            {
                float emergencyAxis = ApplyOpenEdgeSafetyFilter(0f, self, arena, pos, vel, gravityMag);
                if (Mathf.Abs(emergencyAxis) > 0.1f)
                {
                    return BuildFrame(emergencyAxis);
                }

                bool pushWindow = hasOpp &&
                    (oppGrounded || oppPos.y <= pos.y + 0.85f) &&
                    ((Mathf.Abs(oppPos.x) > Mathf.Abs(pos.x) + 0.6f && Mathf.Abs(oppPos.x) > 3.0f) ||
                     (isBoss && Mathf.Abs(oppVel.x) < 1.2f));
                if (pushWindow)
                {
                    float pushLimit = GetVehicleSafeHalfLimit(self, arena) - (isBoss ? 1.15f : 0.65f);
                    if (Mathf.Abs(pos.x) < pushLimit || pos.x * dirToOpp < 0f)
                    {
                        SwitchTactic(AiTactic.FullStrike, 0.75f);
                        return BuildSafeGroundFrame(dirToOpp, self, arena, pos, vel, gravityMag);
                    }
                }
            }

            // Priority 4: Overhead Sawblade & Vehicle-Scaled Crusher Timing & Caution
            if (arena != null && arena.Crushers != null)
            {
                float selfHalfLen = self.Config != null ? self.Config.chassisSize.x * 0.5f * self.ScaleMultiplier : 1.0f;
                for (int i = 0; i < arena.Crushers.Length; i++)
                {
                    HydraulicCrusherHazard crusher = arena.Crushers[i];
                    if (crusher == null)
                    {
                        continue;
                    }

                    float crusherCenterX = crusher.CurrentPosition.x;
                    float crusherDx = crusherCenterX - pos.x;
                    float absCrusherDx = Mathf.Abs(crusherDx);
                    float clearance = crusher.DangerHalfWidth + selfHalfLen + 0.95f;
                    bool mustAvoid = crusher.IsDangerous ||
                                     crusher.IsWarningImminent ||
                                     (crusher.IsHolding && absCrusherDx < clearance);
                    if (!mustAvoid)
                    {
                        continue;
                    }

                    if (absCrusherDx < clearance)
                    {
                        bool canSprintThrough = crusher.Phase != HydraulicCrusherHazard.CrusherPhase.Slamming &&
                                                crusher.Phase != HydraulicCrusherHazard.CrusherPhase.Holding &&
                                                absCrusherDx < 0.95f &&
                                                Mathf.Abs(vel.x) > 2.8f;
                        if (canSprintThrough)
                        {
                            return BuildSafeGroundFrame(vel.x >= 0f ? 1f : -1f, self, arena, pos, vel, gravityMag);
                        }

                        float escapeDir = pos.x >= crusherCenterX ? 1f : -1f;
                        return BuildSafeGroundFrame(escapeDir, self, arena, pos, vel, gravityMag);
                    }

                    bool oppAcrossPress = hasOpp && ((oppPos.x - crusherCenterX) * (pos.x - crusherCenterX) < 0f);
                    if (absCrusherDx < clearance + 1.15f && oppAcrossPress)
                    {
                        if (Mathf.Abs(vel.x) > 0.8f)
                        {
                            return BuildSafeGroundFrame(vel.x > 0f ? -1f : 1f, self, arena, pos, vel, gravityMag);
                        }

                        return BuildSafeGroundFrame(0f, self, arena, pos, vel, gravityMag);
                    }
                }
            }

            if (arena != null && arena.Saws != null)
            {
                for (int i = 0; i < arena.Saws.Length; i++)
                {
                    SpinningSawHazard saw = arena.Saws[i];
                    if (saw == null)
                    {
                        continue;
                    }

                    float sawDx = saw.CurrentPosition.x - pos.x;
                    if (Mathf.Abs(sawDx) < 2.8f && Mathf.Abs(pos.x) > 1.4f && (vel.x * sawDx > 0.35f || Mathf.Abs(vel.x) > 1.2f))
                    {
                        if (Mathf.Abs(vel.x) > 1.2f)
                        {
                            return BuildSafeGroundFrame(pos.x > saw.CurrentPosition.x ? 1f : -1f, self, arena, pos, vel, gravityMag);
                        }

                        return BuildSafeGroundFrame(0f, self, arena, pos, vel, gravityMag);
                    }
                }
            }

            // Priority 4.5: Anti-Wall-Climb & Elevated Corner Drop Defense
            if (closedArena && hasOpp)
            {
                bool oppNearWall = Mathf.Abs(oppPos.x) > 6.6f;
                bool oppElevatedOrClimbing = oppPos.y > pos.y + 0.48f ||
                                             (oppNearWall && (Mathf.Abs(oppAngle) > 28f || oppVel.y > 0.9f));
                bool bossCornerBait = isBoss &&
                                      Mathf.Abs(oppPos.x) > 7.4f &&
                                      oppVel.x * Mathf.Sign(oppPos.x) >= -0.3f;

                if (oppElevatedOrClimbing || bossCornerBait)
                {
                    _wantInstantCounter = true;
                    float safeStandOff = isBoss ? 5.2f : 4.5f;
                    float predictedDropX = Mathf.Clamp(oppPos.x + oppVel.x * 0.45f, -9.5f, 9.5f);
                    float distToDrop = Mathf.Abs(predictedDropX - pos.x);
                    float awayFromWall = -Mathf.Sign(oppPos.x);

                    if (distToDrop < safeStandOff || Mathf.Sign(oppPos.x) * pos.x > 4.4f)
                    {
                        return BuildSafeGroundFrame(awayFromWall, self, arena, pos, vel, gravityMag);
                    }

                    // Already at safe punish distance outside corner drop zone: hold ground & brake
                    if (Mathf.Abs(vel.x) > 1.0f)
                    {
                        return BuildSafeGroundFrame(vel.x > 0f ? -1f : 1f, self, arena, pos, vel, gravityMag);
                    }

                    return BuildSafeGroundFrame(0f, self, arena, pos, vel, gravityMag);
                }
            }

            // Priority 5: Incoming Aerial Attack Dodge & Setup Counter
            if (hasOpp && !oppGrounded && oppPos.y > pos.y + 0.80f)
            {
                float oppLandingX = oppPos.x + oppVel.x * 0.45f;
                float dangerRadius = isBoss ? 3.5f : 2.7f;
                if (Mathf.Abs(oppLandingX - pos.x) < dangerRadius)
                {
                    _wantInstantCounter = true;
                    bool oppLungingTowardMe = dx * oppVel.x < -1.5f;
                    float candidateDashX = pos.x + dirToOpp * 2.5f;
                    bool dashRoom = Mathf.Abs(oppPos.x) < 5.8f &&
                                    Mathf.Abs(candidateDashX) < 9.5f &&
                                    (arena == null || !arena.HasOpenDropEdges || Mathf.Abs(candidateDashX) < GetVehicleSafeHalfLimit(self, arena));

                    if (oppLungingTowardMe && dashRoom)
                    {
                        return BuildSafeGroundFrame(dirToOpp, self, arena, pos, vel, gravityMag);
                    }

                    float backDir = -dirToOpp;
                    if (arena != null && arena.HasOpenDropEdges && Mathf.Abs(pos.x + backDir * 1.8f) > GetVehicleSafeHalfLimit(self, arena))
                    {
                        return BuildSafeGroundFrame(dirToOpp, self, arena, pos, vel, gravityMag);
                    }

                    return BuildSafeGroundFrame(backDir, self, arena, pos, vel, gravityMag);
                }
            }

            // Priority 6: Opportunistic Vulnerability & Wheelie Counter Punish
            float punishTiltThreshold = CurrentMatchupScore < 0 ? 22f : (CurrentMatchupScore > 0 ? 24f : 28f);
            if (Difficulty == AiDifficulty.Easy)
            {
                punishTiltThreshold += 9f;
            }
            else if (Difficulty == AiDifficulty.Hard)
            {
                punishTiltThreshold -= 5f;
            }
            if (hasOpp && ((_wantInstantCounter && oppGrounded) || (Mathf.Abs(oppAngle) > punishTiltThreshold && absDx < 6.5f)))
            {
                _wantInstantCounter = false;
                if (CanUseWheelieStrike(self, dirToOpp) && absDx > 1.8f && absDx < 6.2f)
                {
                    _wheelieCooldown = 1.1f;
                    SwitchTactic(AiTactic.WheelieStrike, 0.92f);
                    return BuildSafeGroundFrame(
                        EvaluateGroundTacticAxis(self, pos, vel, dirToOpp, absDx, arena, angle, isBoss),
                        self, arena, pos, vel, gravityMag);
                }

                SwitchTactic(AiTactic.FullStrike, CurrentMatchupScore < 0 ? 0.65f : 0.90f);
                return BuildSafeGroundFrame(dirToOpp, self, arena, pos, vel, gravityMag);
            }

            if (oppGrounded)
            {
                _wantInstantCounter = false;
            }

            // Priority 7: Sudden Death High-Ground Control
            if (isSuddenDeath)
            {
                if (Mathf.Abs(pos.x) > 2.4f && pos.y < -1.2f)
                {
                    return BuildSafeGroundFrame(pos.x > 0f ? -1f : 1f, self, arena, pos, vel, gravityMag);
                }

                SwitchTactic(AiTactic.FullStrike, 0.65f);
                return BuildSafeGroundFrame(hasOpp ? dirToOpp : (pos.x > 0f ? -1f : 1f), self, arena, pos, vel, gravityMag);
            }

            // Priority 8: Tactical Ground State Machine (with Counter-Pick Stances)
            bool heavyBully = CurrentMatchupScore > 0 &&
                              self.Config != null &&
                              self.Config.visualStyle == VehicleVisualStyle.HeavyTruck;
            float stuckTimeout = heavyBully ? 0.85f : (CurrentMatchupScore < 0 ? 0.28f : 0.50f);

            if (hasOpp && absDx < 2.4f && Mathf.Abs(vel.x) < 0.7f)
            {
                _stuckTimer += dt;
                if (_stuckTimer > stuckTimeout)
                {
                    _stuckTimer = 0f;
                    if (CurrentMatchupScore < 0 && arena != null && !arena.HasOpenDropEdges && Mathf.Abs(pos.x) > 4.5f)
                    {
                        StartWallVault(pos.x);
                    }
                    else
                    {
                        SwitchTactic(AiTactic.CounterBackstep, CurrentMatchupScore < 0 ? 0.48f : 0.42f);
                    }
                }
            }
            else
            {
                _stuckTimer = 0f;
            }

            bool selfLightOrAgile = self.Config != null &&
                                    (self.Config.maxAngularSpeed >= 300f ||
                                     (hasOpp && opponent.Config != null && self.Config.chassisMass < opponent.Config.chassisMass - 1.0f));

            // Disengage early if trickster window ended and opponent regained balance
            if (CurrentMatchupScore < 0 &&
                _tactic == AiTactic.FullStrike &&
                _tacticTimer < 0.35f &&
                hasOpp &&
                Mathf.Abs(oppAngle) < 16f &&
                absDx > 3.2f)
            {
                SwitchTactic(AiTactic.StalkWait, 0.75f);
            }

            // Reactive trap springs
            if (CurrentMatchupScore < 0 &&
                hasOpp &&
                absDx < 5.2f &&
                oppVel.x * dx < -2.4f &&
                _tactic != AiTactic.WallVault &&
                _tactic != AiTactic.CounterBackstep)
            {
                if (arena == null || !arena.HasOpenDropEdges)
                {
                    if (Random.value < 0.75f)
                    {
                        StartWallVault(pos.x);
                    }
                    else
                    {
                        SwitchTactic(AiTactic.CounterBackstep, 0.44f);
                    }
                }
                else if (Mathf.Abs(pos.x) < 3.5f)
                {
                    SwitchTactic(AiTactic.CounterBackstep, 0.40f);
                }
            }
            else if (_tactic == AiTactic.StalkWait && hasOpp && absDx < 3.9f && Mathf.Abs(oppVel.x) > 3.2f && oppVel.x * dx < 0f)
            {
                if (arena != null && !arena.HasOpenDropEdges && (Mathf.Abs(pos.x) > 5.0f || selfLightOrAgile))
                {
                    StartWallVault(pos.x);
                }
                else
                {
                    SwitchTactic(AiTactic.CounterBackstep, 0.34f);
                }
            }
            else if (_tactic == AiTactic.RampAmbush && hasOpp && absDx < 3.6f)
            {
                if (_wheelieCooldown <= 0f && CanUseWheelieStrike(self, dirToOpp) && Random.value < GetWheelieStrikeChance(self, dirToOpp, isLowGravity))
                {
                    _wheelieCooldown = 1.25f;
                    SwitchTactic(AiTactic.WheelieStrike, 0.90f);
                }
                else
                {
                    SwitchTactic(AiTactic.FullStrike, CurrentMatchupScore < 0 ? 0.65f : 0.90f);
                }
            }
            else if (_tactic == AiTactic.FullStrike &&
                     hasOpp &&
                     _wheelieCooldown <= 0f &&
                     absDx >= 2.2f &&
                     absDx <= 4.8f &&
                     Mathf.Abs(angle) < 14f &&
                     CanUseWheelieStrike(self, dirToOpp))
            {
                _wheelieCooldown = 1.25f;
                if (Random.value < GetWheelieStrikeChance(self, dirToOpp, isLowGravity))
                {
                    SwitchTactic(AiTactic.WheelieStrike, 0.88f);
                }
            }

            _tacticTimer -= dt;
            if (_tacticTimer <= 0f)
            {
                if (_tactic == AiTactic.CounterBackstep)
                {
                    if (CurrentMatchupScore < 0 && (!hasOpp || Mathf.Abs(oppAngle) < 20f))
                    {
                        SwitchTactic(Random.value < 0.5f ? AiTactic.StalkWait : AiTactic.FeintBait, 0.75f);
                    }
                    else if (hasOpp && absDx >= 2.2f && absDx <= 5.5f && CanUseWheelieStrike(self, dirToOpp))
                    {
                        _wheelieCooldown = 1.1f;
                        SwitchTactic(AiTactic.WheelieStrike, 0.90f);
                    }
                    else
                    {
                        SwitchTactic(AiTactic.FullStrike, 0.95f);
                    }
                }
                else
                {
                    ChooseNextTactic(self, pos, oppPos, absDx, dirToOpp, arena, selfLightOrAgile, isBoss, isLowGravity);
                }
            }

            float desiredAxis = EvaluateGroundTacticAxis(self, pos, vel, dirToOpp, absDx, arena, angle, isBoss);
            if (nearestAllyPos.HasValue && selfGrounded && hasOpp)
            {
                Vector2 allyPos = nearestAllyPos.Value;
                float allyDxFromOpp = allyPos.x - oppPos.x;
                float selfDxFromOpp = pos.x - oppPos.x;
                bool sameSide = allyDxFromOpp * selfDxFromOpp > 0f;
                bool selfIsBehindAlly = Mathf.Abs(selfDxFromOpp) > Mathf.Abs(allyDxFromOpp);
                float allyGap = Mathf.Abs(pos.x - allyPos.x);
                if (sameSide && selfIsBehindAlly && allyGap < 2.3f && absDx > 2.2f)
                {
                    // Mild anti-clumping offset so multi-bot waves flank instead of stacking bumper-to-bumper.
                    desiredAxis *= 0.25f;
                }
            }

            _heldAxis = ApplyOpenEdgeSafetyFilter(
                desiredAxis,
                self, arena, pos, vel, gravityMag);
            return BuildFrame(_heldAxis);
        }

        private void ChooseNextTactic(
            VehicleController self,
            Vector2 pos,
            Vector2 oppPos,
            float absDx,
            float dirToOpp,
            ArenaController arena,
            bool selfLightOrAgile,
            bool isBoss,
            bool isLowGravity)
        {
            bool openEdges = arena != null && arena.HasOpenDropEdges;
            bool canWheelie = CanUseWheelieStrike(self, dirToOpp);
            bool sawNearCenter = false;
            if (arena != null && arena.Saws != null)
            {
                for (int i = 0; i < arena.Saws.Length; i++)
                {
                    if (arena.Saws[i] != null && Mathf.Abs(arena.Saws[i].CurrentPosition.x) < 2.2f)
                    {
                        sawNearCenter = true;
                        break;
                    }
                }
            }

            // Boss Stance: Open-Edge Sumo Bulldozer vs Closed-Arena Anti-Corner Tactics
            if (isBoss)
            {
                if (openEdges)
                {
                    float openRoll = Random.value;
                    if (Mathf.Abs(oppPos.x) > 3.5f)
                    {
                        if (openRoll < 0.70f)
                        {
                            SwitchTactic(AiTactic.FullStrike, Random.Range(0.90f, 1.25f));
                        }
                        else if (canWheelie && absDx >= 2.2f && absDx <= 5.5f && _wheelieCooldown <= 0f)
                        {
                            _wheelieCooldown = 1.15f;
                            SwitchTactic(AiTactic.WheelieStrike, Random.Range(0.85f, 1.05f));
                        }
                        else
                        {
                            SwitchTactic(AiTactic.FullStrike, 0.95f);
                        }
                    }
                    else if (canWheelie && absDx >= 2.0f && absDx <= 5.5f && _wheelieCooldown <= 0f && openRoll < 0.45f)
                    {
                        _wheelieCooldown = 1.15f;
                        SwitchTactic(AiTactic.WheelieStrike, Random.Range(0.85f, 1.05f));
                    }
                    else if (openRoll < 0.90f)
                    {
                        SwitchTactic(AiTactic.FullStrike, Random.Range(0.90f, 1.20f));
                    }
                    else
                    {
                        SwitchTactic(AiTactic.FeintBait, 0.55f);
                    }

                    return;
                }

                if (canWheelie && absDx >= 2.2f && absDx <= 5.5f && _wheelieCooldown <= 0f && Random.value < 0.58f)
                {
                    _wheelieCooldown = 1.25f;
                    SwitchTactic(AiTactic.WheelieStrike, Random.Range(0.90f, 1.10f));
                    return;
                }

                float bossRoll = Random.value;
                if (bossRoll < 0.35f)
                {
                    SwitchTactic(AiTactic.FeintBait, 0.65f);
                }
                else if (bossRoll < 0.60f)
                {
                    SwitchTactic(AiTactic.StalkWait, 0.60f);
                }
                else
                {
                    SwitchTactic(AiTactic.FullStrike, 0.85f);
                }

                return;
            }

            // Stance 1: Advantage (+1) -> Aggressive Bully Pressure (mixed with Wheelie Strikes)
            if (CurrentMatchupScore > 0)
            {
                if (canWheelie && absDx >= 2.2f && absDx <= 5.2f && _wheelieCooldown <= 0f &&
                    Random.value < GetWheelieStrikeChance(self, dirToOpp, isLowGravity) * 0.85f * GetDifficultyWheelieMultiplier())
                {
                    _wheelieCooldown = 1.25f;
                    SwitchTactic(AiTactic.WheelieStrike, Random.Range(0.85f, 1.05f));
                    return;
                }

                float r = Random.value;
                if (absDx > 3.0f)
                {
                    if (r < 0.82f)
                    {
                        SwitchTactic(AiTactic.FullStrike, Random.Range(0.95f, 1.40f));
                    }
                    else
                    {
                        SwitchTactic(AiTactic.FeintBait, 0.50f);
                    }
                }
                else
                {
                    if (r < 0.76f)
                    {
                        SwitchTactic(AiTactic.FullStrike, Random.Range(0.85f, 1.25f));
                    }
                    else
                    {
                        SwitchTactic(AiTactic.CounterBackstep, 0.32f);
                    }
                }

                return;
            }

            // Stance 2: Disadvantage (-1) -> Cunning Evasive Trickster
            if (CurrentMatchupScore < 0)
            {
                if (!openEdges && Mathf.Abs(pos.x) > (isLowGravity ? 4.2f : 4.8f) && absDx < 5.8f && Random.value < (isLowGravity ? 0.88f : 0.80f))
                {
                    StartWallVault(pos.x);
                    return;
                }

                float r = Random.value;
                if (absDx > 4.2f)
                {
                    if (canWheelie && absDx < 5.8f && _wheelieCooldown <= 0f && r < 0.35f)
                    {
                        _wheelieCooldown = 1.25f;
                        SwitchTactic(AiTactic.WheelieStrike, 0.88f);
                    }
                    else if (r < 0.48f)
                    {
                        SwitchTactic(AiTactic.StalkWait, Random.Range(0.65f, 1.15f));
                    }
                    else if (r < 0.72f)
                    {
                        SwitchTactic(AiTactic.FeintBait, Random.Range(0.75f, 0.95f));
                    }
                    else if (r < 0.94f && !sawNearCenter)
                    {
                        SwitchTactic(AiTactic.RampAmbush, Random.Range(0.95f, 1.40f));
                    }
                    else
                    {
                        SwitchTactic(AiTactic.FullStrike, 0.60f);
                    }
                }
                else if (!openEdges)
                {
                    if (r < 0.55f)
                    {
                        StartWallVault(pos.x);
                    }
                    else if (r < 0.85f)
                    {
                        SwitchTactic(AiTactic.CounterBackstep, 0.48f);
                    }
                    else
                    {
                        SwitchTactic(AiTactic.FeintBait, 0.75f);
                    }
                }
                else
                {
                    if (openEdges && Mathf.Abs(pos.x) > GetVehicleSafeHalfLimit(self, arena) - 2.0f)
                    {
                        SwitchTactic(r < 0.65f ? AiTactic.FullStrike : AiTactic.RampAmbush, 0.70f);
                    }
                    else if (r < 0.55f)
                    {
                        SwitchTactic(AiTactic.CounterBackstep, 0.45f);
                    }
                    else if (r < 0.90f)
                    {
                        SwitchTactic(AiTactic.FeintBait, 0.75f);
                    }
                    else
                    {
                        SwitchTactic(AiTactic.StalkWait, 0.75f);
                    }
                }

                return;
            }

            // Stance 3: Neutral (0) -> Balanced Tactical Mix + Low-G Air & Wheelie Exploitation
            if (!openEdges && Mathf.Abs(pos.x) > (isLowGravity ? 4.5f : 5.5f) && absDx < 5.5f && Random.value < (isLowGravity ? 0.82f : 0.65f))
            {
                StartWallVault(pos.x);
                return;
            }

            bool nearOpenEdge = openEdges && Mathf.Abs(pos.x) > GetVehicleSafeHalfLimit(self, arena) - 2.0f;
            if (nearOpenEdge)
            {
                SwitchTactic(Random.value < 0.70f ? AiTactic.FullStrike : AiTactic.RampAmbush, 0.75f);
                return;
            }

            if (canWheelie && absDx >= 2.0f && absDx <= 5.6f && _wheelieCooldown <= 0f &&
                Random.value < GetWheelieStrikeChance(self, dirToOpp, isLowGravity) * GetDifficultyWheelieMultiplier())
            {
                _wheelieCooldown = 1.25f;
                SwitchTactic(AiTactic.WheelieStrike, Random.Range(0.85f, 1.05f));
                return;
            }

            float roll = Random.value;

            if (absDx > 3.8f)
            {
                if (roll < (isLowGravity ? 0.24f : 0.34f))
                {
                    SwitchTactic(AiTactic.StalkWait, Random.Range(0.55f, 1.10f));
                    return;
                }

                if (roll < (isLowGravity ? 0.42f : 0.59f) && absDx < 8.2f)
                {
                    SwitchTactic(AiTactic.FeintBait, Random.Range(0.70f, 0.92f));
                    return;
                }

                if (roll < (isLowGravity ? 0.80f : 0.81f) && Mathf.Abs(oppPos.x) > 3.2f && !sawNearCenter)
                {
                    SwitchTactic(AiTactic.RampAmbush, Random.Range(0.95f, 1.45f));
                    return;
                }

                if (!openEdges && (selfLightOrAgile || isLowGravity) && roll < 0.94f)
                {
                    StartWallVault(pos.x);
                    return;
                }

                SwitchTactic(AiTactic.FullStrike, Random.Range(0.80f, 1.25f));
                return;
            }

            if (roll < 0.30f)
            {
                SwitchTactic(AiTactic.CounterBackstep, Random.Range(0.36f, 0.48f));
            }
            else if (roll < 0.52f)
            {
                SwitchTactic(AiTactic.FeintBait, Random.Range(0.68f, 0.85f));
            }
            else if (!openEdges && (selfLightOrAgile || isLowGravity) && roll < 0.72f)
            {
                StartWallVault(pos.x);
            }
            else
            {
                SwitchTactic(AiTactic.FullStrike, Random.Range(0.80f, 1.20f));
            }
        }

        private float EvaluateGroundTacticAxis(
            VehicleController self,
            Vector2 pos,
            Vector2 vel,
            float dirToOpp,
            float absDx,
            ArenaController arena,
            float angle,
            bool isBoss)
        {
            bool openEdges = arena != null && arena.HasOpenDropEdges;
            float safeLimit = openEdges ? GetVehicleSafeHalfLimit(self, arena) : 9.5f;

            switch (_tactic)
            {
                case AiTactic.WheelieStrike:
                {
                    float elapsed = _tacticDuration - _tacticTimer;
                    const float preloadTime = 0.18f;
                    bool cliffBehind = openEdges && (pos.x * (-dirToOpp) > safeLimit - 2.4f);

                    if (elapsed < preloadTime && !cliffBehind)
                    {
                        return -dirToOpp;
                    }

                    float leadTilt = angle * dirToOpp;
                    if (leadTilt > 50f)
                    {
                        return -dirToOpp;
                    }

                    if (leadTilt > 42f)
                    {
                        return 0f;
                    }

                    return dirToOpp;
                }

                case AiTactic.StalkWait:
                {
                    float desiredMin = CurrentMatchupScore < 0 ? 5.8f : 4.6f;
                    float desiredMax = CurrentMatchupScore < 0 ? 7.6f : 6.2f;
                    if (absDx > desiredMax)
                    {
                        return dirToOpp;
                    }

                    if (absDx < desiredMin)
                    {
                        if (openEdges && (pos.x * (-dirToOpp) > safeLimit - 2.2f))
                        {
                            return 0f;
                        }

                        return -dirToOpp;
                    }

                    if (Mathf.Abs(vel.x) > 1.4f)
                    {
                        return vel.x > 0f ? -1f : 1f;
                    }

                    return 0f;
                }

                case AiTactic.FeintBait:
                {
                    float elapsed = _tacticDuration - _tacticTimer;
                    float lungeTime = CurrentMatchupScore < 0 ? 0.22f : 0.30f;
                    if (elapsed < lungeTime)
                    {
                        return dirToOpp;
                    }

                    if (openEdges && (pos.x * (-dirToOpp) > safeLimit - 2.6f))
                    {
                        return 0f;
                    }

                    return -dirToOpp;
                }

                case AiTactic.RampAmbush:
                {
                    if (pos.x > 0.85f)
                    {
                        return -1f;
                    }

                    if (pos.x < -0.85f)
                    {
                        return 1f;
                    }

                    if (Mathf.Abs(vel.x) > 1.1f)
                    {
                        return vel.x > 0f ? -1f : 1f;
                    }

                    return 0f;
                }

                case AiTactic.WallVault:
                    return _wallTargetDir;

                case AiTactic.CounterBackstep:
                    if (openEdges && (pos.x * (-dirToOpp) > safeLimit - 2.2f))
                    {
                        return 0f;
                    }

                    return -dirToOpp;

                case AiTactic.FullStrike:
                default:
                    if (isBoss && !openEdges && Mathf.Abs(pos.x) > 6.5f && Mathf.Sign(pos.x) == dirToOpp)
                    {
                        return 0f;
                    }

                    return dirToOpp;
            }
        }

        private static float GetVehicleSafeHalfLimit(VehicleController self, ArenaController arena)
        {
            float wheelHalfSpan = (self != null && self.Config != null ? self.Config.wheelBaseHalfWidth : 0.8f) *
                                  (self != null ? self.ScaleMultiplier : 1f);
            float safeHalf = arena != null ? arena.SafePlatformHalfWidth : 9.0f;
            return Mathf.Max(1.5f, safeHalf - wheelHalfSpan - 0.55f);
        }

        private static float ComputeStoppingDistance(
            VehicleController self,
            ArenaController arena,
            float outwardSpeed,
            float gravityMag)
        {
            if (outwardSpeed <= 0.05f)
            {
                return 0f;
            }

            bool icy = arena != null && arena.IsBlackIceActive;
            float lagTime = icy ? 0.55f : 0.36f;
            float baseDecel = icy
                ? 2.5f
                : ((self != null && self.Config != null && self.Config.chassisMass >= 7.0f) ? 7.2f : 9.2f);
            float gravFactor = Mathf.Clamp(gravityMag / 12.5f, 0.45f, 1.0f);
            float effDecel = Mathf.Max(1.8f, baseDecel * gravFactor);
            return outwardSpeed * lagTime + (outwardSpeed * outwardSpeed) / (2f * effDecel);
        }

        private static float ApplyOpenEdgeSafetyFilter(
            float desiredAxis,
            VehicleController self,
            ArenaController arena,
            Vector2 pos,
            Vector2 vel,
            float gravityMag)
        {
            if (arena == null || !arena.HasOpenDropEdges)
            {
                return desiredAxis;
            }

            float safeLimit = GetVehicleSafeHalfLimit(self, arena);

            // Check A: Hard outer cliff boundary + current-velocity stopping distance emergency brake
            float stopRight = vel.x > 0.2f ? ComputeStoppingDistance(self, arena, vel.x, gravityMag) : 0f;
            float stopLeft = vel.x < -0.2f ? ComputeStoppingDistance(self, arena, -vel.x, gravityMag) : 0f;
            if (pos.x >= safeLimit || (vel.x > 0.2f && pos.x + stopRight >= safeLimit))
            {
                return -1f;
            }

            if (pos.x <= -safeLimit || (vel.x < -0.2f && pos.x - stopLeft <= -safeLimit))
            {
                return 1f;
            }

            // Check B: Pre-acceleration lookahead so bots never accelerate from standstill off a nearby edge
            if (Mathf.Abs(desiredAxis) > 0.1f)
            {
                float dir = Mathf.Sign(desiredAxis);
                float distToEdge = safeLimit - pos.x * dir;
                float projectedSpeed = Mathf.Max(0f, vel.x * dir) + (arena.IsBlackIceActive ? 2.2f : 2.8f);
                float projectedStop = ComputeStoppingDistance(self, arena, projectedSpeed, gravityMag);
                if (distToEdge <= projectedStop)
                {
                    return vel.x * dir > 0.35f ? -dir : 0f;
                }
            }

            // Check C: Collapsed Crumbling Bridge gap avoidance + retreat from Cracked slab under tires
            if (arena.BridgeSegments != null && arena.BridgeSegments.Length > 0)
            {
                float wheelHalfSpan = (self != null && self.Config != null ? self.Config.wheelBaseHalfWidth : 0.8f) *
                                      (self != null ? self.ScaleMultiplier : 1f);
                bool standingOnCracked = false;
                float crackedEscapeDir = 0f;

                for (int i = 0; i < arena.BridgeSegments.Length; i++)
                {
                    BreakableBridgeSegment seg = arena.BridgeSegments[i];
                    if (seg == null)
                    {
                        continue;
                    }

                    if (!seg.IsCollapsed)
                    {
                        if (seg.State == BreakableBridgeSegment.BridgeState.Cracked &&
                            Mathf.Abs(pos.x - seg.InitialWorldX) <= 1.15f + wheelHalfSpan * 0.5f)
                        {
                            standingOnCracked = true;
                            crackedEscapeDir = pos.x >= 0f ? 1f : -1f;
                        }

                        continue;
                    }

                    float toHole = seg.InitialWorldX - pos.x;
                    float holeDir = toHole >= 0f ? 1f : -1f;
                    float distToGapEdge = Mathf.Abs(toHole) - 1.0f - wheelHalfSpan - 0.35f;
                    if (distToGapEdge <= -0.4f)
                    {
                        continue;
                    }

                    if (vel.x * holeDir > 0.25f)
                    {
                        float stopDist = ComputeStoppingDistance(self, arena, Mathf.Abs(vel.x), gravityMag);
                        if (distToGapEdge <= stopDist)
                        {
                            return -holeDir;
                        }
                    }

                    if (desiredAxis * holeDir > 0.1f)
                    {
                        float projectedSpeed = Mathf.Max(0f, vel.x * holeDir) + 2.6f;
                        float projectedStop = ComputeStoppingDistance(self, arena, projectedSpeed, gravityMag);
                        if (distToGapEdge <= projectedStop)
                        {
                            return vel.x * holeDir > 0.35f ? -holeDir : (standingOnCracked ? crackedEscapeDir : 0f);
                        }
                    }
                }

                if (standingOnCracked && Mathf.Abs(desiredAxis) < 0.1f)
                {
                    float distToPierEdge = safeLimit - pos.x * crackedEscapeDir;
                    if (distToPierEdge > 0.35f)
                    {
                        return crackedEscapeDir;
                    }
                }
            }

            return desiredAxis;
        }

        private static PlayerInputFrame BuildSafeGroundFrame(
            float desiredAxis,
            VehicleController self,
            ArenaController arena,
            Vector2 pos,
            Vector2 vel,
            float gravityMag)
        {
            return BuildFrame(ApplyOpenEdgeSafetyFilter(desiredAxis, self, arena, pos, vel, gravityMag));
        }

        private void StartWallVault(float currentX)
        {
            _wallTargetDir = currentX >= 0f ? 1f : -1f;
            _vaultSpinDir = _wallTargetDir;
            SwitchTactic(AiTactic.WallVault, Random.Range(1.05f, 1.40f));
        }

        private float GetDifficultyWheelieMultiplier()
        {
            return Difficulty switch
            {
                AiDifficulty.Easy => 0.55f,
                AiDifficulty.Hard => 1.18f,
                _ => 1f
            };
        }

        private void SwitchTactic(AiTactic next, float duration)
        {
            if (Difficulty == AiDifficulty.Easy && (next == AiTactic.StalkWait || next == AiTactic.FeintBait))
            {
                duration *= 1.25f;
            }
            else if (Difficulty == AiDifficulty.Hard && next == AiTactic.StalkWait)
            {
                duration *= 0.80f;
            }

            _tactic = next;
            _tacticDuration = duration;
            _tacticTimer = duration;
        }

        private static PlayerInputFrame BuildFrame(float axis)
        {
            return new PlayerInputFrame
            {
                Left = axis < -0.1f,
                Right = axis > 0.1f,
                Axis = axis < -0.1f ? -1f : (axis > 0.1f ? 1f : 0f)
            };
        }
    }
}
