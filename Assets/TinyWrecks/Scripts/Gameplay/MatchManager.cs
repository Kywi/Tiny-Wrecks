using System.Collections;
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

    /// <summary>
    /// Authoritative game loop controller managing Main Menu selection, 1P vs AI and 2P Local modes,
    /// multi-arena / multi-vehicle round rotation, Sudden Death hazards, instant KO slow-mo, and rematches.
    /// </summary>
    public class MatchManager : MonoBehaviour
    {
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
        [SerializeField] private DynamicArenaCamera arenaCamera;
        [SerializeField] private MatchHudController hud;

        private float _baseFixedDeltaTime;
        private Coroutine _roundTransitionRoutine;
        private ArenaController _activeArenaInstance;

        private bool _vsAi = true;
        private int _p1CarChoice = -1;
        private int _p2CarChoice = -1;
        private int _arenaChoice = -1;
        private int _lastArenaIndex = -1;

        public MatchState State { get; private set; }
        public bool IsVsAi => _vsAi;
        public int P1Stars { get; private set; }
        public int P2Stars { get; private set; }
        public float RoundElapsed { get; private set; }
        public bool IsSuddenDeath { get; private set; }
        public VehicleController ActiveVehicleP1 { get; private set; }
        public VehicleController ActiveVehicleP2 { get; private set; }
        public ArenaController ActiveArena => _activeArenaInstance;
        public int VehicleCatalogCount => vehicleCatalog != null ? vehicleCatalog.Length : 0;
        public int ArenaCatalogCount => arenaPrefabs != null ? arenaPrefabs.Length : 0;

        private void Awake()
        {
            Instance = this;
            _baseFixedDeltaTime = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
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
                    StartMatchFromMenu);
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
        }

        private void OnDestroy()
        {
            RestoreNormalTimeScale();
            if (inputRouter != null)
            {
                inputRouter.OnMenuKeyPressed -= HandleMenuKeyPressed;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void SetGameMode(bool vsAi)
        {
            _vsAi = vsAi;
            RefreshMainMenuUi();
        }

        public void CycleP1Car(int delta)
        {
            _p1CarChoice = CycleChoice(_p1CarChoice, VehicleCatalogCount, delta);
            RefreshMainMenuUi();
        }

        public void CycleP2Car(int delta)
        {
            _p2CarChoice = CycleChoice(_p2CarChoice, VehicleCatalogCount, delta);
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
            ClearActiveVehicles();
            P1Stars = 0;
            P2Stars = 0;
            RoundElapsed = 0f;
            IsSuddenDeath = false;

            int previewArena = _arenaChoice >= 0 ? _arenaChoice : 0;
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
            _lastArenaIndex = -1;

            if (hud != null)
            {
                hud.ShowMainMenu(false);
                hud.HideWinnerScreen();
                hud.UpdateScores(P1Stars, P2Stars, -1);
            }

            StartRound();
        }

        public void Rematch()
        {
            StartMatch();
        }

        public bool TryForceStartRoundForTest(bool vsAi, int arenaIdx, int p1CarIdx, int p2CarIdx)
        {
            _vsAi = vsAi;
            _arenaChoice = arenaIdx;
            _p1CarChoice = p1CarIdx;
            _p2CarChoice = p2CarIdx;
            StartMatch();
            return ActiveArena != null && ActiveVehicleP1 != null && ActiveVehicleP2 != null;
        }

        private void StartRound()
        {
            RestoreNormalTimeScale();
            ClearActiveVehicles();

            RoundElapsed = 0f;
            IsSuddenDeath = false;

            int arenaIdx = _arenaChoice >= 0 ? _arenaChoice : PickRandomArenaAvoidRepeat();
            ArenaController arena = SpawnArenaInstance(arenaIdx);
            _lastArenaIndex = arenaIdx;

            if (arena != null)
            {
                arena.ResetLava();
            }

            if (aiDriver != null)
            {
                aiDriver.ResetState();
            }

            if (inputRouter != null)
            {
                inputRouter.ClearOverrides();
                inputRouter.SoloModeArrowsControlP1 = _vsAi;
            }

            VehicleConfig p1Cfg = ResolveVehicleConfig(_p1CarChoice);
            VehicleConfig p2Cfg = ResolveVehicleConfig(_p2CarChoice);

            ActiveVehicleP1 = SpawnVehicle(0, 1, arena != null ? arena.SpawnPointP1 : null, p1Cfg);
            ActiveVehicleP2 = SpawnVehicle(1, -1, arena != null ? arena.SpawnPointP2 : null, p2Cfg);

            if (arenaCamera != null)
            {
                arenaCamera.SetTargets(
                    ActiveVehicleP1 != null && ActiveVehicleP1.ChassisRb != null ? ActiveVehicleP1.ChassisRb.transform : null,
                    ActiveVehicleP2 != null && ActiveVehicleP2.ChassisRb != null ? ActiveVehicleP2.ChassisRb.transform : null);
            }

            if (hud != null)
            {
                int aiMatchup = (_vsAi && p2Cfg != null) ? p2Cfg.EvaluateMatchupAgainst(p1Cfg) : 0;
                string botTag = aiMatchup > 0 ? "BOT - AGGRO" : (aiMatchup < 0 ? "BOT - TRICKY" : "BOT");

                hud.SetSuddenDeathVisible(false);
                hud.HideRoundBanner();
                hud.ConfigureMatchHud(
                    _vsAi,
                    p1Cfg != null ? p1Cfg.vehicleName : "Buggy",
                    p2Cfg != null ? p2Cfg.vehicleName : "Buggy",
                    arena != null ? arena.ArenaName : "Arena",
                    botTag);
            }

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

        private VehicleConfig ResolveVehicleConfig(int choiceIndex)
        {
            if (vehicleCatalog == null || vehicleCatalog.Length == 0)
            {
                return null;
            }

            if (choiceIndex >= 0 && choiceIndex < vehicleCatalog.Length)
            {
                return vehicleCatalog[choiceIndex];
            }

            return vehicleCatalog[Random.Range(0, vehicleCatalog.Length)];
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

            string p1Label = _p1CarChoice >= 0 && _p1CarChoice < VehicleCatalogCount && vehicleCatalog[_p1CarChoice] != null
                ? vehicleCatalog[_p1CarChoice].vehicleName.ToUpperInvariant()
                : "RANDOM";

            string p2Label = _p2CarChoice >= 0 && _p2CarChoice < VehicleCatalogCount && vehicleCatalog[_p2CarChoice] != null
                ? vehicleCatalog[_p2CarChoice].vehicleName.ToUpperInvariant()
                : "RANDOM";

            string arenaLabel = _arenaChoice >= 0 && _arenaChoice < ArenaCatalogCount && arenaPrefabs[_arenaChoice] != null
                ? arenaPrefabs[_arenaChoice].ArenaName.ToUpperInvariant()
                : "RANDOM";

            hud.UpdateMainMenuState(_vsAi, p1Label, p2Label, arenaLabel);
        }

        private VehicleController SpawnVehicle(int playerIndex, int facing, Transform spawnPoint, VehicleConfig cfg)
        {
            if (vehiclePrefab == null)
            {
                return null;
            }

            Vector3 pos = spawnPoint != null ? spawnPoint.position : new Vector3(facing * -6f, -2f, 0f);
            VehicleController vehicle = Instantiate(vehiclePrefab, pos, Quaternion.identity);
            vehicle.name = playerIndex == 0 ? "Vehicle_P1" : (_vsAi ? "Vehicle_AI" : "Vehicle_P2");
            vehicle.Initialize(playerIndex, facing, cfg);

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
                if (_vsAi && aiDriver != null)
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

            if (State != MatchState.Playing || matchConfig == null)
            {
                return;
            }

            RoundElapsed += Time.deltaTime;
            if (RoundElapsed >= matchConfig.suddenDeathDelaySeconds)
            {
                if (!IsSuddenDeath)
                {
                    IsSuddenDeath = true;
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
            if (winnerIndex == 0)
            {
                P1Stars++;
            }
            else
            {
                P2Stars++;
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
                hud.UpdateScores(P1Stars, P2Stars, winnerIndex);
                hud.ShowRoundBanner(winnerIndex);
            }

            if (_roundTransitionRoutine != null)
            {
                StopCoroutine(_roundTransitionRoutine);
            }

            _roundTransitionRoutine = StartCoroutine(KnockoutSequenceRoutine(winnerIndex));
        }

        private IEnumerator KnockoutSequenceRoutine(int winnerIndex)
        {
            float slowMoScale = matchConfig != null ? matchConfig.koSlowMoTimeScale : 0.2f;
            float slowMoDuration = matchConfig != null ? matchConfig.koSlowMoDurationRealtime : 1.05f;
            float totalDelay = matchConfig != null ? matchConfig.roundRestartDelayRealtime : 1.25f;
            int starsToWin = matchConfig != null ? matchConfig.starsToWin : 5;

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

            if (P1Stars >= starsToWin || P2Stars >= starsToWin)
            {
                State = MatchState.MatchOver;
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
