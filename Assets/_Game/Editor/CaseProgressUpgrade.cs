using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ColdBrewCase.EditorTools
{
    // A new save namespace starts the released campaign fresh, without deleting
    // any old playtest preferences. The namespace is stable across launches.
    public static class CaseProgressUpgrade
    {
        private const string OldKey = "\"ColdBrewCase.Best.\"";
        private const string NewKey = "\"ColdBrewCase.Campaign.v2.Best.\"";
        private static readonly string[] Files = { "HomeScreen.cs", "LevelNavigation.cs" };

        [MenuItem("Tools/Cold Brew Case/Start Fresh Saved Campaign")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            {
                EditorUtility.DisplayDialog("Campaign progress", "Exit Play Mode and wait for compilation to finish.", "OK");
                return;
            }
            string scripts = Path.Combine(Application.dataPath, "_Game", "Scripts");
            string[] paths = new string[Files.Length];
            string[] before = new string[Files.Length];
            string[] after = new string[Files.Length];
            bool changed = false;
            try
            {
                for (int i = 0; i < Files.Length; i++)
                {
                    paths[i] = Path.Combine(scripts, Files[i]);
                    before[i] = File.ReadAllText(paths[i]);
                    int oldCount = Count(before[i], OldKey);
                    int newCount = Count(before[i], NewKey);
                    if (oldCount + newCount != 1)
                        throw new InvalidOperationException(Files[i] + ": expected one known campaign save key. No files changed.");
                    after[i] = before[i].Replace(OldKey, NewKey);
                    changed |= after[i] != before[i];
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("Campaign upgrade: " + ex.Message);
                EditorUtility.DisplayDialog("Campaign progress", ex.Message, "OK");
                return;
            }
            if (!changed)
            {
                EditorUtility.DisplayDialog("Campaign progress", "Already installed. Existing campaign progress has been kept.", "OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("Start fresh saved campaign",
                "Use a fresh campaign save namespace. Old playtest clears will no longer count. Future clears will be saved and remembered. Old preferences and analytics are not deleted.",
                "Apply", "Cancel")) return;

            string backup = Path.Combine(Application.dataPath, "..", "Library", "ColdBrewCampaignBackups", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            try
            {
                Directory.CreateDirectory(backup);
                for (int i = 0; i < Files.Length; i++)
                    File.Copy(paths[i], Path.Combine(backup, Files[i]));
            }
            catch (Exception ex)
            {
                Debug.LogError("Campaign backup failed; no scripts changed. " + ex.Message);
                return;
            }
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < Files.Length; i++)
                    if (after[i] != before[i]) File.WriteAllText(paths[i], after[i], new UTF8Encoding(false));
                Debug.Log("Campaign progress upgraded. Backups: " + backup);
            }
            catch (Exception ex)
            {
                Debug.LogError("Campaign upgrade failed; attempting to restore backups. " + ex.Message);
                for (int i = 0; i < Files.Length; i++)
                {
                    try { File.Copy(Path.Combine(backup, Files[i]), paths[i], true); }
                    catch (Exception restoreError) { Debug.LogError("Restore " + Files[i] + " manually from " + backup + ": " + restoreError.Message); }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh();
            }
        }

        private static int Count(string source, string value)
        {
            int count = 0, at = 0;
            while ((at = source.IndexOf(value, at, StringComparison.Ordinal)) >= 0)
            {
                count++;
                at += value.Length;
            }
            return count;
        }
    }
}
