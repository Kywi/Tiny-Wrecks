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
        MatchOver = 3,
        Paused = 4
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
        private const string LastModePrefKey = "TW_LastMode";
        private const string LastP1CarPrefKey = "TW_LastP1Car";
        private const string LastP2CarPrefKey = "TW_LastP2Car";
        private const string LastArenaPrefKey = "TW_LastArena";
        private const string LastMutatorPrefKey = "TW_LastMutator";
        private const string LastMissionPrefKey = "TW_LastMission";
        private const string AiDifficultyPrefKey = "TW_AiDifficulty";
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
        [SerializeField] private Sprite airdropMarkerSprite;
        [SerializeField] private Sprite iceCrustSprite;
        [SerializeField] private DynamicArenaCamera arenaCamera;
        [SerializeField] private MatchHudController hud;

        private float _baseFixedDeltaTime;
        private Coroutine _roundTransitionRoutine;
        private Coroutine _hitStopRoutine;
        private float _lastHitStopTime = -10f;
        private int _lastCountdownDigit = -1;
        private bool _forceNormalAiForTest;
        private ArenaController _activeArenaInstance;

        private GameMode _gameMode = GameMode.VsAi;
        private AiDifficulty _aiDifficulty = AiDifficulty.Normal;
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
        private float _pendingAirdropX;
        private bool _airdropWarningActive;
        private GameObject _airdropWarningGo;
        private SpriteRenderer _airdropWarningSr;
        private readonly List<ExplosiveHazard> _runtimeAirdrops = new List<ExplosiveHazard>();
        private readonly List<VehicleController> _activeEnemies = new List<VehicleController>();
        private readonly List<AiDriverController> _kothAiPool = new List<AiDriverController>();
        private readonly Queue<GameObject> _kothDebrisQueue = new Queue<GameObject>();
        private readonly List<VehicleController> _dyingWrecks = new List<VehicleController>();
        private Coroutine _kothBannerRoutine;
        private Coroutine _kothNextWaveRoutine;
        private int _forcedWave1EnemyCount = -1;
        private const int MaxKothDebrisParts = 10;

        private static readonly Color[] KothEnemyColors =
        {
            new Color32(244, 63, 94, 255),  // #F43F5E (standard Player2 red)
            new Color32(249, 115, 22, 255), // #F97316 (orange-red flanker)
            new Color32(225, 29, 72, 255)   // #E11D48 (deep crimson heavy)
        };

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
        public AiDifficulty SelectedAiDifficulty => _aiDifficulty;
        public bool IsHitStopActive { get; private set; }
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
        public IReadOnlyList<VehicleController> ActiveEnemies => _activeEnemies;
        public int ActiveEnemyCount
        {
            get
            {
                int alive = 0;
                for (int i = 0; i < _activeEnemies.Count; i++)
                {
                    if (_activeEnemies[i] != null && !_activeEnemies[i].IsDead)
                    {
                        alive++;
                    }
                }

                return alive;
            }
        }
        public int ActiveKothDebrisCount
        {
            get
            {
                int count = 0;
                foreach (GameObject go in _kothDebrisQueue)
                {
                    if (go != null)
                    {
                        count++;
                    }
                }

                return count;
            }
        }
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
            Application.targetFrameRate = 60;
#if UNITY_ANDROID || UNITY_IOS
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
#endif
            LoadProgressionState();
            LoadMenuPreferences();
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
                    ToggleSfx,
                    ToggleBgm,
                    TogglePause,
                    ResumeMatch,
                    StartNextMission,
                    CycleAiDifficulty);
            }

            if (inputRouter != null)
            {
                inputRouter.OnMenuKeyPressed += HandleMenuKeyPressed;
            }

            ReturnToMainMenu();
        }

        private void OnDisable()
        {
            StopHitStopIfRunning();
            RestoreNormalTimeScale();
            Physics2D.gravity = BaselineGravity;
        }

        private void OnDestroy()
        {
            StopHitStopIfRunning();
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
            SaveMenuPreferences();
            RefreshMainMenuUi();
        }

        public void CycleAiDifficulty(int delta)
        {
            const int count = 3; // Easy, Normal, Hard
            int next = ((int)_aiDifficulty + delta) % count;
            if (next < 0)
            {
                next += count;
            }

            _aiDifficulty = (AiDifficulty)next;
            SaveMenuPreferences();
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
            SyncHudAudioButtons();
        }

        public void ToggleBgm()
        {
            ArcadeAudioManager.Instance?.ToggleBgmMute();
            RefreshMainMenuUi();
            SyncHudAudioButtons();
        }

        public void TogglePause()
        {
            if (State == MatchState.Playing)
            {
                PauseMatch();
            }
            else if (State == MatchState.Paused)
            {
                ResumeMatch();
            }
        }

        public void PauseMatch()
        {
            if (State != MatchState.Playing)
            {
                return;
            }

            StopHitStopIfRunning();
            State = MatchState.Paused;
            Time.timeScale = 0f;
            ActiveVehicleP1?.SetInput(default);
            ActiveVehicleP2?.SetInput(default);
            hud?.SetPauseVisible(true);
            ArcadeAudioManager.Instance?.SetLavaAmbientActive(false);
            SyncHudAudioButtons();
        }

        public void ResumeMatch()
        {
            if (State != MatchState.Paused)
            {
                return;
            }

            RestoreNormalTimeScale();
            State = MatchState.Playing;
            hud?.SetPauseVisible(false);
            if (IsSuddenDeath)
            {
                ArcadeAudioManager.Instance?.SetLavaAmbientActive(true, _activeArenaInstance != null && _activeArenaInstance.IsAcidLiquid);
            }
        }

        public void StartNextMission()
        {
            _selectedMissionIndex = Mathf.Clamp(_selectedMissionIndex + 1, 0, MissionCatalog.MissionCount - 1);
            _gameMode = GameMode.Missions;
            StartMatch();
        }

        private void SyncHudAudioButtons()
        {
            if (hud == null)
            {
                return;
            }

            bool sfxMuted = ArcadeAudioManager.Instance != null && ArcadeAudioManager.Instance.IsMuted;
            bool bgmMuted = ArcadeAudioManager.Instance != null && ArcadeAudioManager.Instance.IsBgmMuted;
            hud.UpdateAudioButtons(sfxMuted, bgmMuted);
        }

        public void CycleP1Car(int delta)
        {
            _p1CarChoice = CycleChoice(_p1CarChoice, UnlockedVehicleCount, delta);
            if (_p1CarChoice >= 0 && _p1CarChoice < VehicleCatalogCount && vehicleCatalog[_p1CarChoice] != null)
            {
                ArcadeAudioManager.Instance?.PlayEnginePreview(vehicleCatalog[_p1CarChoice].visualStyle);
            }

            SaveMenuPreferences();
            RefreshMainMenuUi();
        }

        public void CycleP2Car(int delta)
        {
            _p2CarChoice = CycleChoice(_p2CarChoice, UnlockedVehicleCount, delta);
            if (!IsKingOfTheHill && !IsMissions && _p2CarChoice >= 0 && _p2CarChoice < VehicleCatalogCount && vehicleCatalog[_p2CarChoice] != null)
            {
                ArcadeAudioManager.Instance?.PlayEnginePreview(vehicleCatalog[_p2CarChoice].visualStyle);
            }

            SaveMenuPreferences();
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

            SaveMenuPreferences();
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
            SaveMenuPreferences();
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

            SaveMenuPreferences();
            RefreshMainMenuUi();
        }

        public void StartMatchFromMenu()
        {
            _forceNormalAiForTest = false;
            StartMatch();
        }

        public void ReturnToMainMenu()
        {
            StopHitStopIfRunning();
            _forceNormalAiForTest = false;
            _lastCountdownDigit = -1;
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
                hud.SetPauseVisible(false);
                hud.HideWinnerScreen();
                hud.HideRoundBanner();
                hud.SetSuddenDeathVisible(false);
                hud.ShowMainMenu(true);
            }

            ArcadeAudioManager.Instance?.SetLavaAmbientActive(false);
            ArcadeAudioManager.Instance?.SetBgmTrack(BgmTrack.Menu);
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
                hud.SetPauseVisible(false);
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

        public void TriggerHitStop(float durationRealtime, float shakeIntensity = 0f)
        {
            if (shakeIntensity > 0f)
            {
                TriggerCameraShake(shakeIntensity);
            }

            if (State != MatchState.Playing ||
                _hitStopRoutine != null ||
                durationRealtime <= 0.005f ||
                Time.unscaledTime - _lastHitStopTime < 0.28f)
            {
                return;
            }

            _lastHitStopTime = Time.unscaledTime;
            _hitStopRoutine = StartCoroutine(HitStopRoutine(durationRealtime));
        }

        private IEnumerator HitStopRoutine(float durationRealtime)
        {
            IsHitStopActive = true;
            const float stopScale = 0.05f;
            Time.timeScale = stopScale;
            Time.fixedDeltaTime = _baseFixedDeltaTime * stopScale;

            float elapsed = 0f;
            while (elapsed < durationRealtime && State == MatchState.Playing)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            IsHitStopActive = false;
            _hitStopRoutine = null;
            if (State == MatchState.Playing)
            {
                RestoreNormalTimeScale();
            }
        }

        private void StopHitStopIfRunning()
        {
            if (_hitStopRoutine != null)
            {
                StopCoroutine(_hitStopRoutine);
                _hitStopRoutine = null;
            }

            IsHitStopActive = false;
        }

        public void SetRoundElapsedForTest(float elapsed)
        {
            RoundElapsed = Mathf.Max(0f, elapsed);
        }

        public void GetMenuPrefsSnapshotForTest(
            out GameMode mode, out int p1Car, out int p2Car, out int arena,
            out RoundMutator mutator, out int mission, out AiDifficulty aiDiff)
        {
            mode = _gameMode;
            p1Car = _p1CarChoice;
            p2Car = _p2CarChoice;
            arena = _arenaChoice;
            mutator = _chaosMutator;
            mission = _selectedMissionIndex;
            aiDiff = _aiDifficulty;
        }

        public void RestoreMenuPrefsForTest(
            GameMode mode, int p1Car, int p2Car, int arena,
            RoundMutator mutator, int mission, AiDifficulty aiDiff)
        {
            _gameMode = mode;
            _p1CarChoice = p1Car;
            _p2CarChoice = p2Car;
            _arenaChoice = arena;
            _chaosMutator = mutator;
            _selectedMissionIndex = mission;
            _aiDifficulty = aiDiff;
            SaveMenuPreferences();
            RefreshMainMenuUi();
        }

        public bool TryForceStartRoundForTest(bool vsAi, int arenaIdx, int p1CarIdx, int p2CarIdx)
        {
            _forceNormalAiForTest = true;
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
            _forceNormalAiForTest = true;
            _gameMode = vsAi ? GameMode.VsAi : GameMode.Local2P;
            _arenaChoice = arenaIdx;
            _p1CarChoice = p1CarIdx;
            _p2CarChoice = p2CarIdx;
            _chaosMutator = mutator;
            StartMatch();
            return ActiveArena != null && ActiveVehicleP1 != null && ActiveVehicleP2 != null;
        }

        public bool TryForceStartKothForTest(int arenaIdx, int p1CarIdx, int forcedWave1EnemyCount = -1)
        {
            _forceNormalAiForTest = true;
            _forcedWave1EnemyCount = forcedWave1EnemyCount;
            _gameMode = GameMode.KingOfTheHill;
            _arenaChoice = arenaIdx;
            _p1CarChoice = p1CarIdx;
            _chaosMutator = RoundMutator.None;
            StartMatch();
            _forcedWave1EnemyCount = -1;
            return ActiveArena != null && ActiveVehicleP1 != null && ActiveEnemyCount > 0;
        }

        public bool TryForceStartMissionForTest(int missionZeroBasedIndex)
        {
            _forceNormalAiForTest = true;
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
            StopHitStopIfRunning();
            RestoreNormalTimeScale();
            ResetGlobalMutators();
            ClearRuntimeAirdrops();
            ClearActiveVehicles();

            RoundElapsed = 0f;
            _lastCountdownDigit = -1;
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
                bool bossFloor = IsMissions && CurrentMission.ObjectiveType == MissionObjectiveType.BossDuel && _aiDifficulty == AiDifficulty.Easy;
                aiDriver.Difficulty = _forceNormalAiForTest ? AiDifficulty.Normal : (bossFloor ? AiDifficulty.Normal : _aiDifficulty);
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

            if (IsKingOfTheHill)
            {
                if (resolvedMutator == RoundMutator.OneWheelDerby)
                {
                    ActiveVehicleP1?.ApplyOneWheelMutator();
                }

                if (hud != null)
                {
                    hud.SetSuddenDeathVisible(false);
                    hud.HideRoundBanner();
                    hud.ConfigureMatchHud(
                        _gameMode,
                        p1Cfg != null ? p1Cfg.vehicleName : "Buggy",
                        "WAVE",
                        arena != null ? arena.ArenaName : "Arena",
                        "SWARM",
                        GetCurrentTargetStars(),
                        resolvedMutator,
                        true,
                        null);
                }

                SpawnKothWave(_forcedWave1EnemyCount);
                ArcadeAudioManager.Instance?.SetLavaAmbientActive(false);
                ArcadeAudioManager.Instance?.PlayRoundStart();
                ArcadeAudioManager.Instance?.SetBgmTrack(BgmTrack.Battle, cycleBattleTrack: CurrentWave <= 1);
                State = MatchState.Playing;
                return;
            }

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

            ArcadeAudioManager.Instance?.SetLavaAmbientActive(false);
            ArcadeAudioManager.Instance?.PlayRoundStart();
            bool isBossFight = IsMissions && mission.ObjectiveType == MissionObjectiveType.BossDuel;
            bool isNewMatch = P1Stars == 0 && P2Stars == 0 && CurrentWave <= 1;
            ArcadeAudioManager.Instance?.SetBgmTrack(isBossFight ? BgmTrack.Boss : BgmTrack.Battle, cycleBattleTrack: isNewMatch);
            State = MatchState.Playing;
        }

        private void SpawnNextSurvivalWave()
        {
            StopHitStopIfRunning();
            RestoreNormalTimeScale();
            ClearRuntimeAirdrops();
            DestroyVehicle(ActiveVehicleP2);
            ActiveVehicleP2 = null;

            RoundElapsed = 0f;
            _lastCountdownDigit = -1;
            IsSuddenDeath = false;
            _airdropTimer = 1.4f;
            if (_activeArenaInstance != null)
            {
                _activeArenaInstance.ResetLava();
            }

            if (aiDriver != null)
            {
                aiDriver.ResetState();
                bool bossFloor = IsMissions && CurrentMission.ObjectiveType == MissionObjectiveType.BossDuel && _aiDifficulty == AiDifficulty.Easy;
                aiDriver.Difficulty = _forceNormalAiForTest ? AiDifficulty.Normal : (bossFloor ? AiDifficulty.Normal : _aiDifficulty);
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

            ArcadeAudioManager.Instance?.SetLavaAmbientActive(false);
            ArcadeAudioManager.Instance?.PlayRoundStart();
            bool isBossFight = IsMissions && mission.ObjectiveType == MissionObjectiveType.BossDuel;
            ArcadeAudioManager.Instance?.SetBgmTrack(isBossFight ? BgmTrack.Boss : BgmTrack.Battle);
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

        private void LoadMenuPreferences()
        {
            _gameMode = (GameMode)Mathf.Clamp(PlayerPrefs.GetInt(LastModePrefKey, 0), 0, 3);
            int maxCar = Mathf.Max(0, UnlockedVehicleCount - 1);
            _p1CarChoice = Mathf.Clamp(PlayerPrefs.GetInt(LastP1CarPrefKey, -1), -1, maxCar);
            _p2CarChoice = Mathf.Clamp(PlayerPrefs.GetInt(LastP2CarPrefKey, -1), -1, maxCar);
            int maxArena = Mathf.Max(0, ArenaCatalogCount - 1);
            _arenaChoice = Mathf.Clamp(PlayerPrefs.GetInt(LastArenaPrefKey, -1), -1, maxArena);
            _chaosMutator = (RoundMutator)Mathf.Clamp(PlayerPrefs.GetInt(LastMutatorPrefKey, 0), 0, 6);
            _selectedMissionIndex = Mathf.Clamp(PlayerPrefs.GetInt(LastMissionPrefKey, 0), 0, MissionCatalog.MissionCount - 1);
            _aiDifficulty = (AiDifficulty)Mathf.Clamp(PlayerPrefs.GetInt(AiDifficultyPrefKey, (int)AiDifficulty.Normal), 0, 2);
        }

        private void SaveMenuPreferences()
        {
            PlayerPrefs.SetInt(LastModePrefKey, (int)_gameMode);
            PlayerPrefs.SetInt(LastP1CarPrefKey, _p1CarChoice);
            PlayerPrefs.SetInt(LastP2CarPrefKey, _p2CarChoice);
            PlayerPrefs.SetInt(LastArenaPrefKey, _arenaChoice);
            PlayerPrefs.SetInt(LastMutatorPrefKey, (int)_chaosMutator);
            PlayerPrefs.SetInt(LastMissionPrefKey, _selectedMissionIndex);
            PlayerPrefs.SetInt(AiDifficultyPrefKey, (int)_aiDifficulty);
            PlayerPrefs.Save();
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
            _airdropWarningActive = false;
            if (_airdropWarningGo != null)
            {
                _airdropWarningGo.SetActive(false);
            }

            if (_activeArenaInstance != null)
            {
                _activeArenaInstance.ApplyIceMutator(false);
                _activeArenaInstance.ApplyLunarMutator(false);
            }

            arenaCamera?.SetAtmosphereTint(RoundMutator.None);
            ArenaVfxManager.Instance?.SetIceSurface(false);
            ArenaVfxManager.Instance?.SetSnowActive(false);
            ArenaVfxManager.Instance?.SetNitroActive(false);
            ArenaVfxManager.Instance?.SetLunarActive(false);
            ArenaVfxManager.Instance?.ClearCombatParticles();
        }

        private void ApplyMutatorEnvironment(RoundMutator mutator, ArenaController arena)
        {
            ActiveRoundMutator = mutator;
            _motorMultiplierP1 = 1f;
            _motorMultiplierP2 = 1f;
            _airdropTimer = 0f;
            _airdropWarningActive = false;
            if (_airdropWarningGo != null)
            {
                _airdropWarningGo.SetActive(false);
            }

            Physics2D.gravity = BaselineGravity;

            bool isIce = mutator == RoundMutator.BlackIce;
            bool isLunar = mutator == RoundMutator.MoonGravity;
            bool isNitro = mutator == RoundMutator.TurboNitro;
            if (arena != null)
            {
                arena.ApplyIceMutator(isIce, iceCrustSprite);
                arena.ApplyLunarMutator(isLunar);
            }

            arenaCamera?.SetAtmosphereTint(mutator);
            ArenaVfxManager.Instance?.SetIceSurface(isIce);
            ArenaVfxManager.Instance?.SetSnowActive(isIce);
            ArenaVfxManager.Instance?.SetNitroActive(isNitro);
            ArenaVfxManager.Instance?.SetLunarActive(isLunar);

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
            _airdropWarningActive = false;
            if (_airdropWarningGo != null)
            {
                _airdropWarningGo.SetActive(false);
            }

            for (int i = 0; i < _runtimeAirdrops.Count; i++)
            {
                if (_runtimeAirdrops[i] != null)
                {
                    Destroy(_runtimeAirdrops[i].gameObject);
                }
            }

            _runtimeAirdrops.Clear();
        }

        private void EnsureAirdropWarningObject()
        {
            if (_airdropWarningGo != null || airdropMarkerSprite == null)
            {
                return;
            }

            _airdropWarningGo = new GameObject("TntAirdropWarning");
            _airdropWarningSr = _airdropWarningGo.AddComponent<SpriteRenderer>();
            _airdropWarningSr.sprite = airdropMarkerSprite;
            _airdropWarningSr.sortingOrder = 22;
            _airdropWarningSr.color = Palette.StarGold;
            _airdropWarningGo.SetActive(false);
        }

        private float PickAirdropX()
        {
            float halfWidth = _activeArenaInstance != null ? Mathf.Min(7.2f, _activeArenaInstance.SafePlatformHalfWidth - 1.5f) : 6f;
            return Random.Range(-halfWidth, halfWidth);
        }

        private void SpawnTntAirdrop(float spawnX)
        {
            if (tntCratePrefab == null)
            {
                return;
            }

            ExplosiveHazard crate = Instantiate(tntCratePrefab, new Vector3(spawnX, 6.2f, 0f), Quaternion.identity);
            crate.MarkDynamicAirdrop();
            _runtimeAirdrops.Add(crate);
        }

        public bool IsAirdropWarningVisibleForTest => _airdropWarningGo != null && _airdropWarningGo.activeSelf;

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
            bool bgmMuted = ArcadeAudioManager.Instance != null && ArcadeAudioManager.Instance.IsBgmMuted;
            VehicleConfig p1Preview = (_p1CarChoice >= 0 && _p1CarChoice < UnlockedVehicleCount)
                ? vehicleCatalog[_p1CarChoice]
                : null;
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
                IsDozerUnlocked,
                p1Preview,
                bgmMuted);
            hud.UpdateAiDifficultyDisplay(_gameMode, _aiDifficulty);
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
            if (_kothBannerRoutine != null)
            {
                StopCoroutine(_kothBannerRoutine);
                _kothBannerRoutine = null;
            }

            if (_kothNextWaveRoutine != null)
            {
                StopCoroutine(_kothNextWaveRoutine);
                _kothNextWaveRoutine = null;
            }

            DestroyVehicle(ActiveVehicleP1);
            DestroyVehicle(ActiveVehicleP2);
            ActiveVehicleP1 = null;
            ActiveVehicleP2 = null;

            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                DestroyVehicle(_activeEnemies[i]);
            }

            _activeEnemies.Clear();

            for (int i = 0; i < _dyingWrecks.Count; i++)
            {
                DestroyVehicle(_dyingWrecks[i]);
            }

            _dyingWrecks.Clear();

            while (_kothDebrisQueue.Count > 0)
            {
                GameObject go = _kothDebrisQueue.Dequeue();
                if (go != null)
                {
                    Destroy(go);
                }
            }
        }

        private AiDriverController GetAiDriverForSlot(int slot)
        {
            if (slot <= 0)
            {
                return aiDriver;
            }

            int poolIdx = slot - 1;
            while (_kothAiPool.Count <= poolIdx)
            {
                AiDriverController extra = gameObject.AddComponent<AiDriverController>();
                _kothAiPool.Add(extra);
            }

            return _kothAiPool[poolIdx];
        }

        private static int PickKothWaveEnemyCount(int wave)
        {
            if (wave <= 1)
            {
                return 1;
            }

            float roll = Random.value;
            if (wave == 2)
            {
                return roll < 0.70f ? 2 : 1;
            }

            if (wave <= 4)
            {
                if (roll < 0.20f) return 1;
                if (roll < 0.75f) return 2;
                return 3;
            }

            return roll < 0.55f ? 2 : 3;
        }

        private void SpawnKothWave(int forcedCount = -1)
        {
            if (_activeArenaInstance == null || ActiveVehicleP1 == null)
            {
                return;
            }

            int count = forcedCount > 0 ? Mathf.Clamp(forcedCount, 1, 3) : PickKothWaveEnemyCount(CurrentWave);
            Vector2 p1Pos = ActiveVehicleP1.ChassisPosition;
            float halfSafe = _activeArenaInstance.HasOpenDropEdges
                ? Mathf.Max(4.5f, _activeArenaInstance.SafePlatformHalfWidth - 1.5f)
                : 8.4f;
            float baseSpawnY = _activeArenaInstance.SpawnPointP2 != null ? _activeArenaInstance.SpawnPointP2.position.y : -2.2f;

            List<Vector2> chosenSpawns = new List<Vector2>(count);
            for (int i = 0; i < count; i++)
            {
                float candidateX;
                float candidateY = baseSpawnY;
                bool farRight = p1Pos.x <= 0f;

                if (i == 0)
                {
                    candidateX = farRight ? halfSafe * 0.78f : -halfSafe * 0.78f;
                }
                else if (i == 1)
                {
                    // Place second bot opposite side if safe from P1, otherwise stagger behind first bot with drop-in height
                    float oppositeX = farRight ? -halfSafe * 0.76f : halfSafe * 0.76f;
                    if (Mathf.Abs(oppositeX - p1Pos.x) >= 4.2f)
                    {
                        candidateX = oppositeX;
                    }
                    else
                    {
                        candidateX = farRight ? halfSafe * 0.36f : -halfSafe * 0.36f;
                        candidateY = baseSpawnY + 3.2f;
                    }
                }
                else
                {
                    candidateX = Mathf.Clamp(-p1Pos.x * 0.55f + (farRight ? 1.8f : -1.8f), -halfSafe * 0.8f, halfSafe * 0.8f);
                    candidateY = baseSpawnY + 3.4f;
                }

                // Guarantee separation from P1 and previously chosen wave spawns
                if (Mathf.Abs(candidateX - p1Pos.x) < 4.2f)
                {
                    candidateY = Mathf.Max(candidateY, baseSpawnY + 3.4f);
                }

                for (int j = 0; j < chosenSpawns.Count; j++)
                {
                    if (Mathf.Abs(candidateX - chosenSpawns[j].x) < 2.6f)
                    {
                        candidateY = Mathf.Max(candidateY, chosenSpawns[j].y + 2.4f);
                    }
                }

                chosenSpawns.Add(new Vector2(candidateX, candidateY));
            }

            for (int i = 0; i < count; i++)
            {
                Vector2 sp = chosenSpawns[i];
                int facing = sp.x <= p1Pos.x ? 1 : -1;
                VehicleConfig cfg = ResolveUnlockedVehicleConfig(-1);

                GameObject dummySpawn = new GameObject("_TempKothSpawn");
                dummySpawn.transform.position = new Vector3(sp.x, sp.y, 0f);
                VehicleController enemy = SpawnVehicle(1 + i, facing, dummySpawn.transform, cfg, 1f, _motorMultiplierP2);
                Destroy(dummySpawn);

                if (enemy == null)
                {
                    continue;
                }

                enemy.name = $"Vehicle_KothBot_{i + 1}";
                Color tint = KothEnemyColors[i % KothEnemyColors.Length];
                enemy.ApplyCustomTeamColor(tint);
                if (ActiveRoundMutator == RoundMutator.OneWheelDerby)
                {
                    enemy.ApplyOneWheelMutator();
                }

                AiDriverController botAi = GetAiDriverForSlot(i);
                if (botAi != null)
                {
                    botAi.ResetState();
                    botAi.Difficulty = _forceNormalAiForTest ? AiDifficulty.Normal : _aiDifficulty;
                }

                _activeEnemies.Add(enemy);
            }

            RefreshKothPrimaryEnemyAndCamera();
            if (hud != null)
            {
                hud.UpdateKothStats(CurrentWave, CurrentStreak, BestKothStreak, false, ActiveEnemyCount);
            }
        }

        private void RefreshKothPrimaryEnemyAndCamera()
        {
            VehicleController nearest = null;
            float bestDistSq = float.MaxValue;
            Vector2 p1Pos = ActiveVehicleP1 != null ? ActiveVehicleP1.ChassisPosition : Vector2.zero;
            List<Transform> enemyTransforms = new List<Transform>(_activeEnemies.Count);

            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                VehicleController e = _activeEnemies[i];
                if (e == null || e.IsDead || e.ChassisRb == null)
                {
                    continue;
                }

                enemyTransforms.Add(e.ChassisRb.transform);
                float dSq = (e.ChassisPosition - p1Pos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    nearest = e;
                }
            }

            ActiveVehicleP2 = nearest;
            if (arenaCamera != null)
            {
                Transform p1T = ActiveVehicleP1 != null && ActiveVehicleP1.ChassisRb != null
                    ? ActiveVehicleP1.ChassisRb.transform
                    : null;
                arenaCamera.SetMultiTargets(p1T, enemyTransforms);
            }
        }

        private void EnqueueKothDebris(List<GameObject> newParts)
        {
            if (newParts == null)
            {
                return;
            }

            for (int i = 0; i < newParts.Count; i++)
            {
                if (newParts[i] != null)
                {
                    _kothDebrisQueue.Enqueue(newParts[i]);
                }
            }

            while (_kothDebrisQueue.Count > MaxKothDebrisParts)
            {
                GameObject oldest = _kothDebrisQueue.Dequeue();
                if (oldest != null)
                {
                    Destroy(oldest);
                }
            }
        }

        private IEnumerator CleanupDeadChassisRoutine(VehicleController deadBot, float delaySeconds)
        {
            yield return new WaitForSeconds(delaySeconds);
            _dyingWrecks.Remove(deadBot);
            DestroyVehicle(deadBot);
        }

        private IEnumerator KothBriefBannerRoutine(float duration)
        {
            yield return new WaitForSecondsRealtime(duration);
            if (State == MatchState.Playing && hud != null)
            {
                hud.HideRoundBanner();
            }

            _kothBannerRoutine = null;
        }

        private IEnumerator DelayedKothNextWaveRoutine(float delaySeconds)
        {
            yield return new WaitForSeconds(delaySeconds);
            _kothNextWaveRoutine = null;
            if (State == MatchState.Playing && IsKingOfTheHill && ActiveVehicleP1 != null && !ActiveVehicleP1.IsDead)
            {
                SpawnKothWave();
            }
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

            if (State == MatchState.Playing)
            {
                PauseMatch();
                return;
            }

            if (State == MatchState.Paused)
            {
                ResumeMatch();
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

            if (State == MatchState.Paused)
            {
                ArcadeAudioManager.Instance?.UpdateVehicleEngines(null, null, false);
                return;
            }

            if (inputRouter != null)
            {
                if (ActiveVehicleP1 != null && !ActiveVehicleP1.IsDead && State != MatchState.MatchOver)
                {
                    ActiveVehicleP1.SetInput(inputRouter.P1Input);
                }
            }

            if (IsKingOfTheHill && _activeEnemies.Count > 0)
            {
                VehicleController nearestLive = null;
                float bestDistSq = float.MaxValue;
                Vector2 p1Pos = ActiveVehicleP1 != null ? ActiveVehicleP1.ChassisPosition : Vector2.zero;

                for (int i = 0; i < _activeEnemies.Count; i++)
                {
                    VehicleController enemy = _activeEnemies[i];
                    if (enemy == null || enemy.IsDead)
                    {
                        continue;
                    }

                    Vector2? nearestAlly = null;
                    float allyDistSq = float.MaxValue;
                    for (int j = 0; j < _activeEnemies.Count; j++)
                    {
                        if (i == j) continue;
                        VehicleController other = _activeEnemies[j];
                        if (other == null || other.IsDead) continue;
                        float dSq = (other.ChassisPosition - enemy.ChassisPosition).sqrMagnitude;
                        if (dSq < allyDistSq)
                        {
                            allyDistSq = dSq;
                            nearestAlly = other.ChassisPosition;
                        }
                    }

                    AiDriverController botAi = GetAiDriverForSlot(i);
                    if (botAi != null && State != MatchState.MatchOver)
                    {
                        PlayerInputFrame aiFrame = botAi.ComputeInput(
                            enemy,
                            ActiveVehicleP1,
                            _activeArenaInstance,
                            false,
                            Time.deltaTime,
                            nearestAlly);
                        enemy.SetInput(aiFrame);
                    }

                    float p1DistSq = (enemy.ChassisPosition - p1Pos).sqrMagnitude;
                    if (p1DistSq < bestDistSq)
                    {
                        bestDistSq = p1DistSq;
                        nearestLive = enemy;
                    }
                }

                ActiveVehicleP2 = nearestLive;
            }
            else if (ActiveVehicleP2 != null && !ActiveVehicleP2.IsDead && State != MatchState.MatchOver)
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
                if (_airdropTimer <= 0.85f && !_airdropWarningActive)
                {
                    _airdropWarningActive = true;
                    _pendingAirdropX = PickAirdropX();
                    EnsureAirdropWarningObject();
                    if (_airdropWarningGo != null)
                    {
                        _airdropWarningGo.transform.position = new Vector3(_pendingAirdropX, 4.9f, -0.2f);
                        _airdropWarningGo.SetActive(true);
                    }
                }

                if (_airdropWarningActive && _airdropWarningGo != null && _airdropWarningSr != null)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 22f);
                    _airdropWarningSr.color = Color.Lerp(Palette.SawDanger, Palette.StarGold, pulse);
                    float s = Mathf.Lerp(1.0f, 1.38f, pulse);
                    _airdropWarningGo.transform.localScale = new Vector3(s, s, 1f);
                }

                if (_airdropTimer <= 0f)
                {
                    _airdropWarningActive = false;
                    if (_airdropWarningGo != null)
                    {
                        _airdropWarningGo.SetActive(false);
                    }

                    SpawnTntAirdrop(_pendingAirdropX);
                    _airdropTimer = 4.5f;
                }
            }

            // Sudden Death rising lava is completely disabled in King of the Hill (pure multi-bot wave survival).
            if (IsKingOfTheHill)
            {
                RoundElapsed += Time.deltaTime;
                if (IsSuddenDeath)
                {
                    IsSuddenDeath = false;
                    ArcadeAudioManager.Instance?.SetLavaAmbientActive(false);
                }

                hud?.SetSuddenDeathVisible(false);
                return;
            }

            float suddenDeathDelay = (IsMissions && CurrentMission.SuddenDeathDelayOverride > 0f)
                ? CurrentMission.SuddenDeathDelayOverride
                : matchConfig.suddenDeathDelaySeconds;

            RoundElapsed += Time.deltaTime;
            bool isAcid = _activeArenaInstance != null && _activeArenaInstance.IsAcidLiquid;
            if (RoundElapsed >= suddenDeathDelay)
            {
                if (!IsSuddenDeath)
                {
                    IsSuddenDeath = true;
                    _lastCountdownDigit = 0;
                    _activeArenaInstance?.SetSuddenDeathPreWarning(0f);
                    ArcadeAudioManager.Instance?.PlaySuddenDeathAlert();
                    ArcadeAudioManager.Instance?.SetLavaAmbientActive(true, isAcid);
                    if (hud != null)
                    {
                        hud.UpdateSuddenDeathWarning(true, true, isAcid, 1f, 0);
                    }
                }

                if (_activeArenaInstance != null)
                {
                    _activeArenaInstance.AdvanceLava(matchConfig.lavaRiseSpeed, matchConfig.lavaMaxTopY, Time.deltaTime);
                }
            }
            else
            {
                float remaining = suddenDeathDelay - RoundElapsed;
                if (remaining <= 5.0f)
                {
                    float pressure01 = Mathf.Clamp01((5.0f - remaining) / 5.0f);
                    _activeArenaInstance?.SetSuddenDeathPreWarning(
                        remaining <= 3.2f ? Mathf.Clamp01((3.2f - remaining) / 3.2f) : 0.15f);
                    int digit = remaining <= 3.0f ? Mathf.CeilToInt(remaining) : 0;
                    hud?.UpdateSuddenDeathWarning(true, false, isAcid, pressure01, digit);

                    if (digit >= 1 && digit != _lastCountdownDigit)
                    {
                        _lastCountdownDigit = digit;
                        ArcadeAudioManager.Instance?.PlayCountdownBeep(digit);
                        TriggerCameraShake(digit == 1 ? 0.14f : (digit == 2 ? 0.09f : 0.06f));
                        hud?.TriggerCountdownStampPop(digit, isAcid);
                    }
                }
                else
                {
                    _activeArenaInstance?.SetSuddenDeathPreWarning(0f);
                    hud?.UpdateSuddenDeathWarning(false, false, false, 0f, 0);
                }
            }
        }

        private void HandleHeadKnockedOut(VehicleController victim, Vector2 impactPoint)
        {
            if (State != MatchState.Playing || victim == null)
            {
                return;
            }

            // Continuous non-blocking bot elimination in King of the Hill:
            // P1 never respawns, dead bots leave interactive loose rubber wheels on the arena!
            if (IsKingOfTheHill && victim.PlayerIndex != 0)
            {
                CurrentStreak++;
                if (CurrentStreak > BestKothStreak)
                {
                    BestKothStreak = CurrentStreak;
                    _isNewKothRecord = true;
                    PlayerPrefs.SetInt(BestStreakPrefKey, BestKothStreak);
                    PlayerPrefs.Save();
                }

                KnockoutCause kothCause = victim.DriverHead != null ? victim.DriverHead.LastKnockoutCause : KnockoutCause.Impact;
                victim.ExplodeAndWreck(impactPoint, kothCause);
                List<GameObject> looseWheels = victim.ExtractInteractiveWheelDebris();
                EnqueueKothDebris(looseWheels);

                if (explosionPool != null)
                {
                    if (kothCause == KnockoutCause.Explosive)
                    {
                        explosionPool.PlayExplosion(victim.ChassisPosition);
                        explosionPool.PlayImpactKnockout(impactPoint, victim.ChassisPosition, includeWreckDebris: false);
                    }
                    else
                    {
                        explosionPool.PlayImpactKnockout(impactPoint, victim.ChassisPosition, includeWreckDebris: kothCause != KnockoutCause.Liquid);
                    }
                }

                arenaCamera?.TriggerShake(0.30f);

                _activeEnemies.Remove(victim);
                _dyingWrecks.Add(victim);
                StartCoroutine(CleanupDeadChassisRoutine(victim, 1.35f));

                if (hud != null)
                {
                    hud.ShowRoundBanner(0, CurrentStreak);
                    if (_kothBannerRoutine != null) StopCoroutine(_kothBannerRoutine);
                    _kothBannerRoutine = StartCoroutine(KothBriefBannerRoutine(0.75f));
                }

                int remainingEnemies = ActiveEnemyCount;
                if (remainingEnemies == 0)
                {
                    CurrentWave++;
                    if (_kothNextWaveRoutine != null) StopCoroutine(_kothNextWaveRoutine);
                    _kothNextWaveRoutine = StartCoroutine(DelayedKothNextWaveRoutine(0.75f));
                }

                RefreshKothPrimaryEnemyAndCamera();
                hud?.UpdateKothStats(CurrentWave, CurrentStreak, BestKothStreak, false, remainingEnemies);
                return;
            }

            StopHitStopIfRunning();
            ArcadeAudioManager.Instance?.SetLavaAmbientActive(false);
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
                    _lastCountdownDigit = -1;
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

            KnockoutCause cause = victim.DriverHead != null ? victim.DriverHead.LastKnockoutCause : KnockoutCause.Impact;
            victim.ExplodeAndWreck(impactPoint, cause);

            if (explosionPool != null)
            {
                if (cause == KnockoutCause.Explosive)
                {
                    explosionPool.PlayExplosion(victim.ChassisPosition);
                    explosionPool.PlayImpactKnockout(impactPoint, victim.ChassisPosition, includeWreckDebris: false);
                }
                else if (cause == KnockoutCause.Liquid)
                {
                    explosionPool.PlayImpactKnockout(impactPoint, victim.ChassisPosition, includeWreckDebris: false);
                }
                else
                {
                    explosionPool.PlayImpactKnockout(impactPoint, victim.ChassisPosition, includeWreckDebris: true);
                }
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
