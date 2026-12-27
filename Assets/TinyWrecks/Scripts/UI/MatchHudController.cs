using System;
using System.Collections;
using TinyWrecks.Config;
using TinyWrecks.Gameplay;
using TMPro;
using UnityEngine;

namespace TinyWrecks.UI
{
    /// <summary>
    /// Controls the Main Menu overlay, 5-star scoreboard, KOTH streak HUD,
    /// P2/AI HUD switching, Sudden Death alert, KO banner, SFX toggle, and Winner overlay.
    /// </summary>
    public class MatchHudController : MonoBehaviour
    {
        [Header("In-Game HUD")]
        [SerializeField] private GameObject inGameHudRoot;
        [SerializeField] private GameObject p2TouchButtonsRoot;
        [SerializeField] private TMP_Text p2BadgeText;
        [SerializeField] private TMP_Text p1SubHintText;
        [SerializeField] private TMP_Text p2SubHintText;
        [SerializeField] private TMP_Text arenaTitleText;
        [SerializeField] private TMP_Text activeMutatorBadgeText;
        [SerializeField] private UnityEngine.UI.Button inGameMenuButton;
        [SerializeField] private GameObject starsBoardRoot;
        [SerializeField] private GameObject kothStatsRoot;
        [SerializeField] private TMP_Text kothWaveText;
        [SerializeField] private TMP_Text kothStreakText;

        [Header("Score Stars")]
        [SerializeField] private UnityEngine.UI.Image[] p1StarImages;
        [SerializeField] private UnityEngine.UI.Image[] p2StarImages;

        [Header("Banners")]
        [SerializeField] private TMP_Text suddenDeathBanner;
        [SerializeField] private TMP_Text roundBanner;

        [Header("Sudden Death Alarm")]
        [SerializeField] private GameObject suddenDeathCardRoot;
        [SerializeField] private UnityEngine.UI.Image suddenDeathLeftIcon;
        [SerializeField] private UnityEngine.UI.Image suddenDeathRightIcon;
        [SerializeField] private UnityEngine.UI.Image suddenDeathPressureFill;
        [SerializeField] private UnityEngine.UI.Image suddenDeathStripeOverlay;
        [SerializeField] private TMP_Text countdownStampText;

        [Header("AI Difficulty")]
        [SerializeField] private UnityEngine.UI.Button aiDifficultyButton;
        [SerializeField] private UnityEngine.UI.Image aiDifficultyBg;
        [SerializeField] private TMP_Text aiDifficultyLabel;

        [Header("Main Menu")]
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private UnityEngine.UI.Button mode1PButton;
        [SerializeField] private UnityEngine.UI.Button mode2PButton;
        [SerializeField] private UnityEngine.UI.Button modeKothButton;
        [SerializeField] private UnityEngine.UI.Button modeMissionsButton;
        [SerializeField] private UnityEngine.UI.Image mode1PBg;
        [SerializeField] private UnityEngine.UI.Image mode2PBg;
        [SerializeField] private UnityEngine.UI.Image modeKothBg;
        [SerializeField] private UnityEngine.UI.Image modeMissionsBg;
        [SerializeField] private GameObject standardSelectorsRoot;
        [SerializeField] private TMP_Text p1CarValueText;
        [SerializeField] private TMP_Text p2CarLabelText;
        [SerializeField] private TMP_Text p2CarValueText;
        [SerializeField] private TMP_Text arenaValueText;
        [SerializeField] private TMP_Text mutatorValueText;
        [SerializeField] private UnityEngine.UI.Button p1CarPrevBtn;
        [SerializeField] private UnityEngine.UI.Button p1CarNextBtn;
        [SerializeField] private UnityEngine.UI.Button p2CarPrevBtn;
        [SerializeField] private UnityEngine.UI.Button p2CarNextBtn;
        [SerializeField] private UnityEngine.UI.Button arenaPrevBtn;
        [SerializeField] private UnityEngine.UI.Button arenaNextBtn;
        [SerializeField] private UnityEngine.UI.Button mutatorPrevBtn;
        [SerializeField] private UnityEngine.UI.Button mutatorNextBtn;
        [SerializeField] private GameObject missionsPanelRoot;
        [SerializeField] private UnityEngine.UI.Button[] missionSlotButtons;
        [SerializeField] private UnityEngine.UI.Image[] missionSlotBgs;
        [SerializeField] private TMP_Text[] missionSlotLabels;
        [SerializeField] private TMP_Text missionBriefTitleText;
        [SerializeField] private TMP_Text missionBriefDescText;
        [SerializeField] private TMP_Text missionBriefMetaText;
        [SerializeField] private TMP_Text campaignProgressText;
        [SerializeField] private UnityEngine.UI.Button startMatchButton;
        [SerializeField] private UnityEngine.UI.Button sfxToggleButton;
        [SerializeField] private TMP_Text sfxToggleLabel;
        [SerializeField] private UnityEngine.UI.Button bgmToggleButton;
        [SerializeField] private TMP_Text bgmToggleLabel;

        [Header("Car Preview Card")]
        [SerializeField] private GameObject carPreviewRoot;
        [SerializeField] private TMP_Text previewCarTitleText;
        [SerializeField] private TMP_Text previewCarTraitText;
        [SerializeField] private TMP_Text previewRandomQuestionText;
        [SerializeField] private UnityEngine.UI.Image previewBodyPaintImg;
        [SerializeField] private UnityEngine.UI.Image previewBodyDetailImg;
        [SerializeField] private UnityEngine.UI.Image previewRearWheelImg;
        [SerializeField] private UnityEngine.UI.Image previewFrontWheelImg;
        [SerializeField] private UnityEngine.UI.Image statSpeedFill;
        [SerializeField] private UnityEngine.UI.Image statMassFill;
        [SerializeField] private UnityEngine.UI.Image statFlipFill;

        [Header("Pause Overlay")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private UnityEngine.UI.Button pauseResumeButton;
        [SerializeField] private UnityEngine.UI.Button pauseRestartButton;
        [SerializeField] private UnityEngine.UI.Button pauseMainMenuButton;
        [SerializeField] private UnityEngine.UI.Button pauseSfxButton;
        [SerializeField] private TMP_Text pauseSfxLabel;
        [SerializeField] private UnityEngine.UI.Button pauseBgmButton;
        [SerializeField] private TMP_Text pauseBgmLabel;

        [Header("Winner Overlay")]
        [SerializeField] private GameObject winnerPanel;
        [SerializeField] private TMP_Text winnerTitleText;
        [SerializeField] private TMP_Text winnerScoreText;
        [SerializeField] private UnityEngine.UI.Button rematchButton;
        [SerializeField] private UnityEngine.UI.Button nextMissionButton;
        [SerializeField] private UnityEngine.UI.Button winnerMainMenuButton;

        private Action _onRematchClicked;
        private Action _onMainMenuClicked;
        private Action<GameMode> _onModeSelected;
        private Action<int> _onCycleP1Car;
        private Action<int> _onCycleP2Car;
        private Action<int> _onCycleArena;
        private Action<int> _onCycleMutator;
        private Action<int> _onSelectMission;
        private Action _onStartMatchClicked;
        private Action _onSfxToggleClicked;
        private Action _onBgmToggleClicked;
        private Action _onPauseToggleClicked;
        private Action _onResumeClicked;
        private Action _onNextMissionClicked;
        private Action<int> _onCycleAiDifficulty;
        private UnityEngine.Events.UnityAction[] _missionClickCallbacks;
        private Coroutine _starPopRoutine;
        private Coroutine _countdownPopRoutine;
        private bool _alarmIsAcid;
        private bool _alarmActiveRising;
        private int _alarmDigit;
        private GameMode _lastMode;
        private bool _lastIsSurvival;

        private void Awake()
        {
            if (rematchButton != null) rematchButton.onClick.AddListener(HandleRematchClicked);
            if (nextMissionButton != null) nextMissionButton.onClick.AddListener(HandleNextMissionClicked);
            if (winnerMainMenuButton != null) winnerMainMenuButton.onClick.AddListener(HandleMainMenuClicked);
            if (inGameMenuButton != null) inGameMenuButton.onClick.AddListener(HandlePauseToggleClicked);
            if (pauseResumeButton != null) pauseResumeButton.onClick.AddListener(HandleResumeClicked);
            if (pauseRestartButton != null) pauseRestartButton.onClick.AddListener(HandleRematchClicked);
            if (pauseMainMenuButton != null) pauseMainMenuButton.onClick.AddListener(HandleMainMenuClicked);
            if (pauseSfxButton != null) pauseSfxButton.onClick.AddListener(HandleSfxToggle);
            if (pauseBgmButton != null) pauseBgmButton.onClick.AddListener(HandleBgmToggle);
            if (mode1PButton != null) mode1PButton.onClick.AddListener(HandleSelect1P);
            if (mode2PButton != null) mode2PButton.onClick.AddListener(HandleSelect2P);
            if (modeKothButton != null) modeKothButton.onClick.AddListener(HandleSelectKoth);
            if (modeMissionsButton != null) modeMissionsButton.onClick.AddListener(HandleSelectMissions);
            if (p1CarPrevBtn != null) p1CarPrevBtn.onClick.AddListener(HandleP1Prev);
            if (p1CarNextBtn != null) p1CarNextBtn.onClick.AddListener(HandleP1Next);
            if (p2CarPrevBtn != null) p2CarPrevBtn.onClick.AddListener(HandleP2Prev);
            if (p2CarNextBtn != null) p2CarNextBtn.onClick.AddListener(HandleP2Next);
            if (arenaPrevBtn != null) arenaPrevBtn.onClick.AddListener(HandleArenaPrev);
            if (arenaNextBtn != null) arenaNextBtn.onClick.AddListener(HandleArenaNext);
            if (mutatorPrevBtn != null) mutatorPrevBtn.onClick.AddListener(HandleMutatorPrev);
            if (mutatorNextBtn != null) mutatorNextBtn.onClick.AddListener(HandleMutatorNext);
            if (startMatchButton != null) startMatchButton.onClick.AddListener(HandleStartMatch);
            if (sfxToggleButton != null) sfxToggleButton.onClick.AddListener(HandleSfxToggle);
            if (bgmToggleButton != null) bgmToggleButton.onClick.AddListener(HandleBgmToggle);
            if (aiDifficultyButton != null) aiDifficultyButton.onClick.AddListener(HandleCycleAiDifficulty);

            if (missionSlotButtons != null && missionSlotButtons.Length > 0)
            {
                _missionClickCallbacks = new UnityEngine.Events.UnityAction[missionSlotButtons.Length];
                for (int i = 0; i < missionSlotButtons.Length; i++)
                {
                    if (missionSlotButtons[i] == null)
                    {
                        continue;
                    }

                    int capturedIndex = i;
                    _missionClickCallbacks[i] = () => HandleMissionSlotClicked(capturedIndex);
                    missionSlotButtons[i].onClick.AddListener(_missionClickCallbacks[i]);
                }
            }

            SetSuddenDeathVisible(false);
            SetPauseVisible(false);
            HideRoundBanner();
            HideWinnerScreen();
        }

        private void OnDestroy()
        {
            if (rematchButton != null) rematchButton.onClick.RemoveListener(HandleRematchClicked);
            if (nextMissionButton != null) nextMissionButton.onClick.RemoveListener(HandleNextMissionClicked);
            if (winnerMainMenuButton != null) winnerMainMenuButton.onClick.RemoveListener(HandleMainMenuClicked);
            if (inGameMenuButton != null) inGameMenuButton.onClick.RemoveListener(HandlePauseToggleClicked);
            if (pauseResumeButton != null) pauseResumeButton.onClick.RemoveListener(HandleResumeClicked);
            if (pauseRestartButton != null) pauseRestartButton.onClick.RemoveListener(HandleRematchClicked);
            if (pauseMainMenuButton != null) pauseMainMenuButton.onClick.RemoveListener(HandleMainMenuClicked);
            if (pauseSfxButton != null) pauseSfxButton.onClick.RemoveListener(HandleSfxToggle);
            if (pauseBgmButton != null) pauseBgmButton.onClick.RemoveListener(HandleBgmToggle);
            if (mode1PButton != null) mode1PButton.onClick.RemoveListener(HandleSelect1P);
            if (mode2PButton != null) mode2PButton.onClick.RemoveListener(HandleSelect2P);
            if (modeKothButton != null) modeKothButton.onClick.RemoveListener(HandleSelectKoth);
            if (modeMissionsButton != null) modeMissionsButton.onClick.RemoveListener(HandleSelectMissions);
            if (p1CarPrevBtn != null) p1CarPrevBtn.onClick.RemoveListener(HandleP1Prev);
            if (p1CarNextBtn != null) p1CarNextBtn.onClick.RemoveListener(HandleP1Next);
            if (p2CarPrevBtn != null) p2CarPrevBtn.onClick.RemoveListener(HandleP2Prev);
            if (p2CarNextBtn != null) p2CarNextBtn.onClick.RemoveListener(HandleP2Next);
            if (arenaPrevBtn != null) arenaPrevBtn.onClick.RemoveListener(HandleArenaPrev);
            if (arenaNextBtn != null) arenaNextBtn.onClick.RemoveListener(HandleArenaNext);
            if (mutatorPrevBtn != null) mutatorPrevBtn.onClick.RemoveListener(HandleMutatorPrev);
            if (mutatorNextBtn != null) mutatorNextBtn.onClick.RemoveListener(HandleMutatorNext);
            if (startMatchButton != null) startMatchButton.onClick.RemoveListener(HandleStartMatch);
            if (sfxToggleButton != null) sfxToggleButton.onClick.RemoveListener(HandleSfxToggle);
            if (bgmToggleButton != null) bgmToggleButton.onClick.RemoveListener(HandleBgmToggle);
            if (aiDifficultyButton != null) aiDifficultyButton.onClick.RemoveListener(HandleCycleAiDifficulty);

            if (missionSlotButtons != null && _missionClickCallbacks != null)
            {
                for (int i = 0; i < missionSlotButtons.Length && i < _missionClickCallbacks.Length; i++)
                {
                    if (missionSlotButtons[i] != null && _missionClickCallbacks[i] != null)
                    {
                        missionSlotButtons[i].onClick.RemoveListener(_missionClickCallbacks[i]);
                    }
                }
            }
        }

        private void Update()
        {
            bool cardVisible = suddenDeathCardRoot != null
                ? suddenDeathCardRoot.activeSelf
                : (suddenDeathBanner != null && suddenDeathBanner.gameObject.activeSelf);

            if (cardVisible)
            {
                float speed = _alarmActiveRising ? 16f : (_alarmDigit > 0 ? 14f : 7.5f);
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed);
                Color lowCol = _alarmIsAcid ? Palette.AcidCore : (_alarmActiveRising ? Palette.SawDanger : (_alarmDigit > 0 ? Palette.LavaCore : Palette.StarGold));
                Color hiCol = _alarmIsAcid ? Palette.AcidCrust : (_alarmActiveRising ? Palette.LavaCrust : Palette.StarGold);
                Color c = Color.Lerp(lowCol, hiCol, pulse);

                if (suddenDeathBanner != null)
                {
                    suddenDeathBanner.color = c;
                }

                float iconScale = Mathf.Lerp(0.92f, 1.16f, pulse);
                if (suddenDeathLeftIcon != null)
                {
                    suddenDeathLeftIcon.color = c;
                    suddenDeathLeftIcon.rectTransform.localScale = new Vector3(iconScale, iconScale, 1f);
                }

                if (suddenDeathRightIcon != null)
                {
                    suddenDeathRightIcon.color = c;
                    suddenDeathRightIcon.rectTransform.localScale = new Vector3(iconScale, iconScale, 1f);
                }
            }
        }

        public void BindActions(
            Action onRematch,
            Action onMainMenu,
            Action<GameMode> onModeSelected,
            Action<int> onCycleP1Car,
            Action<int> onCycleP2Car,
            Action<int> onCycleArena,
            Action<int> onCycleMutator,
            Action<int> onSelectMission,
            Action onStartMatch,
            Action onSfxToggle,
            Action onBgmToggle,
            Action onPauseToggle,
            Action onResumeMatch,
            Action onNextMission,
            Action<int> onCycleAiDifficulty = null)
        {
            _onRematchClicked = onRematch;
            _onMainMenuClicked = onMainMenu;
            _onModeSelected = onModeSelected;
            _onCycleP1Car = onCycleP1Car;
            _onCycleP2Car = onCycleP2Car;
            _onCycleArena = onCycleArena;
            _onCycleMutator = onCycleMutator;
            _onSelectMission = onSelectMission;
            _onStartMatchClicked = onStartMatch;
            _onSfxToggleClicked = onSfxToggle;
            _onBgmToggleClicked = onBgmToggle;
            _onPauseToggleClicked = onPauseToggle;
            _onResumeClicked = onResumeMatch;
            _onNextMissionClicked = onNextMission;
            _onCycleAiDifficulty = onCycleAiDifficulty;
        }

        public void UpdateAiDifficultyDisplay(GameMode mode, AiDifficulty diff)
        {
            if (aiDifficultyButton == null)
            {
                return;
            }

            bool show = mode != GameMode.Local2P;
            aiDifficultyButton.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            if (aiDifficultyLabel != null)
            {
                aiDifficultyLabel.text = diff switch
                {
                    AiDifficulty.Easy => "AI: ROOKIE",
                    AiDifficulty.Hard => "AI: ACE",
                    _ => "AI: PRO"
                };
            }

            if (aiDifficultyBg != null)
            {
                aiDifficultyBg.color = diff switch
                {
                    AiDifficulty.Easy => new Color(0.18f, 0.54f, 0.32f, 1f),
                    AiDifficulty.Hard => new Color(0.66f, 0.16f, 0.24f, 1f),
                    _ => Palette.UiButtonBg
                };
            }
        }

        public void SetPauseVisible(bool visible)
        {
            if (pausePanel != null)
            {
                pausePanel.SetActive(visible);
            }
        }

        public void UpdateAudioButtons(bool sfxMuted, bool bgmMuted)
        {
            string sfxText = sfxMuted ? "SFX: OFF" : "SFX: ON";
            string bgmText = bgmMuted ? "BGM: OFF" : "BGM: ON";
            if (sfxToggleLabel != null) sfxToggleLabel.text = sfxText;
            if (pauseSfxLabel != null) pauseSfxLabel.text = sfxText;
            if (bgmToggleLabel != null) bgmToggleLabel.text = bgmText;
            if (pauseBgmLabel != null) pauseBgmLabel.text = bgmText;
        }

        public void BindRematchAction(Action onRematch)
        {
            _onRematchClicked = onRematch;
        }

        public void ShowMainMenu(bool show)
        {
            if (mainMenuPanel != null)
            {
                mainMenuPanel.SetActive(show);
            }

            if (inGameHudRoot != null)
            {
                inGameHudRoot.SetActive(!show);
            }
        }

        public void UpdateMainMenuState(
            GameMode mode,
            string p1CarLabel,
            string p2CarLabel,
            string arenaLabel,
            int bestKothStreak,
            bool isMuted,
            RoundMutator chaosMutator = RoundMutator.None,
            int selectedMissionIndex = 0,
            int missionsMask = 0,
            bool isDozerUnlocked = false,
            VehicleConfig p1PreviewConfig = null,
            bool isBgmMuted = false)
        {
            if (mode1PBg != null) mode1PBg.color = mode == GameMode.VsAi ? Palette.Player1Primary : Palette.UiButtonBg;
            if (mode2PBg != null) mode2PBg.color = mode == GameMode.Local2P ? Palette.Player2Primary : Palette.UiButtonBg;
            if (modeKothBg != null) modeKothBg.color = mode == GameMode.KingOfTheHill ? Palette.StarGold : Palette.UiButtonBg;
            if (modeMissionsBg != null) modeMissionsBg.color = mode == GameMode.Missions ? new Color(0.24f, 0.72f, 0.39f, 1f) : Palette.UiButtonBg;

            bool isMissions = mode == GameMode.Missions;
            bool isKoth = mode == GameMode.KingOfTheHill;

            if (standardSelectorsRoot != null) standardSelectorsRoot.SetActive(!isMissions);
            if (missionsPanelRoot != null) missionsPanelRoot.SetActive(isMissions);

            if (p1CarValueText != null) p1CarValueText.text = p1CarLabel;
            if (p2CarLabelText != null)
            {
                p2CarLabelText.text = isKoth ? "BEST STREAK" : (mode == GameMode.VsAi ? "AI CAR" : "P2 CAR");
            }

            if (p2CarValueText != null)
            {
                p2CarValueText.text = isKoth ? $"{bestKothStreak} WINS" : p2CarLabel;
            }

            if (p2CarPrevBtn != null) p2CarPrevBtn.interactable = !isKoth && !isMissions;
            if (p2CarNextBtn != null) p2CarNextBtn.interactable = !isKoth && !isMissions;

            if (arenaValueText != null) arenaValueText.text = arenaLabel;
            if (mutatorValueText != null) mutatorValueText.text = MissionCatalog.GetMutatorLabel(chaosMutator);
            UpdateAudioButtons(isMuted, isBgmMuted);
            UpdateCarPreview(p1PreviewConfig);

            if (isMissions)
            {
                UpdateMissionPanel(selectedMissionIndex, missionsMask, isDozerUnlocked);
            }
        }

        private void UpdateMissionPanel(int selectedMissionIndex, int missionsMask, bool isDozerUnlocked)
        {
            int clearedCount = 0;
            for (int i = 0; i < MissionCatalog.MissionCount; i++)
            {
                bool cleared = (missionsMask & (1 << i)) != 0;
                if (cleared)
                {
                    clearedCount++;
                }

                bool selected = i == selectedMissionIndex;
                if (missionSlotBgs != null && i < missionSlotBgs.Length && missionSlotBgs[i] != null)
                {
                    if (selected)
                    {
                        missionSlotBgs[i].color = i == 11 ? Palette.LavaCore : Palette.StarGold;
                    }
                    else if (cleared)
                    {
                        missionSlotBgs[i].color = new Color(0.17f, 0.52f, 0.30f, 1f);
                    }
                    else
                    {
                        missionSlotBgs[i].color = i == 11 ? new Color(0.32f, 0.14f, 0.16f, 1f) : Palette.UiButtonBg;
                    }
                }

                if (missionSlotLabels != null && i < missionSlotLabels.Length && missionSlotLabels[i] != null)
                {
                    string suffix = i == 11 ? " BOSS" : (cleared ? " OK" : "");
                    missionSlotLabels[i].text = $"M{i + 1}{suffix}";
                }
            }

            MissionDefinition mission = MissionCatalog.GetMission(selectedMissionIndex);
            if (missionBriefTitleText != null)
            {
                missionBriefTitleText.text = $"#{mission.Number} {mission.Title}";
            }

            if (missionBriefDescText != null)
            {
                missionBriefDescText.text = mission.Briefing;
            }

            if (missionBriefMetaText != null)
            {
                string goalStr = mission.ObjectiveType == MissionObjectiveType.SurvivalWaves
                    ? $"{mission.TargetCount} WAVES"
                    : $"{mission.TargetCount} STARS";
                string mutStr = MissionCatalog.GetMutatorLabel(mission.Mutator);
                missionBriefMetaText.text = $"GOAL: {goalStr}   |   CHAOS: {mutStr}";
            }

            if (campaignProgressText != null)
            {
                campaignProgressText.text = isDozerUnlocked
                    ? $"CLEARED {clearedCount}/12  |  DOZER UNLOCKED!"
                    : $"CLEARED {clearedCount}/12  |  BEAT #12 FOR DOZER";
            }
        }

        public void ConfigureMatchHud(
            GameMode mode,
            string p1CarName,
            string p2CarName,
            string arenaName,
            string botMoodLabel = "BOT",
            int targetStars = 5,
            RoundMutator activeMutator = RoundMutator.None,
            bool isSurvival = false,
            string missionTitle = null)
        {
            _lastMode = mode;
            _lastIsSurvival = isSurvival;
            bool isLocal2P = mode == GameMode.Local2P;
            bool vsAi = !isLocal2P;

            if (p2TouchButtonsRoot != null)
            {
                p2TouchButtonsRoot.SetActive(isLocal2P);
            }

            if (starsBoardRoot != null)
            {
                starsBoardRoot.SetActive(!isSurvival);
            }

            if (kothStatsRoot != null)
            {
                kothStatsRoot.SetActive(isSurvival);
            }

            if (p2BadgeText != null)
            {
                p2BadgeText.text = isSurvival ? "WAVE" : (vsAi ? "AI" : "P2");
            }

            if (p1SubHintText != null)
            {
                p1SubHintText.text = vsAi ? $"{p1CarName}  (A/D or ARROWS)" : $"{p1CarName}  (A / D)";
            }

            if (p2SubHintText != null)
            {
                p2SubHintText.text = vsAi ? $"{p2CarName}  ({botMoodLabel})" : $"{p2CarName}  (ARROWS)";
            }

            if (arenaTitleText != null)
            {
                arenaTitleText.text = string.IsNullOrEmpty(missionTitle)
                    ? arenaName.ToUpperInvariant()
                    : $"{missionTitle}  -  {arenaName.ToUpperInvariant()}";
            }

            if (activeMutatorBadgeText != null)
            {
                bool showMutator = activeMutator != RoundMutator.None;
                activeMutatorBadgeText.gameObject.SetActive(showMutator);
                if (showMutator)
                {
                    switch (activeMutator)
                    {
                        case RoundMutator.BlackIce:
                            activeMutatorBadgeText.text = "CHAOS: BLACK ICE  -  SLIPPERY FLOOR!";
                            activeMutatorBadgeText.color = new Color(0.45f, 0.96f, 1f, 1f);
                            break;
                        case RoundMutator.MoonGravity:
                            activeMutatorBadgeText.text = "CHAOS: MOON GRAVITY  -  LOW G!";
                            activeMutatorBadgeText.color = new Color(0.68f, 0.76f, 1f, 1f);
                            break;
                        case RoundMutator.TurboNitro:
                            activeMutatorBadgeText.text = "CHAOS: TURBO NITRO  -  1.5X SPEED!";
                            activeMutatorBadgeText.color = new Color(1f, 0.60f, 0.20f, 1f);
                            break;
                        case RoundMutator.OneWheelDerby:
                            activeMutatorBadgeText.text = "CHAOS: ONE-WHEEL DERBY!";
                            activeMutatorBadgeText.color = Palette.StarGold;
                            break;
                        case RoundMutator.TntAirdrop:
                            activeMutatorBadgeText.text = "CHAOS: TNT AIRDROP  -  WATCH ABOVE!";
                            activeMutatorBadgeText.color = Palette.SawDanger;
                            break;
                        default:
                            activeMutatorBadgeText.text = $"CHAOS: {MissionCatalog.GetMutatorLabel(activeMutator)}";
                            activeMutatorBadgeText.color = Palette.StarGold;
                            break;
                    }
                }
            }

            UpdateStarRowVisibility(p1StarImages, targetStars);
            UpdateStarRowVisibility(p2StarImages, targetStars);
        }

        public void UpdateKothStats(int wave, int streak, int bestOrGoal, bool isMissionSurvival = false, int enemiesAlive = 1)
        {
            if (kothWaveText != null)
            {
                kothWaveText.text = isMissionSurvival
                    ? $"WAVE #{wave} / {bestOrGoal}"
                    : (enemiesAlive > 1 ? $"WAVE #{wave}  ({enemiesAlive} FOES)" : $"WAVE #{wave}");
            }

            if (kothStreakText != null)
            {
                kothStreakText.text = isMissionSurvival
                    ? $"CLEARED: {streak} / {bestOrGoal}"
                    : $"SCORE: {streak}   BEST: {bestOrGoal}";
            }
        }

        public void UpdateScores(int p1Stars, int p2Stars, int justScoredPlayer, int targetStars = 5)
        {
            UpdateStarRowVisibility(p1StarImages, targetStars);
            UpdateStarRowVisibility(p2StarImages, targetStars);
            UpdateStarRow(p1StarImages, p1Stars, justScoredPlayer == 0 ? p1Stars - 1 : -1);
            UpdateStarRow(p2StarImages, p2Stars, justScoredPlayer == 1 ? p2Stars - 1 : -1);
        }

        public void SetSuddenDeathVisible(bool visible)
        {
            if (!visible)
            {
                UpdateSuddenDeathWarning(false, false, false, 0f, 0);
            }
            else
            {
                UpdateSuddenDeathWarning(true, true, _alarmIsAcid, 1f, 0);
            }
        }

        public void UpdateSuddenDeathWarning(bool visible, bool activeRising, bool isAcid, float pressure01, int countdownDigit)
        {
            _alarmIsAcid = isAcid;
            _alarmActiveRising = activeRising;
            _alarmDigit = countdownDigit;

            if (suddenDeathCardRoot != null)
            {
                suddenDeathCardRoot.SetActive(visible);
            }

            if (suddenDeathBanner != null)
            {
                suddenDeathBanner.gameObject.SetActive(visible);
                if (visible)
                {
                    if (activeRising)
                    {
                        suddenDeathBanner.text = isAcid ? "SUDDEN DEATH - ACID RISING!" : "SUDDEN DEATH - LAVA RISING!";
                    }
                    else if (countdownDigit > 0)
                    {
                        suddenDeathBanner.text = isAcid ? $"ACID SURGE IN  {countdownDigit} !" : $"LAVA ERUPTION IN  {countdownDigit} !";
                    }
                    else
                    {
                        suddenDeathBanner.text = isAcid ? "ACID PRESSURE BUILDING..." : "LAVA PRESSURE BUILDING...";
                    }
                }
            }

            if (suddenDeathPressureFill != null)
            {
                suddenDeathPressureFill.fillAmount = Mathf.Clamp01(pressure01);
                Color barColor;
                if (isAcid)
                {
                    barColor = activeRising ? Palette.AcidCrust : Palette.AcidCore;
                }
                else
                {
                    barColor = activeRising
                        ? Palette.SawDanger
                        : (countdownDigit > 0 ? Palette.LavaCrust : Palette.StarGold);
                }

                suddenDeathPressureFill.color = barColor;
            }

            if (!visible && countdownStampText != null)
            {
                if (_countdownPopRoutine != null)
                {
                    StopCoroutine(_countdownPopRoutine);
                    _countdownPopRoutine = null;
                }

                countdownStampText.gameObject.SetActive(false);
            }
        }

        public void TriggerCountdownStampPop(int digit, bool isAcid)
        {
            if (countdownStampText == null)
            {
                return;
            }

            if (_countdownPopRoutine != null)
            {
                StopCoroutine(_countdownPopRoutine);
            }

            countdownStampText.text = digit.ToString();
            Color col = isAcid
                ? Palette.AcidCrust
                : (digit == 1 ? Palette.SawDanger : (digit == 2 ? Palette.LavaCrust : Palette.StarGold));
            countdownStampText.color = col;
            countdownStampText.gameObject.SetActive(true);
            _countdownPopRoutine = StartCoroutine(CountdownStampPopRoutine());
        }

        private IEnumerator CountdownStampPopRoutine()
        {
            const float duration = 0.62f;
            float elapsed = 0f;
            RectTransform rt = countdownStampText.rectTransform;
            Color baseColor = countdownStampText.color;

            while (elapsed < duration && countdownStampText != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                float scale = u < 0.25f
                    ? Mathf.Lerp(1.65f, 1.0f, u / 0.25f)
                    : Mathf.Lerp(1.0f, 0.90f, (u - 0.25f) / 0.75f);
                rt.localScale = new Vector3(scale, scale, 1f);
                float alpha = u < 0.60f ? 1f : Mathf.Lerp(1f, 0f, (u - 0.60f) / 0.40f);
                countdownStampText.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
                yield return null;
            }

            if (countdownStampText != null)
            {
                countdownStampText.rectTransform.localScale = Vector3.one;
                countdownStampText.gameObject.SetActive(false);
            }

            _countdownPopRoutine = null;
        }

        public void ShowRoundBanner(int winnerIndex, int kothStreak = 0)
        {
            if (roundBanner == null)
            {
                return;
            }

            string label;
            if (_lastIsSurvival)
            {
                label = winnerIndex == 0 ? "+1 POINT" : "KO!";
            }
            else
            {
                label = winnerIndex == 0 ? "+1 BLUE" : "+1 RED";
            }

            roundBanner.text = label;
            roundBanner.color = winnerIndex == 0 ? Palette.Player1Primary : Palette.Player2Primary;
            roundBanner.gameObject.SetActive(true);
        }

        public void HideRoundBanner()
        {
            if (roundBanner != null)
            {
                roundBanner.gameObject.SetActive(false);
            }
        }

        public void ShowWinnerScreen(int winnerIndex, int p1Stars, int p2Stars)
        {
            if (winnerPanel != null)
            {
                winnerPanel.SetActive(true);
            }

            if (winnerTitleText != null)
            {
                winnerTitleText.text = winnerIndex == 0 ? "BLUE WINS!" : "RED WINS!";
                winnerTitleText.color = winnerIndex == 0 ? Palette.Player1Primary : Palette.Player2Primary;
            }

            if (winnerScoreText != null)
            {
                winnerScoreText.text = $"{p1Stars}  -  {p2Stars}";
            }

            if (nextMissionButton != null) nextMissionButton.gameObject.SetActive(false);
        }

        public void ShowKothGameOverScreen(int streak, int bestStreak, bool isNewRecord)
        {
            if (winnerPanel != null)
            {
                winnerPanel.SetActive(true);
            }

            if (winnerTitleText != null)
            {
                winnerTitleText.text = isNewRecord ? "NEW BEST!" : "GAME OVER";
                winnerTitleText.color = isNewRecord ? Palette.StarGold : Palette.Player2Primary;
            }

            if (winnerScoreText != null)
            {
                winnerScoreText.text = $"SCORE {streak}  |  BEST {bestStreak}";
            }

            if (nextMissionButton != null) nextMissionButton.gameObject.SetActive(false);
        }

        public void ShowMissionEndScreen(MissionDefinition mission, bool won, bool unlockedDozerNow)
        {
            if (winnerPanel != null)
            {
                winnerPanel.SetActive(true);
            }

            if (winnerTitleText != null)
            {
                winnerTitleText.text = won
                    ? $"MISSION #{mission.Number} CLEAR!"
                    : $"MISSION #{mission.Number} FAIL";
                winnerTitleText.color = won ? Palette.StarGold : Palette.Player2Primary;
            }

            if (winnerScoreText != null)
            {
                winnerScoreText.text = unlockedDozerNow
                    ? "REWARD UNLOCKED: WRECKER DOZER!"
                    : (won ? $"{mission.Title}  -  COMPLETE!" : $"{mission.Title}  -  TRY AGAIN!");
            }

            if (nextMissionButton != null)
            {
                nextMissionButton.gameObject.SetActive(won && mission.Number < MissionCatalog.MissionCount);
            }
        }

        public void HideWinnerScreen()
        {
            if (winnerPanel != null)
            {
                winnerPanel.SetActive(false);
            }
        }

        private void UpdateCarPreview(VehicleConfig cfg)
        {
            if (carPreviewRoot == null)
            {
                return;
            }

            bool hasCar = cfg != null;
            if (previewRandomQuestionText != null) previewRandomQuestionText.gameObject.SetActive(!hasCar);
            if (previewBodyPaintImg != null) previewBodyPaintImg.gameObject.SetActive(hasCar && cfg.bodyPaintSprite != null);
            if (previewBodyDetailImg != null) previewBodyDetailImg.gameObject.SetActive(hasCar && cfg.bodyDetailSprite != null);
            if (previewRearWheelImg != null) previewRearWheelImg.gameObject.SetActive(hasCar && cfg.wheelSprite != null);
            if (previewFrontWheelImg != null) previewFrontWheelImg.gameObject.SetActive(hasCar && cfg.wheelSprite != null);

            if (!hasCar)
            {
                if (previewCarTitleText != null) previewCarTitleText.text = "RANDOM";
                if (previewCarTraitText != null) previewCarTraitText.text = "RANDOM ROLL";
                if (statSpeedFill != null) statSpeedFill.fillAmount = 0.5f;
                if (statMassFill != null) statMassFill.fillAmount = 0.5f;
                if (statFlipFill != null) statFlipFill.fillAmount = 0.5f;
                return;
            }

            if (previewCarTitleText != null) previewCarTitleText.text = cfg.vehicleName.ToUpperInvariant();
            if (previewCarTraitText != null) previewCarTraitText.text = GetVehicleTraitTag(cfg.visualStyle);

            if (previewBodyPaintImg != null)
            {
                previewBodyPaintImg.sprite = cfg.bodyPaintSprite;
                previewBodyPaintImg.color = Palette.Player1Primary;
            }

            if (previewBodyDetailImg != null)
            {
                previewBodyDetailImg.sprite = cfg.bodyDetailSprite;
                previewBodyDetailImg.color = Color.white;
            }

            if (previewRearWheelImg != null) previewRearWheelImg.sprite = cfg.wheelSprite;
            if (previewFrontWheelImg != null) previewFrontWheelImg.sprite = cfg.wheelSprite;

            if (statSpeedFill != null)
            {
                statSpeedFill.fillAmount = Mathf.Clamp01(Mathf.InverseLerp(780f, 1450f, cfg.maxWheelMotorSpeed));
            }

            if (statMassFill != null)
            {
                statMassFill.fillAmount = Mathf.Clamp01(Mathf.InverseLerp(2.4f, 9.5f, cfg.chassisMass));
            }

            if (statFlipFill != null)
            {
                statFlipFill.fillAmount = Mathf.Clamp01(Mathf.InverseLerp(110f, 450f, cfg.maxAngularSpeed));
            }
        }

        private static string GetVehicleTraitTag(VehicleVisualStyle style)
        {
            return style switch
            {
                VehicleVisualStyle.Buggy => "ALL-ROUNDER",
                VehicleVisualStyle.MonsterTruck => "HIGH CLEARANCE",
                VehicleVisualStyle.Formula => "LOW WEDGE",
                VehicleVisualStyle.HeavyTruck => "HEAVY RAM",
                VehicleVisualStyle.StuntBike => "AIR FLIPPER",
                VehicleVisualStyle.Forklift => "FRONT SCOOP",
                VehicleVisualStyle.SchoolBus => "TANK CHASSIS",
                VehicleVisualStyle.ArmoredApc => "ARMOR WEDGE",
                VehicleVisualStyle.Dozer => "DOZER BLADE",
                _ => "BRAWLER"
            };
        }

        private void HandleRematchClicked() { ArcadeAudioManager.Instance?.PlayUiClick(); _onRematchClicked?.Invoke(); }
        private void HandleNextMissionClicked() { ArcadeAudioManager.Instance?.PlayUiClick(); _onNextMissionClicked?.Invoke(); }
        private void HandleMainMenuClicked() { ArcadeAudioManager.Instance?.PlayUiClick(); _onMainMenuClicked?.Invoke(); }
        private void HandlePauseToggleClicked() { ArcadeAudioManager.Instance?.PlayUiClick(); _onPauseToggleClicked?.Invoke(); }
        private void HandleResumeClicked() { ArcadeAudioManager.Instance?.PlayUiClick(); _onResumeClicked?.Invoke(); }
        private void HandleSelect1P() { ArcadeAudioManager.Instance?.PlayUiClick(); _onModeSelected?.Invoke(GameMode.VsAi); }
        private void HandleSelect2P() { ArcadeAudioManager.Instance?.PlayUiClick(); _onModeSelected?.Invoke(GameMode.Local2P); }
        private void HandleSelectKoth() { ArcadeAudioManager.Instance?.PlayUiClick(); _onModeSelected?.Invoke(GameMode.KingOfTheHill); }
        private void HandleSelectMissions() { ArcadeAudioManager.Instance?.PlayUiClick(); _onModeSelected?.Invoke(GameMode.Missions); }
        private void HandleP1Prev() { ArcadeAudioManager.Instance?.PlayUiClick(); _onCycleP1Car?.Invoke(-1); }
        private void HandleP1Next() { ArcadeAudioManager.Instance?.PlayUiClick(); _onCycleP1Car?.Invoke(1); }
        private void HandleP2Prev() { ArcadeAudioManager.Instance?.PlayUiClick(); _onCycleP2Car?.Invoke(-1); }
        private void HandleP2Next() { ArcadeAudioManager.Instance?.PlayUiClick(); _onCycleP2Car?.Invoke(1); }
        private void HandleArenaPrev() { ArcadeAudioManager.Instance?.PlayUiClick(); _onCycleArena?.Invoke(-1); }
        private void HandleArenaNext() { ArcadeAudioManager.Instance?.PlayUiClick(); _onCycleArena?.Invoke(1); }
        private void HandleMutatorPrev() { ArcadeAudioManager.Instance?.PlayUiClick(); _onCycleMutator?.Invoke(-1); }
        private void HandleMutatorNext() { ArcadeAudioManager.Instance?.PlayUiClick(); _onCycleMutator?.Invoke(1); }
        private void HandleMissionSlotClicked(int idx) { ArcadeAudioManager.Instance?.PlayUiClick(); _onSelectMission?.Invoke(idx); }
        private void HandleStartMatch() { ArcadeAudioManager.Instance?.PlayUiClick(); _onStartMatchClicked?.Invoke(); }
        private void HandleSfxToggle() => _onSfxToggleClicked?.Invoke();
        private void HandleBgmToggle() => _onBgmToggleClicked?.Invoke();
        private void HandleCycleAiDifficulty() { ArcadeAudioManager.Instance?.PlayUiClick(); _onCycleAiDifficulty?.Invoke(1); }

        private static void UpdateStarRowVisibility(UnityEngine.UI.Image[] stars, int targetStars)
        {
            if (stars == null)
            {
                return;
            }

            int clamped = Mathf.Clamp(targetStars, 1, stars.Length);
            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] != null)
                {
                    stars[i].gameObject.SetActive(i < clamped);
                }
            }
        }

        private void UpdateStarRow(UnityEngine.UI.Image[] stars, int count, int popIndex)
        {
            if (stars == null)
            {
                return;
            }

            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] == null)
                {
                    continue;
                }

                bool earned = i < count;
                stars[i].color = earned ? Palette.StarGold : Palette.StarEmpty;
                stars[i].rectTransform.localScale = Vector3.one;
            }

            if (popIndex >= 0 && popIndex < stars.Length && stars[popIndex] != null)
            {
                if (_starPopRoutine != null)
                {
                    StopCoroutine(_starPopRoutine);
                }

                _starPopRoutine = StartCoroutine(PopStarRoutine(stars[popIndex].rectTransform));
            }
        }

        private IEnumerator PopStarRoutine(RectTransform target)
        {
            const float duration = 0.22f;
            float t = 0f;
            while (t < duration && target != null)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / duration);
                float scale = u < 0.5f
                    ? Mathf.Lerp(1f, 1.38f, u * 2f)
                    : Mathf.Lerp(1.38f, 1f, (u - 0.5f) * 2f);
                target.localScale = new Vector3(scale, scale, 1f);
                yield return null;
            }

            if (target != null)
            {
                target.localScale = Vector3.one;
            }

            _starPopRoutine = null;
        }
    }
}
