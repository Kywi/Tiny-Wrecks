using UnityEngine;

namespace TinyWrecks.Config
{
    /// <summary>
    /// Tunable round pacing, Sudden Death lava, and knockout slow-motion settings.
    /// </summary>
    [CreateAssetMenu(fileName = "MatchConfig", menuName = "TinyWrecks/Match Config")]
    public class MatchConfig : ScriptableObject
    {
        [Header("Match Rules")]
        [Min(1)]
        public int starsToWin = 5;

        [Header("Sudden Death")]
        [Min(1f)]
        public float suddenDeathDelaySeconds = 15f;

        [Min(0.1f)]
        public float lavaRiseSpeed = 1.45f;

        public float lavaMaxTopY = 5.2f;

        [Header("Knockout Feedback & Pacing")]
        [Range(0.05f, 1f)]
        public float koSlowMoTimeScale = 0.2f;

        [Min(0.1f)]
        public float koSlowMoDurationRealtime = 1.05f;

        [Min(0.1f)]
        public float roundRestartDelayRealtime = 1.25f;
    }
}
