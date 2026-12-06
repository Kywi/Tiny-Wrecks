using UnityEngine;

namespace TinyWrecks.Config
{
    /// <summary>
    /// Single source of truth for the Tiny Wrecks arcade derby color palette.
    /// </summary>
    public static class Palette
    {
        public static readonly Color SkyBg = Hex("#161B2E");
        public static readonly Color ArenaWallBg = Hex("#1F2640");
        public static readonly Color ArenaSurface = Hex("#2E3856");
        public static readonly Color ArenaTrim = Hex("#4F608C");

        public static readonly Color Player1Primary = Hex("#2998FF");
        public static readonly Color Player1Secondary = Hex("#145299");
        public static readonly Color Player2Primary = Hex("#FF3B5C");
        public static readonly Color Player2Secondary = Hex("#9E1930");

        public static readonly Color TireRubber = Hex("#181B24");
        public static readonly Color WheelRim = Hex("#DCE3F0");
        public static readonly Color HelmetWhite = Hex("#F5F7FA");
        public static readonly Color VisorDark = Hex("#1E2436");

        public static readonly Color StarGold = Hex("#FFC82C");
        public static readonly Color StarEmpty = Hex("#323C59");
        public static readonly Color LavaCore = Hex("#FF4D14");
        public static readonly Color LavaCrust = Hex("#FFB01F");

        public static readonly Color SawSteel = Hex("#CFD8E8");
        public static readonly Color SawDanger = Hex("#FF2E4C");
        public static readonly Color AcidCore = Hex("#1EE67A");
        public static readonly Color AcidCrust = Hex("#9EFF4D");
        public static readonly Color UiAccent = Hex("#FFB82E");
        public static readonly Color UiCardInner = Hex("#192038F2");

        public static readonly Color UiPanel = Hex("#101424EB");
        public static readonly Color UiButtonBg = Hex("#232C47CC");
        public static readonly Color UiButtonPressed = Hex("#4A5C8FE6");
        public static readonly Color TextLight = Hex("#F5F7FA");
        public static readonly Color TextMuted = Hex("#9AA6C4");
        public static readonly Color OverlayDim = Hex("#090C18CC");

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.magenta;
        }
    }
}
