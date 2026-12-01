using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColdBrewCase
{
    /// <summary>
    /// One place to control how fast the thief is in each level.
    /// Every level is a bit faster than the one before it.
    /// Index 0 = Level 1 (tutorial, Level00 scene) ... index 4 = Level 5 (Level04 scene).
    /// </summary>
    public static class ThiefSpeedProgression
    {
        /// <summary>Turn the whole system off to go back to the speeds saved in each scene.</summary>
        public static bool Enabled = true;

        // How fast the thief runs in the opening ("Follow the thief") part.
        // The Level03 scene has no opening run (the thief starts hidden), so its value only keeps the order.
        public static readonly float[] OpeningRun = { 7f, 8f, 9f, 10f, 11f };

        // How fast the thief dodges around cover when you are in the same room.
        public static readonly float[] Dodge = { .8f, 1.0f, 1.3f, 1.6f, 1.9f };

        private static readonly string[] Paths =
        {
            HomeScreen.LevelZeroPath, HomeScreen.LevelOnePath, HomeScreen.LevelTwoPath,
            HomeScreen.LevelThreePath, HomeScreen.LevelFourPath
        };

        /// <summary>0..4 for the five levels, or -1 for any other scene.</summary>
        public static int LevelIndex => System.Array.IndexOf(Paths, SceneManager.GetActiveScene().path);

        public static float OpeningSpeed(float fallback) => Pick(OpeningRun, fallback);
        public static float DodgeSpeed(float fallback) => Pick(Dodge, fallback);

        private static float Pick(float[] table, float fallback)
        {
            int level = LevelIndex;
            if (!Enabled || level < 0 || level >= table.Length) return fallback;
            return Mathf.Max(0f, table[level]);
        }
    }
}
