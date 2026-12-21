using System.Collections;
using System.Collections.Generic;
using TinyWrecks.Arena;
using TinyWrecks.Config;
using TinyWrecks.Input;
using TinyWrecks.UI;
using TinyWrecks.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TinyWrecks.Gameplay
{
    public enum MatchState
    {
        MainMenu = 0,
        Playing = 1,
        KnockoutSlowMo = 2,
        MatchOver = 3
    }

    public enum GameMode
    {
        VsAi = 0,
        Local2P = 1,
        KingOfTheHill = 2,
        Missions = 3
    }

    /// <summary>
    /// Authoritative game loop controller managing Main Menu selection, 1P vs AI, 2P Local,
    /// King of the Hill, 12-mission Solo Campaign, Chaos mutators, Sudden Death hazards, and KO flow.
    /// </summary>
    public class MatchManager : MonoBehaviour
    {
        private const string BestStreakPrefKey = "TW_BestKothStreak";
        private const string MissionsMaskPrefKey = "TW_MissionsMask";
        private const string DozerUnlockedPrefKey = "TW_DozerUnlocked";
        private static readonly Vector2 BaselineGravity = new Vector2(0f, -12.5f);

        public static MatchManager Instance { get; private set; }

        [Header("Configs & Catalogs")]
        [SerializeField] private MatchConfig matchConfig;
        [SerializeField] private VehicleController vehiclePrefab;
        [SerializeField] private VehicleConfig[] vehicleCatalog;
        [SerializeField] private ArenaController[] arenaPrefabs;

        [Header("Scene References")]
        [SerializeField] private ArenaController fallbackArena;
        [SerializeField] private MatchInputRouter inputRouter;
        [SerializeField] private AiDriverController aiDriver;
        [SerializeField] private ExplosionPool explosionPool;
        [SerializeField] private ExplosiveHazard tntCratePrefab;
        [SerializeField] private DynamicArenaCamera arenaCamera;
        [SerializeField] private MatchHudController hud;

        private float _baseFixedDeltaTime;
        private Coroutine _roundTransitionRoutine;
        private ArenaController _activeArenaInstance;

        private GameMode _gameMode = GameMode.VsAi;
        private int _p1CarChoice = -1;
        private int _p2CarChoice = -1;
        private int _arenaChoice = -1;
        private RoundMutator _chaosMutator = RoundMutator.None;
        private int _selectedMissionIndex;
        private int _lastArenaIndex = -1;
        private bool _isNewKothRecord;
        private float _motorMultiplierP1 = 1f;
        private float _motorMultiplierP2 = 1f;
        private float _airdropTimer;
        private readonly List<ExplosiveHazard> _runtimeAirdrops = new List<ExplosiveHazard>();

        public MatchState State { get; private set; }
        public GameMode Mode => _gameMode;
        public bool IsVsAi => _gameMode != GameMode.Local2P;
        public bool IsKingOfTheHill => _gameMode == GameMode.KingOfTheHill;
        public bool IsMissions => _gameMode == GameMode.Missions;
        public bool IsSurvivalMode => IsKingOfTheHill || (IsMissions && CurrentMission.ObjectiveType == MissionObjectiveType.SurvivalWaves);
        public MissionDefinition CurrentMission => MissionCatalog.GetMission(_selectedMissionIndex);
        public RoundMutator SelectedChaosMutator => _chaosMutator;
        public RoundMutator ActiveRoundMutator { get; private set; }
        public int SelectedMissionIndex => _selectedMissionIndex;
        public int MissionsCompletedMask { get; private set; }
        public bool IsDozerUnlocked { get; private set; }
        public int P1Stars { get; private set; }
        public int P2Stars { get; private set; }
        public int CurrentStreak { get; private set; }
        public int CurrentWave { get; private set; }
        public int BestKothStreak { get; private set; }
        public float RoundElapsed { get; private set; }
        public bool IsSuddenDeath { get; private set; }
        public VehicleController ActiveVehicleP1 { get; private set; }
        public VehicleController ActiveVehicleP2 { get; private set; }
        public ArenaController ActiveArena => _activeArenaInstance;
        public MatchInputRouter InputRouter => inputRouter;
        public int VehicleCatalogCount => vehicleCatalog != null ? vehicleCatalog.Length : 0;
        public int UnlockedVehicleCount => CountUnlockedVehicles();
        public int ArenaCatalogCount => arenaPrefabs != null ? arenaPrefabs.Length : 0;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _baseFixedDeltaTime = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
            Physics2D.gravity = BaselineGravity;
            LoadProgressionState();
        }

        private void Start()
        {
            if (hud != null)
            {
                hud.BindActions(
                    Rematch,
                    ReturnToMainMenu,
                    SetGameMode,
                    CycleP1Car,
                    CycleP2Car,
                    CycleArena,
                    CycleChaosMutator,
                    SelectMission,
                    StartMatchFromMenu,
                    ToggleSfx);
            }

            if (inputRouter != null)
            {
                inputRouter.OnMenuKeyPressed += HandleMenuKeyPressed;
            }

            ReturnToMainMenu();
        }

        private void OnDisable()
        {
            RestoreNormalTimeScale();
            Physics2D.gravity = BaselineGravity;
        }

        private void OnDestroy()
        {
            RestoreNormalTimeScale();
            Physics2D.gravity = BaselineGravity;
            if (inputRouter != null)
            {
                inputRouter.OnMenuKeyPressed -= HandleMenuKeyPressed;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void SetGameMode(GameMode mode)
        {
            _gameMode = mode;
            RefreshMainMenuUi();
        }

        public void SetGameMode(bool vsAi)
        {
            SetGameMode(vsAi ? GameMode.VsAi : GameMode.Local2P);
        }

        public void ToggleSfx()
        {
            ArcadeAudioManager.Instance?.ToggleMute();
            RefreshMainMenuUi();
        }

        public void CycleP1Car(int delta)
        {
            _p1CarChoice = CycleChoice(_p1CarChoice, UnlockedVehicleCount, delta);
            if (_p1CarChoice >= 0 && _p1CarChoice < VehicleCatalogCount && vehicleCatalog[_p1CarChoice] != null)
            {
                ArcadeAudioManager.Instance?.PlayEnginePreview(vehicleCatalog[_p1CarChoice].visualStyle);
            }

            RefreshMainMenuUi();
        }

        public void CycleP2Car(int delta)
        {
            _p2CarChoice = CycleChoice(_p2CarChoice, UnlockedVehicleCount, delta);
            if (!IsKingOfTheHill && !IsMissions && _p2CarChoice >= 0 && _p2CarChoice < VehicleCatalogCount && vehicleCatalog[_p2CarChoice] != null)
            {
                ArcadeAudioManager.Instance?.PlayEnginePreview(vehicleCatalog[_p2CarChoice].visualStyle);
            }

            RefreshMainMenuUi();
        }

        public void CycleArena(int delta)
        {
            _arenaChoice = CycleChoice(_arenaChoice, ArenaCatalogCount, delta);
            if (State == MatchState.MainMenu)
            {
                SpawnArenaInstance(_arenaChoice >= 0 ? _arenaChoice : 0);
                if (arenaCamera != null)
                {
                    arenaCamera.SnapToArenaDefault();
                }
            }

            RefreshMainMenuUi();
        }

        public void CycleChaosMutator(int delta)
        {
            const int mutatorCount = 7; // None..Random
            int next = ((int)_chaosMutator + delta) % mutatorCount;
            if (next < 0)
            {
                next += mutatorCount;
            }

            _chaosMutator = (RoundMutator)next;
            RefreshMainMenuUi();
        }

        public void SelectMission(int zeroBasedIndex)
        {
            _selectedMissionIndex = Mathf.Clamp(zeroBasedIndex, 0, MissionCatalog.MissionCount - 1);
            if (State == MatchState.MainMenu)
            {
                MissionDefinition mission = CurrentMission;
                SpawnArenaInstance(mission.ArenaIndex);
                if (arenaCamera != null)
                {
                    arenaCamera.SnapToArenaDefault();
                }
            }

            RefreshMainMenuUi();
        }

        public void StartMatchFromMenu()
        {
            StartMatch();
        }

        public void ReturnToMainMenu()
        {
            if (_roundTransitionRoutine != null)
            {
                StopCoroutine(_roundTransitionRoutine);
                _roundTransitionRoutine = null;
            }

            RestoreNormalTimeScale();
            ResetGlobalMutators();
            ClearRuntimeAirdrops();
            ClearActiveVehicles();
            P1Stars = 0;
            P2Stars = 0;
            CurrentStreak = 0;
            CurrentWave = 0;
            _isNewKothRecord = false;
            RoundElapsed = 0f;
            IsSuddenDeath = false;
            ActiveRoundMutator = RoundMutator.None;

            int previewArena = IsMissions
                ? CurrentMission.ArenaIndex
                : (_arenaChoice >= 0 ? _arenaChoice : 0);
            SpawnArenaInstance(previewArena);

            if (arenaCamera != null)
            {
                arenaCamera.SnapToArenaDefault();
            }

            if (hud != null)
            {
                hud.HideWinnerScreen();
                hud.HideRoundBanner();
                hud.SetSuddenDeathVisible(false);
                hud.ShowMainMenu(true);
            }

            RefreshMainMenuUi();
            State = MatchState.MainMenu;
        }

        public void StartMatch()
        {
            if (_roundTransitionRoutine != null)
            {
                StopCoroutine(_roundTransitionRoutine);
                _roundTransitionRoutine = null;
            }

            RestoreNormalTimeScale();
            P1Stars = 0;
            P2Stars = 0;
            CurrentStreak = 0;
            CurrentWave = IsSurvivalMode ? 1 : 0;
            _isNewKothRecord = false;
            LoadProgressionState();
            _lastArenaIndex = -1;

            if (hud != null)
            {
                hud.ShowMainMenu(false);
                hud.HideWinnerScreen();
                hud.UpdateScores(P1Stars, P2Stars, -1, GetCurrentTargetStars());
                hud.UpdateKothStats(
                    CurrentWave,
                    CurrentStreak,
                    IsMissions ? CurrentMission.TargetCount : BestKothStreak,
                    IsMissions);
            }

            StartRound();
        }

        public void Rematch()
        {
            StartMatch();
        }

        public void TriggerCameraShake(float intensity)
        {
            if (arenaCamera != null)
            {
                arenaCamera.TriggerShake(intensity);
            }
        }

        public void PlayWorldExplosion(Vector2 worldPos, float shakeIntensity = 0.35f)
        {
            if (explosionPool != null)
            {
                explosionPool.PlayExplosion(worldPos);
            }

            if (arenaCamera != null)
            {
                arenaCamera.TriggerShake(shakeIntensity);
            }

            ArcadeAudioManager.Instance?.PlayKoExplosion();
        }

        public bool TryForceStartRoundForTest(bool vsAi, int arenaIdx, int p1CarIdx, int p2CarIdx)
        {
            _gameMode = vsAi ? GameMode.VsAi : GameMode.Local2P;
            _arenaChoice = arenaIdx;
            _p1CarChoice = p1CarIdx;
            _p2CarChoice = p2CarIdx;
            _chaosMutator = RoundMutator.None;
            StartMatch();
            return ActiveArena != null && ActiveVehicleP1 != null && ActiveVehicleP2 != null;
        }

        public bool TryForceStartRoundWithMutatorForTest(bool vsAi, int arenaIdx, int p1CarIdx, int p2CarIdx, RoundMutator mutator)
        {
            _gameMode = vsAi ? GameMode.VsAi : GameMode.Local2P;
            _arenaChoice = arenaIdx;
            _p1CarChoice = p1CarIdx;
            _p2CarChoice = p2CarIdx;
            _chaosMutator = mutator;
            StartMatch();
            return ActiveArena != null && ActiveVehicleP1 != null && ActiveVehicleP2 != null;
        }

        public bool TryForceStartKothForTest(int arenaIdx, int p1CarIdx)
        {
            _gameMode = GameMode.KingOfTheHill;
            _arenaChoice = arenaIdx;
            _p1CarChoice = p1CarIdx;
            _chaosMutator = RoundMutator.None;
            StartMatch();
            return ActiveArena != null && ActiveVehicleP1 != null && ActiveVehicleP2 != null;
        }

        public bool TryForceStartMissionForTest(int missionZeroBasedIndex)
        {
            _gameMode = GameMode.Missions;
            _selectedMissionIndex = Mathf.Clamp(missionZeroBasedIndex, 0, MissionCatalog.MissionCount - 1);
            StartMatch();
            return ActiveArena != null && ActiveVehicleP1 != null && ActiveVehicleP2 != null;
        }

        public void ResetBestKothStreakForTest(int value)
        {
            BestKothStreak = Mathf.Max(0, value);
            PlayerPrefs.SetInt(BestStreakPrefKey, BestKothStreak);
            PlayerPrefs.Save();
            RefreshMainMenuUi();
        }

        public void GetProgressionSnapshotForTest(out int missionsMask, out bool dozerUnlocked, out int bestStreak)
        {
            missionsMask = MissionsCompletedMask;
            dozerUnlocked = IsDozerUnlocked;
            bestStreak = BestKothStreak;
        }

        public void RestoreProgressionStateForTest(int missionsMask, bool dozerUnlocked, int bestStreak)
        {
            MissionsCompletedMask = missionsMask;
            IsDozerUnlocked = dozerUnlocked;
            BestKothStreak = Mathf.Max(0, bestStreak);
            PlayerPrefs.SetInt(MissionsMaskPrefKey, MissionsCompletedMask);
            PlayerPrefs.SetInt(DozerUnlockedPrefKey, IsDozerUnlocked ? 1 : 0);
            PlayerPrefs.SetInt(BestStreakPrefKey, BestKothStreak);
            PlayerPrefs.Save();
            RefreshMainMenuUi();
        }

        private void StartRound()
        {
            RestoreNormalTimeScale();
            ResetGlobalMutators();
            ClearRuntimeAirdrops();
            ClearActiveVehicles();

            RoundElapsed = 0f;
            IsSuddenDeath = false;

            MissionDefinition mission = CurrentMission;
            int arenaIdx = IsMissions
                ? mission.ArenaIndex
                : (_arenaChoice >= 0 ? _arenaChoice : PickRandomArenaAvoidRepeat());
            ArenaController arena = SpawnArenaInstance(arenaIdx);
            _lastArenaIndex = arenaIdx;

            if (arena != null)
            {
                arena.ResetLava();
            }

            RoundMutator resolvedMutator = IsMissions
                ? mission.Mutator
                : MissionCatalog.ResolveConcreteMutator(_chaosMutator);
            ApplyMutatorEnvironment(resolvedMutator, arena);

            if (aiDriver != null)
            {
                aiDriver.ResetState();
            }

            if (inputRouter != null)
            {
                inputRouter.ClearOverrides();
                inputRouter.SoloModeArrowsControlP1 = IsVsAi;
            }

            VehicleConfig p1Cfg = IsMissions
                ? ResolveVehicleConfigUnrestricted(mission.PlayerVehicleIndex)
                : ResolveUnlockedVehicleConfig(_p1CarChoice);

            VehicleConfig p2Cfg;
            float p2Scale = 1f;
            float p2BossMotor = 1f;
            if (IsMissions)
            {
                int enemyIdx = mission.ObjectiveType == MissionObjectiveType.SurvivalWaves
                    ? mission.GetEnemyVehicleIndexForWave(Mathf.Max(0, CurrentWave - 1))
                    : mission.EnemyVehicleIndex;
                p2Cfg = ResolveVehicleConfigUnrestricted(enemyIdx);
                p2Scale = mission.EnemyScaleMultiplier;
                p2BossMotor = mission.EnemyMotorMultiplier;
            }
            else
            {
                p2Cfg = IsKingOfTheHill
                    ? ResolveUnlockedVehicleConfig(-1)
                    : ResolveUnlockedVehicleConfig(_p2CarChoice);
            }

            ActiveVehicleP1 = SpawnVehicle(0, 1, arena != null ? arena.SpawnPointP1 : null, p1Cfg, 1f, _motorMultiplierP1);
            ActiveVehicleP2 = SpawnVehicle(1, -1, arena != null ? arena.SpawnPointP2 : null, p2Cfg, p2Scale, _motorMultiplierP2 * p2BossMotor);

            if (resolvedMutator == RoundMutator.OneWheelDerby)
            {
                ActiveVehicleP1?.ApplyOneWheelMutator();
                ActiveVehicleP2?.ApplyOneWheelMutator();
            }

            if (arenaCamera != null)
            {
                arenaCamera.SetTargets(
                    ActiveVehicleP1 != null && ActiveVehicleP1.ChassisRb != null ? ActiveVehicleP1.ChassisRb.transform : null,
                    ActiveVehicleP2 != null && ActiveVehicleP2.ChassisRb != null ? ActiveVehicleP2.ChassisRb.transform : null);
            }

            if (hud != null)
            {
                int aiMatchup = (IsVsAi && p2Cfg != null) ? p2Cfg.EvaluateMatchupAgainst(p1Cfg) : 0;
                string botTag = IsMissions && mission.ObjectiveType == MissionObjectiveType.BossDuel
                    ? "BOSS"
                    : (aiMatchup > 0 ? "BOT - AGGRO" : (aiMatchup < 0 ? "BOT - TRICKY" : "BOT"));
                string p2Name = p2Cfg != null ? p2Cfg.vehicleName : "Buggy";
                if (IsMissions && mission.ObjectiveType == MissionObjectiveType.BossDuel)
                {
                    p2Name = "MEGA-DOZER";
                }

                hud.SetSuddenDeathVisible(false);
                hud.HideRoundBanner();
                hud.ConfigureMatchHud(
                    _gameMode,
                    p1Cfg != null ? p1Cfg.vehicleName : "Buggy",
                    p2Name,
                    arena != null ? arena.ArenaName : "Arena",
                    botTag,
                    GetCurrentTargetStars(),
                    resolvedMutator,
                    IsSurvivalMode,
                    IsMissions ? $"#{mission.Number} {mission.Title}" : null);
                if (IsSurvivalMode)
                {
                    hud.UpdateKothStats(
                        CurrentWave,
                        CurrentStreak,
                        IsMissions ? mission.TargetCount : BestKothStreak,
                        IsMissions);
                }
            }

            ArcadeAudioManager.Instance?.PlayRoundStart();
            State = MatchState.Playing;
        }

        private void SpawnNextSurvivalWave()
        {
            RestoreNormalTimeScale();
            ClearRuntimeAirdrops();
            DestroyVehicle(ActiveVehicleP2);
            ActiveVehicleP2 = null;

            RoundElapsed = 0f;
            IsSuddenDeath = false;
            _airdropTimer = 1.4f;
            if (_activeArenaInstance != null)
            {
                _activeArenaInstance.ResetLava();
            }

            if (aiDriver != null)
            {
                aiDriver.ResetState();
            }

            Transform spawnPoint = _activeArenaInstance != null ? _activeArenaInstance.SpawnPointP2 : null;
            int enemyFacing = -1;
            if (_activeArenaInstance != null && ActiveVehicleP1 != null)
            {
                Transform sp1 = _activeArenaInstance.SpawnPointP1;
                Transform sp2 = _activeArenaInstance.SpawnPointP2;
                Vector2 p1Pos = ActiveVehicleP1.ChassisPosition;
                if (sp1 != null && sp2 != null)
                {
                    float d1 = Vector2.Distance(p1Pos, sp1.position);
                    float d2 = Vector2.Distance(p1Pos, sp2.position);
                    spawnPoint = d1 >= d2 ? sp1 : sp2;
                }

                if (spawnPoint != null)
                {
                    enemyFacing = spawnPoint.position.x <= p1Pos.x ? 1 : -1;
                }
            }

            MissionDefinition mission = CurrentMission;
            VehicleConfig p1Cfg = ActiveVehicleP1 != null ? ActiveVehicleP1.Config : null;
            VehicleConfig p2Cfg = IsMissions
                ? ResolveVehicleConfigUnrestricted(mission.GetEnemyVehicleIndexForWave(Mathf.Max(0, CurrentWave - 1)))
                : ResolveUnlockedVehicleConfig(-1);

            ActiveVehicleP2 = SpawnVehicle(1, enemyFacing, spawnPoint, p2Cfg, 1f, _motorMultiplierP2);
            if (ActiveRoundMutator == RoundMutator.OneWheelDerby)
            {
                ActiveVehicleP2?.ApplyOneWheelMutator();
            }

            if (arenaCamera != null)
            {
                arenaCamera.SetTargets(
                    ActiveVehicleP1 != null && ActiveVehicleP1.ChassisRb != null ? ActiveVehicleP1.ChassisRb.transform : null,
                    ActiveVehicleP2 != null && ActiveVehicleP2.ChassisRb != null ? ActiveVehicleP2.ChassisRb.transform : null);
            }

            if (hud != null)
            {
                int aiMatchup = p2Cfg != null ? p2Cfg.EvaluateMatchupAgainst(p1Cfg) : 0;
                string botTag = aiMatchup > 0 ? "BOT - AGGRO" : (aiMatchup < 0 ? "BOT - TRICKY" : "BOT");

                hud.SetSuddenDeathVisible(false);
                hud.HideRoundBanner();
                hud.ConfigureMatchHud(
                    _gameMode,
                    p1Cfg != null ? p1Cfg.vehicleName : "Buggy",
                    p2Cfg != null ? p2Cfg.vehicleName : "Buggy",
                    _activeArenaInstance != null ? _activeArenaInstance.ArenaName : "Arena",
                    botTag,
                    GetCurrentTargetStars(),
                    ActiveRoundMutator,
                    IsSurvivalMode,
                    IsMissions ? $"#{mission.Number} {mission.Title}" : null);
                hud.UpdateKothStats(
                    CurrentWave,
                    CurrentStreak,
                    IsMissions ? mission.TargetCount : BestKothStreak,
                    IsMissions);
            }

            ArcadeAudioManager.Instance?.PlayRoundStart();
            State = MatchState.Playing;
        }

        private ArenaController SpawnArenaInstance(int index)
        {
            if (_activeArenaInstance != null && _activeArenaInstance != fallbackArena)
            {
                Destroy(_activeArenaInstance.gameObject);
                _activeArenaInstance = null;
            }

            if (arenaPrefabs != null && arenaPrefabs.Length > 0)
            {
                int safeIdx = Mathf.Clamp(index, 0, arenaPrefabs.Length - 1);
                ArenaController prefab = arenaPrefabs[safeIdx];
                if (prefab != null)
                {
                    _activeArenaInstance = Instantiate(prefab, Vector3.zero, Quaternion.identity);
                    _activeArenaInstance.name = prefab.name;
                    if (fallbackArena != null)
                    {
                        fallbackArena.gameObject.SetActive(false);
                    }
                }
            }

            if (_activeArenaInstance == null && fallbackArena != null)
            {
                fallbackArena.gameObject.SetActive(true);
                _activeArenaInstance = fallbackArena;
            }

            if (_activeArenaInstance != null && arenaCamera != null)
            {
                arenaCamera.ConfigureBounds(
                    _activeArenaInstance.MinOrthoSize,
                    _activeArenaInstance.MaxOrthoSize,
                    _activeArenaInstance.MinCenterBounds,
                    _activeArenaInstance.MaxCenterBounds);
            }

            return _activeArenaInstance;
        }

        private int PickRandomArenaAvoidRepeat()
        {
            int count = ArenaCatalogCount;
            if (count <= 1)
            {
                return 0;
            }

            int pick = Random.Range(0, count);
            if (pick == _lastArenaIndex)
            {
                pick = (pick + Random.Range(1, count)) % count;
            }

            return pick;
        }

        private VehicleConfig ResolveUnlockedVehicleConfig(int choiceIndex)
        {
            int unlockedCount = UnlockedVehicleCount;
            if (vehicleCatalog == null || unlockedCount <= 0)
            {
                return null;
            }

            if (choiceIndex >= 0 && choiceIndex < unlockedCount)
            {
                return vehicleCatalog[choiceIndex];
            }

            return vehicleCatalog[Random.Range(0, unlockedCount)];
        }

        private VehicleConfig ResolveVehicleConfigUnrestricted(int choiceIndex)
        {
            if (vehicleCatalog == null || vehicleCatalog.Length == 0)
            {
                return null;
            }

            int safe = Mathf.Clamp(choiceIndex, 0, vehicleCatalog.Length - 1);
            return vehicleCatalog[safe];
        }

        private int CountUnlockedVehicles()
        {
            if (vehicleCatalog == null || vehicleCatalog.Length == 0)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < vehicleCatalog.Length; i++)
            {
                VehicleConfig cfg = vehicleCatalog[i];
                if (cfg != null && (!cfg.requiresCampaignUnlock || IsDozerUnlocked))
                {
                    count++;
                }
            }

            return count;
        }

        private void LoadProgressionState()
        {
            BestKothStreak = PlayerPrefs.GetInt(BestStreakPrefKey, 0);
            MissionsCompletedMask = PlayerPrefs.GetInt(MissionsMaskPrefKey, 0);
            IsDozerUnlocked = PlayerPrefs.GetInt(DozerUnlockedPrefKey, 0) == 1;
        }

        private int GetCurrentTargetStars()
        {
            if (IsMissions && CurrentMission.ObjectiveType != MissionObjectiveType.SurvivalWaves)
            {
                return Mathf.Max(1, CurrentMission.TargetCount);
            }

            return matchConfig != null ? matchConfig.starsToWin : 5;
        }

        private void ResetGlobalMutators()
        {
            Physics2D.gravity = BaselineGravity;
            _motorMultiplierP1 = 1f;
            _motorMultiplierP2 = 1f;
            _airdropTimer = 0f;
            if (_activeArenaInstance != null)
            {
                _activeArenaInstance.ApplyIceMutator(false);
            }
        }

        private void ApplyMutatorEnvironment(RoundMutator mutator, ArenaController arena)
        {
            ActiveRoundMutator = mutator;
            _motorMultiplierP1 = 1f;
            _motorMultiplierP2 = 1f;
            _airdropTimer = 0f;
            Physics2D.gravity = BaselineGravity;

            if (arena != null)
            {
                arena.ApplyIceMutator(mutator == RoundMutator.BlackIce);
            }

            switch (mutator)
            {
                case RoundMutator.MoonGravity:
                    Physics2D.gravity = new Vector2(0f, -5.2f);
                    break;
                case RoundMutator.TurboNitro:
                    _motorMultiplierP1 = 1.48f;
                    _motorMultiplierP2 = 1.48f;
                    break;
                case RoundMutator.TntAirdrop:
                    _airdropTimer = 1.4f;
                    break;
            }
        }

        private void ClearRuntimeAirdrops()
        {
            for (int i = 0; i < _runtimeAirdrops.Count; i++)
            {
                if (_runtimeAirdrops[i] != null)
                {
                    Destroy(_runtimeAirdrops[i].gameObject);
                }
            }

            _runtimeAirdrops.Clear();
        }

        private void SpawnTntAirdrop()
        {
            if (tntCratePrefab == null)
            {
                return;
            }

            float halfWidth = _activeArenaInstance != null ? Mathf.Min(7.2f, _activeArenaInstance.SafePlatformHalfWidth - 1.5f) : 6f;
            float spawnX = Random.Range(-halfWidth, halfWidth);
            ExplosiveHazard crate = Instantiate(tntCratePrefab, new Vector3(spawnX, 6.2f, 0f), Quaternion.identity);
            crate.MarkDynamicAirdrop();
            _runtimeAirdrops.Add(crate);
        }

        private static int CycleChoice(int current, int catalogCount, int delta)
        {
            if (catalogCount <= 0)
            {
                return -1;
            }

            int totalStates = catalogCount + 1; // index 0 maps to -1 (Random)
            int shifted = (current + 1 + delta) % totalStates;
            if (shifted < 0)
            {
                shifted += totalStates;
            }

            return shifted - 1;
        }

        private void RefreshMainMenuUi()
        {
            if (hud == null)
            {
                return;
            }

            string p1Label = _p1CarChoice >= 0 && _p1CarChoice < UnlockedVehicleCount && vehicleCatalog[_p1CarChoice] != null
                ? vehicleCatalog[_p1CarChoice].vehicleName.ToUpperInvariant()
                : "RANDOM";

            string p2Label = _p2CarChoice >= 0 && _p2CarChoice < UnlockedVehicleCount && vehicleCatalog[_p2CarChoice] != null
                ? vehicleCatalog[_p2CarChoice].vehicleName.ToUpperInvariant()
                : "RANDOM";

            string arenaLabel = _arenaChoice >= 0 && _arenaChoice < ArenaCatalogCount && arenaPrefabs[_arenaChoice] != null
                ? arenaPrefabs[_arenaChoice].ArenaName.ToUpperInvariant()
                : "RANDOM";

            bool muted = ArcadeAudioManager.Instance != null && ArcadeAudioManager.Instance.IsMuted;
            hud.UpdateMainMenuState(
                _gameMode,
                p1Label,
                p2Label,
                arenaLabel,
                BestKothStreak,
                muted,
                _chaosMutator,
                _selectedMissionIndex,
                MissionsCompletedMask,
                IsDozerUnlocked);
        }

        private VehicleController SpawnVehicle(
            int playerIndex,
            int facing,
            Transform spawnPoint,
            VehicleConfig cfg,
            float scaleMultiplier = 1f,
            float motorMultiplier = 1f)
        {
            if (vehiclePrefab == null)
            {
                return null;
            }

            Vector3 pos = spawnPoint != null ? spawnPoint.position : new Vector3(facing * -6f, -2f, 0f);
            VehicleController vehicle = Instantiate(vehiclePrefab, pos, Quaternion.identity);
            vehicle.name = playerIndex == 0 ? "Vehicle_P1" : (IsVsAi ? "Vehicle_AI" : "Vehicle_P2");
            vehicle.Initialize(playerIndex, facing, cfg, scaleMultiplier, motorMultiplier);

            if (vehicle.DriverHead != null)
            {
                vehicle.DriverHead.OnHeadKnockedOut += HandleHeadKnockedOut;
            }

            return vehicle;
        }

        private void ClearActiveVehicles()
        {
            DestroyVehicle(ActiveVehicleP1);
            DestroyVehicle(ActiveVehicleP2);
            ActiveVehicleP1 = null;
            ActiveVehicleP2 = null;
        }

        private void DestroyVehicle(VehicleController vehicle)
        {
            if (vehicle == null)
            {
                return;
            }

            if (vehicle.DriverHead != null)
            {
                vehicle.DriverHead.OnHeadKnockedOut -= HandleHeadKnockedOut;
            }

            Destroy(vehicle.gameObject);
        }

        private void HandleMenuKeyPressed()
        {
            if (State == MatchState.MainMenu)
            {
#if !UNITY_EDITOR
                Application.Quit();
#endif
                return;
            }

            ReturnToMainMenu();
        }

        private void Update()
        {
            if (State == MatchState.MainMenu)
            {
                ArcadeAudioManager.Instance?.UpdateVehicleEngines(null, null, false);
                Keyboard kb = Keyboard.current;
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                {
                    StartMatchFromMenu();
                }

                return;
            }

            if (inputRouter != null)
            {
                if (ActiveVehicleP1 != null && !ActiveVehicleP1.IsDead && State != MatchState.MatchOver)
                {
                    ActiveVehicleP1.SetInput(inputRouter.P1Input);
                }
            }

            if (ActiveVehicleP2 != null && !ActiveVehicleP2.IsDead && State != MatchState.MatchOver)
            {
                if (IsVsAi && aiDriver != null)
                {
                    PlayerInputFrame aiFrame = aiDriver.ComputeInput(
                        ActiveVehicleP2,
                        ActiveVehicleP1,
                        _activeArenaInstance,
                        IsSuddenDeath,
                        Time.deltaTime);
                    ActiveVehicleP2.SetInput(aiFrame);
                }
                else if (inputRouter != null)
                {
                    ActiveVehicleP2.SetInput(inputRouter.P2Input);
                }
            }

            bool engineRunning = State == MatchState.Playing || State == MatchState.KnockoutSlowMo;
            ArcadeAudioManager.Instance?.UpdateVehicleEngines(ActiveVehicleP1, ActiveVehicleP2, engineRunning);

            if (State != MatchState.Playing || matchConfig == null)
            {
                return;
            }

            if (ActiveRoundMutator == RoundMutator.TntAirdrop)
            {
                _airdropTimer -= Time.deltaTime;
                if (_airdropTimer <= 0f)
                {
                    SpawnTntAirdrop();
                    _airdropTimer = 4.5f;
                }
            }

            float suddenDeathDelay = (IsMissions && CurrentMission.SuddenDeathDelayOverride > 0f)
                ? CurrentMission.SuddenDeathDelayOverride
                : matchConfig.suddenDeathDelaySeconds;

            RoundElapsed += Time.deltaTime;
            if (RoundElapsed >= suddenDeathDelay)
            {
                if (!IsSuddenDeath)
                {
                    IsSuddenDeath = true;
                    ArcadeAudioManager.Instance?.PlaySuddenDeathAlert();
                    if (hud != null)
                    {
                        hud.SetSuddenDeathVisible(true);
                    }
                }

                if (_activeArenaInstance != null)
                {
                    _activeArenaInstance.AdvanceLava(matchConfig.lavaRiseSpeed, matchConfig.lavaMaxTopY, Time.deltaTime);
                }
            }
        }

        private void HandleHeadKnockedOut(VehicleController victim, Vector2 impactPoint)
        {
            if (State != MatchState.Playing || victim == null)
            {
                return;
            }

            State = MatchState.KnockoutSlowMo;

            int winnerIndex = victim.PlayerIndex == 0 ? 1 : 0;
            if (IsSurvivalMode)
            {
                if (winnerIndex == 0)
                {
                    CurrentStreak++;
                    CurrentWave++;
                    if (IsKingOfTheHill && CurrentStreak > BestKothStreak)
                    {
                        BestKothStreak = CurrentStreak;
                        _isNewKothRecord = true;
                        PlayerPrefs.SetInt(BestStreakPrefKey, BestKothStreak);
                        PlayerPrefs.Save();
                    }

                    RoundElapsed = 0f;
                    IsSuddenDeath = false;
                    if (_activeArenaInstance != null)
                    {
                        _activeArenaInstance.ResetLava();
                    }

                    if (hud != null)
                    {
                        hud.SetSuddenDeathVisible(false);
                    }
                }
            }
            else
            {
                if (winnerIndex == 0)
                {
                    P1Stars++;
                }
                else
                {
                    P2Stars++;
                }
            }

            victim.ExplodeAndWreck(impactPoint);

            if (explosionPool != null)
            {
                explosionPool.PlayExplosion(impactPoint);
            }

            if (arenaCamera != null)
            {
                arenaCamera.TriggerShake(0.42f);
            }

            if (hud != null)
            {
                if (IsSurvivalMode)
                {
                    hud.UpdateKothStats(
                        CurrentWave,
                        CurrentStreak,
                        IsMissions ? CurrentMission.TargetCount : BestKothStreak,
                        IsMissions);
                    hud.ShowRoundBanner(winnerIndex, CurrentStreak);
                }
                else
                {
                    hud.UpdateScores(P1Stars, P2Stars, winnerIndex, GetCurrentTargetStars());
                    hud.ShowRoundBanner(winnerIndex);
                }
            }

            if (_roundTransitionRoutine != null)
            {
                StopCoroutine(_roundTransitionRoutine);
            }

            _roundTransitionRoutine = StartCoroutine(KnockoutSequenceRoutine(winnerIndex));
        }

        private IEnumerator KnockoutSequenceRoutine(int winnerIndex)
        {
            if (IsSurvivalMode && winnerIndex == 0)
            {
                RestoreNormalTimeScale();
                if (IsMissions && CurrentStreak >= CurrentMission.TargetCount)
                {
                    yield return null;
                    HandleMissionOutcome(true);
                    _roundTransitionRoutine = null;
                    yield break;
                }

                const float kothWaveClearDelay = 0.55f;
                float elapsed = 0f;
                while (elapsed < kothWaveClearDelay)
                {
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }

                SpawnNextSurvivalWave();
                _roundTransitionRoutine = null;
                yield break;
            }

            float slowMoScale = matchConfig != null ? matchConfig.koSlowMoTimeScale : 0.2f;
            float slowMoDuration = matchConfig != null ? matchConfig.koSlowMoDurationRealtime : 1.05f;
            float totalDelay = matchConfig != null ? matchConfig.roundRestartDelayRealtime : 1.25f;
            int starsToWin = GetCurrentTargetStars();

            Time.timeScale = slowMoScale;
            Time.fixedDeltaTime = _baseFixedDeltaTime * slowMoScale;

            float elapsedRealtime = 0f;
            while (elapsedRealtime < slowMoDuration)
            {
                elapsedRealtime += Time.unscaledDeltaTime;
                yield return null;
            }

            RestoreNormalTimeScale();

            float remaining = Mathf.Max(0f, totalDelay - slowMoDuration);
            float postSlowMo = 0f;
            while (postSlowMo < remaining)
            {
                postSlowMo += Time.unscaledDeltaTime;
                yield return null;
            }

            if (IsMissions)
            {
                if (IsSurvivalMode)
                {
                    HandleMissionOutcome(false);
                }
                else if (P1Stars >= starsToWin || P2Stars >= starsToWin)
                {
                    HandleMissionOutcome(P1Stars >= starsToWin);
                }
                else
                {
                    StartRound();
                }
            }
            else if (IsKingOfTheHill)
            {
                if (winnerIndex == 0)
                {
                    SpawnNextSurvivalWave();
                }
                else
                {
                    State = MatchState.MatchOver;
                    ArcadeAudioManager.Instance?.PlayWinnerFanfare(_isNewKothRecord && CurrentStreak > 0);
                    if (hud != null)
                    {
                        hud.HideRoundBanner();
                        hud.ShowKothGameOverScreen(CurrentStreak, BestKothStreak, _isNewKothRecord && CurrentStreak > 0);
                    }
                }
            }
            else if (P1Stars >= starsToWin || P2Stars >= starsToWin)
            {
                State = MatchState.MatchOver;
                ArcadeAudioManager.Instance?.PlayWinnerFanfare(winnerIndex == 0 || !IsVsAi);
                if (hud != null)
                {
                    hud.HideRoundBanner();
                    hud.ShowWinnerScreen(winnerIndex, P1Stars, P2Stars);
                }
            }
            else
            {
                StartRound();
            }

            _roundTransitionRoutine = null;
        }

        private void HandleMissionOutcome(bool won)
        {
            State = MatchState.MatchOver;
            bool unlockedDozerNow = false;
            MissionDefinition mission = CurrentMission;
            if (won)
            {
                int bit = 1 << Mathf.Clamp(_selectedMissionIndex, 0, 30);
                MissionsCompletedMask |= bit;
                PlayerPrefs.SetInt(MissionsMaskPrefKey, MissionsCompletedMask);

                if (_selectedMissionIndex == MissionCatalog.MissionCount - 1 && !IsDozerUnlocked)
                {
                    IsDozerUnlocked = true;
                    unlockedDozerNow = true;
                    PlayerPrefs.SetInt(DozerUnlockedPrefKey, 1);
                }

                PlayerPrefs.Save();
            }

            ArcadeAudioManager.Instance?.PlayWinnerFanfare(won);
            if (hud != null)
            {
                hud.HideRoundBanner();
                hud.ShowMissionEndScreen(mission, won, unlockedDozerNow);
            }
        }

        private void RestoreNormalTimeScale()
        {
            Time.timeScale = 1f;
            if (_baseFixedDeltaTime > 0f)
            {
                Time.fixedDeltaTime = _baseFixedDeltaTime;
            }
        }
    }
}
