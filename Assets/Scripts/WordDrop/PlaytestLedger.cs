using System;
using System.IO;
using UnityEngine;

namespace WordDrop
{
    /// <summary>
    /// PLAYTEST LEDGER (2026-11-30, Spencer: "keep track of how many moves it takes me to finish each and we can mark the difficulty
    /// by them and then organize them by difficulty ... use them as pieces to design the flow of the levels").
    /// Every level a PERSON finishes or fails in the editor is appended to Playtests/spencer_playtests.csv in the project folder:
    /// when, level number, level name, a short fingerprint of the design (so two versions of one level are told apart), result,
    /// moves used, move budget, continues, seconds. Bot and monkey runs are skipped. Editor only - a build writes nothing.
    /// Summarised by Playtests/summarise.py; the standing table lives in the memory file project_wordrop_level_pieces_ledger.md.
    /// </summary>
    public static class PlaytestLedger
    {
        public static bool ON = true;
        /// <summary>11-30 (Spencer: "i should probably be playing these without any bonus powerups too"): in the EDITOR the win-streak
        /// head start (rocket / bomb dropped in at level start) is OFF by default, so his move counts measure the level itself.
        /// FX Test Menu flips it; saved between sessions. Builds are never affected.</summary>
        public static bool NoStreakBonus
        {
            get => Application.isEditor && PlayerPrefs.GetInt("wd_playtest_nostreak", 1) == 1;
            set { PlayerPrefs.SetInt("wd_playtest_nostreak", value ? 1 : 0); PlayerPrefs.Save(); }
        }
        private static float s_levelStart;
        private static int s_contAtStart;
        public static void LevelStarted() { s_levelStart = Time.realtimeSinceStartup; s_contAtStart = SurvivalManager.Instance != null ? SurvivalManager.Instance.ContinuesInRun : 0; }

        public static void Record(string result, int internalStage, int movesUsed, int budget, int continues)
        {
            try
            {
                if (!ON || !Application.isEditor || RulesEngine.Simulating) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (MonkeyTester.Instance != null && MonkeyTester.Instance.Running) return;   // my visible bot is not Spencer
#endif
                int level = Mathf.Max(1, LevelMapPanel.RunLevel(internalStage));
                var r = LevelRules.For(level);
                string design = $"{r.Shape ?? "rect"}|{r.CrateLayout ?? ""}|{r.Letters ?? ""}|g{r.Gems}i{r.IceCount}d{r.Ducks}c{r.Crates}s{r.Safes}b{r.ShelfBooks}gr{r.Grass}";
                string fp = ((uint)design.GetHashCode()).ToString("x8");
                string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Playtests"); Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "spencer_playtests.csv");
                if (!File.Exists(file)) File.WriteAllText(file, "when,level,name,design,result,moves_used,moves_budget,continues,seconds,streak,streak_bonus\n");
                continues = Mathf.Max(0, continues - s_contAtStart);   // the game counts continues per RUN; a level only owns the ones used on it
                int secs = Mathf.RoundToInt(Time.realtimeSinceStartup - s_levelStart);
                File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss},{level},{(r.Name ?? "").Replace(',', ' ')},{fp},{result},{movesUsed},{budget},{continues},{secs},{WinStreak.Count},{(NoStreakBonus ? "off" : "on")}\n");
                WDLog.Log($"[Ledger] {result}: level {level} '{r.Name}' {movesUsed}/{budget} moves, {continues} continue(s), {secs}s");
            }
            catch (Exception ex) { Debug.LogWarning($"[Ledger] could not write: {ex.Message}"); }
        }
    }
}
