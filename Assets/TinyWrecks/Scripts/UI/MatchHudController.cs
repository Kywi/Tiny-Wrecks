using System;
using System.Collections;
using TinyWrecks.Config;
using TMPro;
using UnityEngine;

namespace TinyWrecks.UI
{
    /// <summary>
    /// Controls the Main Menu overlay, 5-star scoreboard, P2/AI HUD switching,
    /// Sudden Death alert, KO banner, and Winner/Rematch/Menu overlay.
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
        [SerializeField] private UnityEngine.UI.Button inGameMenuButton;

        [Header("Score Stars")]
        [SerializeField] private UnityEngine.UI.Image[] p1StarImages;
        [SerializeField] private UnityEngine.UI.Image[] p2StarImages;

        [Header("Banners")]
        [SerializeField] private TMP_Text suddenDeathBanner;
        [SerializeField] private TMP_Text roundBanner;

        [Header("Main Menu")]
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private UnityEngine.UI.Button mode1PButton;
        [SerializeField] private UnityEngine.UI.Button mode2PButton;
        [SerializeField] private UnityEngine.UI.Image mode1PBg;
        [SerializeField] private UnityEngine.UI.Image mode2PBg;
        [SerializeField] private TMP_Text p1CarValueText;
        [SerializeField] private TMP_Text p2CarLabelText;
        [SerializeField] private TMP_Text p2CarValueText;
        [SerializeField] private TMP_Text arenaValueText;
        [SerializeField] private UnityEngine.UI.Button p1CarPrevBtn;
        [SerializeField] private UnityEngine.UI.Button p1CarNextBtn;
        [SerializeField] private UnityEngine.UI.Button p2CarPrevBtn;
        [SerializeField] private UnityEngine.UI.Button p2CarNextBtn;
        [SerializeField] private UnityEngine.UI.Button arenaPrevBtn;
        [SerializeField] private UnityEngine.UI.Button arenaNextBtn;
        [SerializeField] private UnityEngine.UI.Button startMatchButton;

        [Header("Winner Overlay")]
        [SerializeField] private GameObject winnerPanel;
        [SerializeField] private TMP_Text winnerTitleText;
        [SerializeField] private TMP_Text winnerScoreText;
        [SerializeField] private UnityEngine.UI.Button rematchButton;
        [SerializeField] private UnityEngine.UI.Button winnerMainMenuButton;

        private Action _onRematchClicked;
        private Action _onMainMenuClicked;
        private Action<bool> _onModeSelected;
        private Action<int> _onCycleP1Car;
        private Action<int> _onCycleP2Car;
        private Action<int> _onCycleArena;
        private Action _onStartMatchClicked;
        private Coroutine _starPopRoutine;
        private bool _lastVsAi;

        private void Awake()
        {
            if (rematchButton != null) rematchButton.onClick.AddListener(HandleRematchClicked);
            if (winnerMainMenuButton != null) winnerMainMenuButton.onClick.AddListener(HandleMainMenuClicked);
            if (inGameMenuButton != null) inGameMenuButton.onClick.AddListener(HandleMainMenuClicked);
            if (mode1PButton != null) mode1PButton.onClick.AddListener(HandleSelect1P);
            if (mode2PButton != null) mode2PButton.onClick.AddListener(HandleSelect2P);
            if (p1CarPrevBtn != null) p1CarPrevBtn.onClick.AddListener(HandleP1Prev);
            if (p1CarNextBtn != null) p1CarNextBtn.onClick.AddListener(HandleP1Next);
            if (p2CarPrevBtn != null) p2CarPrevBtn.onClick.AddListener(HandleP2Prev);
            if (p2CarNextBtn != null) p2CarNextBtn.onClick.AddListener(HandleP2Next);
            if (arenaPrevBtn != null) arenaPrevBtn.onClick.AddListener(HandleArenaPrev);
            if (arenaNextBtn != null) arenaNextBtn.onClick.AddListener(HandleArenaNext);
            if (startMatchButton != null) startMatchButton.onClick.AddListener(HandleStartMatch);

            SetSuddenDeathVisible(false);
            HideRoundBanner();
            HideWinnerScreen();
        }

        private void OnDestroy()
        {
            if (rematchButton != null) rematchButton.onClick.RemoveListener(HandleRematchClicked);
            if (winnerMainMenuButton != null) winnerMainMenuButton.onClick.RemoveListener(HandleMainMenuClicked);
            if (inGameMenuButton != null) inGameMenuButton.onClick.RemoveListener(HandleMainMenuClicked);
            if (mode1PButton != null) mode1PButton.onClick.RemoveListener(HandleSelect1P);
            if (mode2PButton != null) mode2PButton.onClick.RemoveListener(HandleSelect2P);
            if (p1CarPrevBtn != null) p1CarPrevBtn.onClick.RemoveListener(HandleP1Prev);
            if (p1CarNextBtn != null) p1CarNextBtn.onClick.RemoveListener(HandleP1Next);
            if (p2CarPrevBtn != null) p2CarPrevBtn.onClick.RemoveListener(HandleP2Prev);
            if (p2CarNextBtn != null) p2CarNextBtn.onClick.RemoveListener(HandleP2Next);
            if (arenaPrevBtn != null) arenaPrevBtn.onClick.RemoveListener(HandleArenaPrev);
            if (arenaNextBtn != null) arenaNextBtn.onClick.RemoveListener(HandleArenaNext);
            if (startMatchButton != null) startMatchButton.onClick.RemoveListener(HandleStartMatch);
        }

        private void Update()
        {
            if (suddenDeathBanner != null && suddenDeathBanner.gameObject.activeSelf)
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 7.5f);
                Color c = Color.Lerp(Palette.LavaCore, Palette.StarGold, pulse);
                suddenDeathBanner.color = c;
            }
        }

        public void BindActions(
            Action onRematch,
            Action onMainMenu,
            Action<bool> onModeSelected,
            Action<int> onCycleP1Car,
            Action<int> onCycleP2Car,
            Action<int> onCycleArena,
            Action onStartMatch)
        {
            _onRematchClicked = onRematch;
            _onMainMenuClicked = onMainMenu;
            _onModeSelected = onModeSelected;
            _onCycleP1Car = onCycleP1Car;
            _onCycleP2Car = onCycleP2Car;
            _onCycleArena = onCycleArena;
            _onStartMatchClicked = onStartMatch;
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

        public void UpdateMainMenuState(bool vsAi, string p1CarLabel, string p2CarLabel, string arenaLabel)
        {
            if (mode1PBg != null)
            {
                mode1PBg.color = vsAi ? Palette.Player1Primary : Palette.UiButtonBg;
            }

            if (mode2PBg != null)
            {
                mode2PBg.color = !vsAi ? Palette.Player2Primary : Palette.UiButtonBg;
            }

            if (p1CarValueText != null) p1CarValueText.text = p1CarLabel;
            if (p2CarLabelText != null) p2CarLabelText.text = vsAi ? "AI CAR" : "P2 CAR";
            if (p2CarValueText != null) p2CarValueText.text = p2CarLabel;
            if (arenaValueText != null) arenaValueText.text = arenaLabel;
        }

        public void ConfigureMatchHud(bool vsAi, string p1CarName, string p2CarName, string arenaName, string botMoodLabel = "BOT")
        {
            _lastVsAi = vsAi;

            if (p2TouchButtonsRoot != null)
            {
                p2TouchButtonsRoot.SetActive(!vsAi);
            }

            if (p2BadgeText != null)
            {
                p2BadgeText.text = vsAi ? "AI" : "P2";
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
                arenaTitleText.text = arenaName.ToUpperInvariant();
            }
        }

        public void UpdateScores(int p1Stars, int p2Stars, int justScoredPlayer)
        {
            UpdateStarRow(p1StarImages, p1Stars, justScoredPlayer == 0 ? p1Stars - 1 : -1);
            UpdateStarRow(p2StarImages, p2Stars, justScoredPlayer == 1 ? p2Stars - 1 : -1);
        }

        public void SetSuddenDeathVisible(bool visible)
        {
            if (suddenDeathBanner != null)
            {
                suddenDeathBanner.gameObject.SetActive(visible);
            }
        }

        public void ShowRoundBanner(int winnerIndex)
        {
            if (roundBanner == null)
            {
                return;
            }

            string label = winnerIndex == 0
                ? "P1 KNOCKOUT! +1"
                : (_lastVsAi ? "AI KNOCKOUT! +1" : "P2 KNOCKOUT! +1");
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
                winnerTitleText.text = winnerIndex == 0
                    ? "PLAYER 1 WINS!"
                    : (_lastVsAi ? "AI BOT WINS!" : "PLAYER 2 WINS!");
                winnerTitleText.color = winnerIndex == 0 ? Palette.Player1Primary : Palette.Player2Primary;
            }

            if (winnerScoreText != null)
            {
                winnerScoreText.text = $"SCORE:  {p1Stars}  -  {p2Stars}";
            }
        }

        public void HideWinnerScreen()
        {
            if (winnerPanel != null)
            {
                winnerPanel.SetActive(false);
            }
        }

        private void HandleRematchClicked() => _onRematchClicked?.Invoke();
        private void HandleMainMenuClicked() => _onMainMenuClicked?.Invoke();
        private void HandleSelect1P() => _onModeSelected?.Invoke(true);
        private void HandleSelect2P() => _onModeSelected?.Invoke(false);
        private void HandleP1Prev() => _onCycleP1Car?.Invoke(-1);
        private void HandleP1Next() => _onCycleP1Car?.Invoke(1);
        private void HandleP2Prev() => _onCycleP2Car?.Invoke(-1);
        private void HandleP2Next() => _onCycleP2Car?.Invoke(1);
        private void HandleArenaPrev() => _onCycleArena?.Invoke(-1);
        private void HandleArenaNext() => _onCycleArena?.Invoke(1);
        private void HandleStartMatch() => _onStartMatchClicked?.Invoke();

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
