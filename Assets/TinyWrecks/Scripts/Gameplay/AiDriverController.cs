using TinyWrecks.Arena;
using TinyWrecks.Config;
using TinyWrecks.Input;
using TinyWrecks.Vehicles;
using UnityEngine;

namespace TinyWrecks.Gameplay
{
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
            FullStrike = 5
        }

        private AiTactic _tactic = AiTactic.StalkWait;
        private float _tacticTimer;
        private float _tacticDuration;
        private float _stuckTimer;
        private bool _wantInstantCounter;
        private float _vaultSpinDir = 1f;
        private float _wallTargetDir = 1f;
        private float _heldAxis;

        public string CurrentTacticName => _tactic.ToString();
        public int CurrentMatchupScore { get; private set; }

        public void ResetState()
        {
            _tactic = AiTactic.StalkWait;
            _tacticTimer = 0f;
            _tacticDuration = 0f;
            _stuckTimer = 0f;
            _wantInstantCounter = false;
            _vaultSpinDir = 1f;
            _wallTargetDir = 1f;
            _heldAxis = 0f;
            CurrentMatchupScore = 0;
        }

        public PlayerInputFrame ComputeInput(
            VehicleController self,
            VehicleController opponent,
            ArenaController arena,
            bool isSuddenDeath,
            float dt)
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

            // Priority 1: Airborne Control (Wall-Vault Flip / Formula Wedge / Stomp Aim / Self-Righting)
            if (!selfGrounded)
            {
                if (_tactic == AiTactic.WallVault && pos.y > -0.6f && vel.y > -1.2f && Mathf.Abs(angle) < 135f)
                {
                    return BuildFrame(_vaultSpinDir);
                }

                bool formulaWedge = self.Config != null &&
                                    self.Config.visualStyle == VehicleVisualStyle.Formula &&
                                    CurrentMatchupScore > 0;

                float targetAngle = 0f;
                if (!formulaWedge && hasOpp && pos.y > oppPos.y + 1.0f && absDx < 2.3f && vel.y < 0.8f)
                {
                    // Tilt slightly toward opponent to stomp wheels onto their helmet
                    targetAngle = dx > 0f ? -14f : 14f;
                }

                float predictedError = Mathf.DeltaAngle(targetAngle, angle) + self.ChassisAngularVelocity * 0.17f;
                if (predictedError > 10f)
                {
                    return BuildFrame(-1f);
                }

                if (predictedError < -10f)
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

            // Priority 3: Open-Edge Cliff Survival & Sumo Kill Punish
            if (arena != null && arena.HasOpenDropEdges)
            {
                float safeHalf = arena.SafePlatformHalfWidth;
                if (pos.x > safeHalf - 1.45f && vel.x > 1.0f)
                {
                    return BuildFrame(-1f);
                }

                if (pos.x < -safeHalf + 1.45f && vel.x < -1.0f)
                {
                    return BuildFrame(1f);
                }

                if (hasOpp &&
                    Mathf.Abs(oppPos.x) > Mathf.Abs(pos.x) + 0.9f &&
                    Mathf.Abs(oppPos.x) > 3.6f &&
                    (oppGrounded || oppPos.y <= pos.y + 0.8f))
                {
                    if (Mathf.Abs(pos.x) < safeHalf - 1.35f || pos.x * dirToOpp < 0f)
                    {
                        SwitchTactic(AiTactic.FullStrike, 0.75f);
                        return BuildFrame(dirToOpp);
                    }
                }
            }

            // Priority 4: Overhead Sawblade Timing & Caution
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
                            return BuildFrame(pos.x > saw.CurrentPosition.x ? 1f : -1f);
                        }

                        return BuildFrame(0f);
                    }
                }
            }

            // Priority 5: Incoming Aerial Attack Dodge & Setup Counter
            if (hasOpp && !oppGrounded && oppPos.y > pos.y + 1.05f)
            {
                float oppLandingX = oppPos.x + oppVel.x * 0.38f;
                if (Mathf.Abs(oppLandingX - pos.x) < 2.6f)
                {
                    _wantInstantCounter = true;
                    bool oppLungingTowardMe = dx * oppVel.x < -1.5f;
                    float candidateDashX = pos.x + dirToOpp * 2.5f;
                    bool dashRoom = Mathf.Abs(candidateDashX) < 9.5f &&
                                    (arena == null || !arena.HasOpenDropEdges || Mathf.Abs(candidateDashX) < arena.SafePlatformHalfWidth - 1.2f);

                    if (oppLungingTowardMe && dashRoom)
                    {
                        return BuildFrame(dirToOpp);
                    }

                    float backDir = -dirToOpp;
                    if (arena != null && arena.HasOpenDropEdges && Mathf.Abs(pos.x + backDir * 1.8f) > arena.SafePlatformHalfWidth - 1.0f)
                    {
                        return BuildFrame(dirToOpp);
                    }

                    return BuildFrame(backDir);
                }
            }

            // Priority 6: Opportunistic Vulnerability Punish
            float punishTiltThreshold = CurrentMatchupScore < 0 ? 22f : (CurrentMatchupScore > 0 ? 24f : 28f);
            if (hasOpp && ((_wantInstantCounter && oppGrounded) || (Mathf.Abs(oppAngle) > punishTiltThreshold && absDx < 6.5f)))
            {
                _wantInstantCounter = false;
                SwitchTactic(AiTactic.FullStrike, CurrentMatchupScore < 0 ? 0.65f : 0.90f);
                return BuildFrame(dirToOpp);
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
                    return BuildFrame(pos.x > 0f ? -1f : 1f);
                }

                SwitchTactic(AiTactic.FullStrike, 0.65f);
                return BuildFrame(hasOpp ? dirToOpp : (pos.x > 0f ? -1f : 1f));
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
                SwitchTactic(AiTactic.FullStrike, CurrentMatchupScore < 0 ? 0.65f : 0.90f);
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
                    else
                    {
                        SwitchTactic(AiTactic.FullStrike, 0.95f);
                    }
                }
                else
                {
                    ChooseNextTactic(pos, oppPos, absDx, arena, selfLightOrAgile);
                }
            }

            _heldAxis = EvaluateGroundTacticAxis(pos, vel, dirToOpp, absDx, arena);
            return BuildFrame(_heldAxis);
        }

        private void ChooseNextTactic(
            Vector2 pos,
            Vector2 oppPos,
            float absDx,
            ArenaController arena,
            bool selfLightOrAgile)
        {
            bool openEdges = arena != null && arena.HasOpenDropEdges;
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

            // Stance 1: Advantage (+1) -> Aggressive Bully Pressure
            if (CurrentMatchupScore > 0)
            {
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
                if (!openEdges && Mathf.Abs(pos.x) > 4.8f && absDx < 5.8f && Random.value < 0.80f)
                {
                    StartWallVault(pos.x);
                    return;
                }

                float r = Random.value;
                if (absDx > 4.2f)
                {
                    if (r < 0.36f)
                    {
                        SwitchTactic(AiTactic.StalkWait, Random.Range(0.65f, 1.15f));
                    }
                    else if (r < 0.70f)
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
                    if (r < 0.55f)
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

            // Stance 3: Neutral (0) -> Balanced Tactical Mix
            if (!openEdges && Mathf.Abs(pos.x) > 5.5f && absDx < 5.0f && Random.value < 0.65f)
            {
                StartWallVault(pos.x);
                return;
            }

            float roll = Random.value;

            if (absDx > 3.8f)
            {
                if (roll < 0.34f)
                {
                    SwitchTactic(AiTactic.StalkWait, Random.Range(0.55f, 1.10f));
                    return;
                }

                if (roll < 0.59f && absDx < 8.2f)
                {
                    SwitchTactic(AiTactic.FeintBait, Random.Range(0.70f, 0.92f));
                    return;
                }

                if (roll < 0.81f && Mathf.Abs(oppPos.x) > 3.2f && !sawNearCenter)
                {
                    SwitchTactic(AiTactic.RampAmbush, Random.Range(0.95f, 1.45f));
                    return;
                }

                if (!openEdges && selfLightOrAgile && roll < 0.94f)
                {
                    StartWallVault(pos.x);
                    return;
                }

                SwitchTactic(AiTactic.FullStrike, Random.Range(0.80f, 1.25f));
                return;
            }

            if (roll < 0.32f)
            {
                SwitchTactic(AiTactic.CounterBackstep, Random.Range(0.36f, 0.48f));
            }
            else if (roll < 0.55f)
            {
                SwitchTactic(AiTactic.FeintBait, Random.Range(0.68f, 0.85f));
            }
            else if (!openEdges && selfLightOrAgile && roll < 0.72f)
            {
                StartWallVault(pos.x);
            }
            else
            {
                SwitchTactic(AiTactic.FullStrike, Random.Range(0.80f, 1.20f));
            }
        }

        private float EvaluateGroundTacticAxis(Vector2 pos, Vector2 vel, float dirToOpp, float absDx, ArenaController arena)
        {
            switch (_tactic)
            {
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
                        if (arena != null && arena.HasOpenDropEdges && Mathf.Abs(pos.x - dirToOpp * 1.5f) > arena.SafePlatformHalfWidth - 1.2f)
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
                    return elapsed < lungeTime ? dirToOpp : -dirToOpp;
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
                    if (arena != null && arena.HasOpenDropEdges && Mathf.Abs(pos.x - dirToOpp * 1.5f) > arena.SafePlatformHalfWidth - 1.2f)
                    {
                        return 0f;
                    }

                    return -dirToOpp;

                case AiTactic.FullStrike:
                default:
                    return dirToOpp;
            }
        }

        private void StartWallVault(float currentX)
        {
            _wallTargetDir = currentX >= 0f ? 1f : -1f;
            _vaultSpinDir = _wallTargetDir;
            SwitchTactic(AiTactic.WallVault, Random.Range(1.05f, 1.40f));
        }

        private void SwitchTactic(AiTactic next, float duration)
        {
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
