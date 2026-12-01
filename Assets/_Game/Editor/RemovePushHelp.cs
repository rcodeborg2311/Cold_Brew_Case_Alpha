using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace ColdBrewCase.EditorTools
{
    public static class RemovePushHelp
    {
        [MenuItem("Tools/Cold Brew Case/Remove Push Instructions")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Remove Push Instructions", "Exit Play Mode first.", "OK");
                return;
            }
            string root = Directory.GetParent(Application.dataPath).FullName;
            string[] files = { "Assets/_Game/Scripts/HomeScreen.cs", "Assets/_Game/Scripts/HUDController.cs" };
            // Match only the complete Space / push help row, not input bindings or gameplay logic.
            var pattern = new Regex(@"^[\t ]*\{\s*""Space""\s*,\s*""Push a guard[^""\r\n]*""\s*\}\s*,[\t ]*\r?\n", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            string[] original = new string[files.Length];
            string[] updated = new string[files.Length];
            int total = 0;
            try
            {
                for (int i = 0; i < files.Length; i++)
                {
                    original[i] = File.ReadAllText(Path.Combine(root, files[i]));
                    int count = pattern.Matches(original[i]).Count;
                    if (count > 1) throw new InvalidOperationException("Multiple push help rows found in " + files[i] + ". No files changed.");
                    updated[i] = pattern.Replace(original[i], "");
                    total += count;
                }
                if (total == 0)
                {
                    EditorUtility.DisplayDialog("Remove Push Instructions", "No matching push help rows found. They may already be removed, or your help text may differ.", "OK");
                    return;
                }
                string backup = Path.Combine(root, "Library", "ColdBrewHelpBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
                Directory.CreateDirectory(backup);
                for (int i = 0; i < files.Length; i++)
                    if (original[i] != updated[i]) File.Copy(Path.Combine(root, files[i]), Path.Combine(backup, Path.GetFileName(files[i])));
                for (int i = 0; i < files.Length; i++)
                    if (original[i] != updated[i]) File.WriteAllText(Path.Combine(root, files[i]), updated[i], new UTF8Encoding(false));
                Debug.Log("Removed " + total + " push instruction row(s). Backups: " + backup);
                EditorUtility.DisplayDialog("Remove Push Instructions", "Removed " + total + " push instruction row(s). Existing gameplay and home design were not changed. Allow Unity to compile, then check both help screens.", "OK");
                AssetDatabase.Refresh();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("Remove Push Instructions", "Could not finish the update. Check the Console and any backups in Library/ColdBrewHelpBackups.", "OK");
            }
        }
    }
}
