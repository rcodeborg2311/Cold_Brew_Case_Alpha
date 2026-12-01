using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace ColdBrewCase.EditorTools
{
    public static class FourCaseCampaignUpgrade
    {
        private const string Marker = "// CBC-FourCaseCampaign-v1";
        private sealed class Change
        {
            public readonly string Old, New;
            public Change(string oldText, string newText) { Old = oldText; New = newText; }
        }
        private static readonly Dictionary<string, Change[]> Changes = new Dictionary<string, Change[]>
        {
            { "HomeScreen.cs", new Change[] {
                new Change("private static readonly string[] Names = { \"Training\",", "private static readonly string[] Names = { \"Tutorial\","),
                new Change("int completed = 0;\n            for (int i = 0; i < Paths.Length; i++)\n            {\n                bool done = LevelNavigation.IsCompleted(Paths[i]);\n                if (done) completed++;\n                Fill(new Rect(90 + i * 35, 625, 28, 4), done ? Gold : Dim);\n            }\n            Text(new Rect(90, 587, 398, 30), \"CASES CLEARED  \" + completed + \" / \" + Paths.Length, tiny, Muted);", "int completed = LevelNavigation.CompletedCaseCount;\n            // Tutorial is a prerequisite, not a counted case.\n            for (int i = 1; i < Paths.Length; i++)\n            {\n                bool done = LevelNavigation.IsCompleted(Paths[i]);\n                Fill(new Rect(90 + (i - 1) * 35, 625, 28, 4), done ? Gold : Dim);\n            }\n            Text(new Rect(90, 587, 398, 30), \"CASES CLEARED  \" + completed + \" / \" + LevelNavigation.CaseCount, tiny, Muted);\n            Text(new Rect(250, 615, 238, 24), LevelNavigation.IsCompleted(LevelZeroPath) ? \"Tutorial complete\" : \"Tutorial not completed\", right, Muted);"),
                new Change("PageHeader(\"Case files\", \"Complete each case to unlock the next.\");", "PageHeader(\"Case files\", \"Tutorial + four cases. Complete the tutorial, then each case in order.\");"),
                new Change("i == 0 ? \"Untimed training\" : \"Timed mission\"", "i == 0 ? \"Untimed tutorial (not counted)\" : \"Timed case\""),
                new Change("cleared ? \"CLEARED\" : \"AVAILABLE\"", "cleared ? (i == 0 ? \"COMPLETED\" : \"CLEARED\") : \"AVAILABLE\""),
                new Change("available ? \"PLAY\" : \"LOCKED\", available, \"\", available", "available ? (cleared ? \"REPLAY\" : \"PLAY\") : \"LOCKED\", available, \"\", available"),
                new Change("The training level is not timed. Losing any level ends the run.", "The tutorial is untimed and excluded from the four-case total. Losing ends the run."),
            } },
            { "LevelNavigation.cs", new Change[] {
                new Change("public static bool IsLevelZero => SceneManager.GetActiveScene().path == HomeScreen.LevelZeroPath;", "public static bool IsLevelZero => SceneManager.GetActiveScene().path == HomeScreen.LevelZeroPath;\n        public static int CaseCount => Paths.Length - 1;\n        public static int CompletedCaseCount\n        {\n            get\n            {\n                int count = 0;\n                for (int i = 1; i < Paths.Length; i++)\n                    if (IsCompleted(Paths[i])) count++;\n                return count;\n            }\n        }"),
                new Change("allowed ? \"Next Level\" : \"Next Level (Locked)\"", "allowed ? (currentIndex == 0 ? \"Start Case 01\" : \"Next Case\") : (currentIndex == 0 ? \"Case 01 (Locked)\" : \"Next Case (Locked)\")"),
                new Change("\"Select Level\", small", "\"Tutorial / Cases\", small"),
                new Change("\"Level \" + i.ToString(\"00\"), button", "i == 0 ? \"Tutorial\" : \"Case \" + i.ToString(\"00\"), button"),
            } },
            { "CompactCaseHUD.cs", new Change[] {
                new Change("case RoundState.Won: return \"Case cleared\";", "case RoundState.Won: return LevelNavigation.IsLevelZero ? \"Tutorial complete\" : \"Case cleared\";"),
                new Change("\"CASE FILE\", small, Gold", "LevelNavigation.IsLevelZero ? \"TUTORIAL\" : \"CASE FILE\", small, Gold"),
                new Change("\"PRACTICE\", small, Gold", "LevelNavigation.IsLevelZero ? \"TUTORIAL MODE\" : \"PRACTICE\", small, Gold"),
            } },
            { "HUDController.cs", new Change[] {
                new Change("string result = game.State == RoundState.Won ? \"Thief caught!\" :", "string result = game.State == RoundState.Won ? (LevelNavigation.IsLevelZero ? \"Tutorial complete!\" : \"Thief caught!\") :"),
                new Change("offerNext ? \"You got the thief! Move on to the next level.\" : \"You got the thief! Great work, detective.\"", "LevelNavigation.IsLevelZero ? \"Ready for your first case.\" : offerNext ? \"Case cleared! Continue to the next case.\" : LevelNavigation.CompletedCaseCount == LevelNavigation.CaseCount ? \"All four cases cleared!\" : \"Case cleared!\""),
                new Change("string.IsNullOrEmpty(game.nextSceneLabel) ? \"Next level\" : game.nextSceneLabel, button", "LevelNavigation.IsLevelZero ? \"Start Case 01\" : \"Next case\", button"),
            } },
            { "LevelStatsPage.cs", new Change[] {
                new Change("return scene.StartsWith(\"Level\") && int.TryParse(scene.Substring(5), out int n) ? \"Level \" + n : scene;", "return scene == \"Level00\" ? \"Tutorial\" : scene.StartsWith(\"Level\") && int.TryParse(scene.Substring(5), out int n) ? \"Case \" + n.ToString(\"00\") : scene;"),
                new Change("string result = won ? \"Thief caught!\" :", "string result = won ? (LevelNavigation.IsLevelZero ? \"Tutorial complete!\" : \"Thief caught!\") :"),
                new Change("string.IsNullOrEmpty(game.nextSceneLabel) ? \"Next level\" : game.nextSceneLabel, green, background", "LevelNavigation.IsLevelZero ? \"Start Case 01\" : \"Next case\", green, background"),
            } },
            { "PlaytestStatsPage.cs", new Change[] {
                new Change("level.StartsWith(\"Level\") && int.TryParse(level.Substring(5), out int n) ? \"Level \" + n : level;", "level == \"Level00\" ? \"Tutorial\" : level.StartsWith(\"Level\") && int.TryParse(level.Substring(5), out int n) ? \"Case \" + n.ToString(\"00\") : level;"),
            } },
        };

        [MenuItem("Tools/Cold Brew Case/Apply Four Case Campaign")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            { EditorUtility.DisplayDialog("Four-case campaign", "Exit Play Mode and wait for compilation.", "OK"); return; }
            string scripts = Path.Combine(Application.dataPath, "_Game", "Scripts");
            var before = new Dictionary<string, string>();
            var after = new Dictionary<string, string>();
            try
            {
                foreach (var file in Changes)
                {
                    string path = Path.Combine(scripts, file.Key);
                    string source = File.ReadAllText(path);
                    if (source.Contains(Marker)) continue;
                    string updated = source;
                    foreach (Change change in file.Value)
                    {
                        // Preserve unrelated code; allow CRLF and additional blank lines.
                        string pattern = Regex.Escape(change.Old).Replace("\\n", @"\r?\n(?:[ \t]*\r?\n)*");
                        MatchCollection matches = Regex.Matches(updated, pattern);
                        if (matches.Count != 1)
                            throw new InvalidOperationException(file.Key + ": expected one match for " + change.Old.Substring(0, Math.Min(80, change.Old.Length)) + ". No files changed.");
                        Match m = matches[0];
                        updated = updated.Substring(0, m.Index) + change.New + updated.Substring(m.Index + m.Length);
                    }
                    before.Add(path, source);
                    after.Add(path, Marker + "\n" + updated);
                }
            }
            catch (Exception ex) { Debug.LogError(ex.Message); EditorUtility.DisplayDialog("Four-case campaign", ex.Message, "OK"); return; }
            if (after.Count == 0) { EditorUtility.DisplayDialog("Four-case campaign", "Already installed. Saved progress is unchanged.", "OK"); return; }
            if (!EditorUtility.DisplayDialog("Four-case campaign", "Count only Cases 01-04. Keep Tutorial 00, existing unlock rules, and saved wins. Apply presentation updates?", "Apply", "Cancel")) return;
            string backup = Path.Combine(Application.dataPath, "..", "Library", "ColdBrewFourCaseBackups", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            try
            {
                Directory.CreateDirectory(backup);
                foreach (var pair in before) File.Copy(pair.Key, Path.Combine(backup, Path.GetFileName(pair.Key)));
            }
            catch (Exception ex) { Debug.LogError("Backup failed; no files changed: " + ex.Message); return; }
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var pair in after) File.WriteAllText(pair.Key, pair.Value, new UTF8Encoding(false));
                Debug.Log("Four-case campaign installed. Backups: " + backup);
            }
            catch (Exception ex)
            {
                Debug.LogError("Update failed; restoring backups: " + ex.Message);
                foreach (var pair in before)
                    try { File.Copy(Path.Combine(backup, Path.GetFileName(pair.Key)), pair.Key, true); }
                    catch (Exception restore) { Debug.LogError("Restore from " + backup + ": " + restore.Message); }
            }
            finally { AssetDatabase.StopAssetEditing(); AssetDatabase.Refresh(); }
        }

        [MenuItem("Tools/Cold Brew Case/Reset Local Campaign Progress (Editor Test Only)")]
        public static void ResetLocal()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (!EditorUtility.DisplayDialog("Reset local test progress?", "Delete the five campaign completion records in this Unity Editor only. Tutorial 00 will be available and Cases 01-04 will be locked, as for a new player. Leaderboard and analytics data are not deleted. This does not reset WebGL browser saves.", "Reset", "Cancel")) return;
            string[] paths = { HomeScreen.LevelZeroPath, HomeScreen.LevelOnePath, HomeScreen.LevelTwoPath, HomeScreen.LevelThreePath, HomeScreen.LevelFourPath };
            foreach (string path in paths) PlayerPrefs.DeleteKey("ColdBrewCase.Campaign.v2.Best." + path);
            PlayerPrefs.Save();
            Debug.Log("Local campaign progress reset; tutorial available, cases 01-04 locked.");
        }
    }
}
