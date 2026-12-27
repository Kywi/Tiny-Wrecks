using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TinyWrecks.Input
{
    /// <summary>
    /// Normalized per-player driving input state for one frame.
    /// </summary>
    public struct PlayerInputFrame
    {
        public bool Left;
        public bool Right;
        public float Axis;
    }

    /// <summary>
    /// Combines multi-touch HUD buttons with keyboard bindings (A/D for P1, Left/Right arrows for P2 or P1 in solo mode)
    /// using Unity's New Input System, with last-pressed priority when both directions overlap.
    /// </summary>
    public class MatchInputRouter : MonoBehaviour
    {
        [Header("Player 1 Touch Buttons")]
        [SerializeField] private HoldButton p1LeftButton;
        [SerializeField] private HoldButton p1RightButton;

        [Header("Player 2 Touch Buttons")]
        [SerializeField] private HoldButton p2LeftButton;
        [SerializeField] private HoldButton p2RightButton;

        private readonly bool[] _overrideActive = new bool[2];
        private readonly bool[] _overrideLeft = new bool[2];
        private readonly bool[] _overrideRight = new bool[2];

        private readonly bool[] _prevLeft = new bool[2];
        private readonly bool[] _prevRight = new bool[2];
        private readonly float[] _lastAxis = new float[2];

        public bool SoloModeArrowsControlP1 { get; set; } = true;
        public PlayerInputFrame P1Input { get; private set; }
        public PlayerInputFrame P2Input { get; private set; }

        public event Action OnMenuKeyPressed;

        public void SetTouchButtons(HoldButton p1Left, HoldButton p1Right, HoldButton p2Left, HoldButton p2Right)
        {
            p1LeftButton = p1Left;
            p1RightButton = p1Right;
            p2LeftButton = p2Left;
            p2RightButton = p2Right;
        }

        public void SetOverrideInput(int playerIndex, bool left, bool right)
        {
            if (playerIndex < 0 || playerIndex > 1)
            {
                return;
            }

            _overrideActive[playerIndex] = true;
            _overrideLeft[playerIndex] = left;
            _overrideRight[playerIndex] = right;
            PlayerInputFrame frame = new PlayerInputFrame
            {
                Left = left,
                Right = right,
                Axis = ResolveAxis(playerIndex, left, right)
            };
            if (playerIndex == 0)
            {
                P1Input = frame;
            }
            else
            {
                P2Input = frame;
            }
        }

        public void ClearOverrides()
        {
            _overrideActive[0] = false;
            _overrideActive[1] = false;
            _overrideLeft[0] = false;
            _overrideRight[0] = false;
            _overrideLeft[1] = false;
            _overrideRight[1] = false;
            P1Input = default;
            P2Input = default;
            _prevLeft[0] = _prevRight[0] = _prevLeft[1] = _prevRight[1] = false;
            _lastAxis[0] = _lastAxis[1] = 0f;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                OnMenuKeyPressed?.Invoke();
            }

            bool arrowLeft = kb != null && kb.leftArrowKey.isPressed;
            bool arrowRight = kb != null && kb.rightArrowKey.isPressed;

            bool p1Left = (p1LeftButton != null && p1LeftButton.IsPressed) || (kb != null && kb.aKey.isPressed) || (SoloModeArrowsControlP1 && arrowLeft);
            bool p1Right = (p1RightButton != null && p1RightButton.IsPressed) || (kb != null && kb.dKey.isPressed) || (SoloModeArrowsControlP1 && arrowRight);
            if (_overrideActive[0])
            {
                p1Left = _overrideLeft[0];
                p1Right = _overrideRight[0];
            }

            bool p2Left = !SoloModeArrowsControlP1 && ((p2LeftButton != null && p2LeftButton.IsPressed) || arrowLeft);
            bool p2Right = !SoloModeArrowsControlP1 && ((p2RightButton != null && p2RightButton.IsPressed) || arrowRight);
            if (_overrideActive[1])
            {
                p2Left = _overrideLeft[1];
                p2Right = _overrideRight[1];
            }

            float p1Axis = ResolveAxis(0, p1Left, p1Right);
            float p2Axis = ResolveAxis(1, p2Left, p2Right);

            P1Input = new PlayerInputFrame { Left = p1Left, Right = p1Right, Axis = p1Axis };
            P2Input = new PlayerInputFrame { Left = p2Left, Right = p2Right, Axis = p2Axis };

            if (p1LeftButton != null) p1LeftButton.SetVisualActive(p1Left);
            if (p1RightButton != null) p1RightButton.SetVisualActive(p1Right);
            if (p2LeftButton != null) p2LeftButton.SetVisualActive(p2Left);
            if (p2RightButton != null) p2RightButton.SetVisualActive(p2Right);
        }

        private float ResolveAxis(int idx, bool left, bool right)
        {
            if (!left && !right)
            {
                _prevLeft[idx] = false;
                _prevRight[idx] = false;
                _lastAxis[idx] = 0f;
                return 0f;
            }

            if (left && !right)
            {
                _prevLeft[idx] = true;
                _prevRight[idx] = false;
                _lastAxis[idx] = -1f;
                return -1f;
            }

            if (!left && right)
            {
                _prevLeft[idx] = false;
                _prevRight[idx] = true;
                _lastAxis[idx] = 1f;
                return 1f;
            }

            // Both held simultaneously: newly pressed direction wins.
            if (!_prevRight[idx] && _prevLeft[idx])
            {
                _lastAxis[idx] = 1f;
            }
            else if (!_prevLeft[idx] && _prevRight[idx])
            {
                _lastAxis[idx] = -1f;
            }

            _prevLeft[idx] = true;
            _prevRight[idx] = true;
            return _lastAxis[idx];
        }

        public PlayerInputFrame GetInput(int playerIndex)
        {
            return playerIndex == 0 ? P1Input : P2Input;
        }
    }
}
