#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace ColdBrewCase.EditorTools
{
    public static class CompactCaseHUDUpgrade
    {
        private const string RelativePath = "Assets/_Game/Scripts/HUDController.cs";
        private const string Marker = "// ColdBrew Compact HUD v1";
        [MenuItem("Tools/Cold Brew Case/Apply Compact HUD and Time Warnings")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Compact HUD", "Stop Play Mode first.", "OK");
                return;
            }
            string project = Directory.GetParent(Application.dataPath).FullName;
            string file = Path.Combine(project, RelativePath);
            try
            {
                string original = File.ReadAllText(file);
                if (original.Contains(Marker))
                {
                    EditorUtility.DisplayDialog("Compact HUD", "Already installed. No files changed.", "OK");
                    return;
                }
                string source = original.Replace("\r\n", "\n");
                string updated = Patch(source);
                if (!EditorUtility.DisplayDialog("Compact HUD", "Update HUDController.cs only. Keep all scenes and gameplay scripts unchanged? A backup will be saved in Library.", "Apply", "Cancel")) return;
                string backup = Path.Combine(project, "Library", "ColdBrewCompactHUDBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
                Directory.CreateDirectory(backup);
                File.Copy(file, Path.Combine(backup, "HUDController.cs"));
                try { File.WriteAllText(file, updated, new UTF8Encoding(false)); }
                catch { File.Copy(Path.Combine(backup, "HUDController.cs"), file, true); throw; }
                AssetDatabase.Refresh();
                Debug.Log("Compact HUD applied. Backup: " + backup);
                EditorUtility.DisplayDialog("Compact HUD", "Applied. Let Unity compile, then test a timed level. Backup: " + backup, "OK");
            }
            catch (Exception ex)
            {
                Debug.LogError("Compact HUD not applied: " + ex.Message);
                EditorUtility.DisplayDialog("Compact HUD", "Could not safely apply the update. " + ex.Message + "\nNo source changes were written if a patch point did not match.", "OK");
            }
        }
        private static string ReplaceOnce(string source, string pattern, string replacement, string name)
        {
            var regex = new Regex(pattern, RegexOptions.Multiline);
            int count = regex.Matches(source).Count;
            if (count != 1) throw new InvalidOperationException(name + " expected one match, found " + count + ".");
            return regex.Replace(source, match => replacement, 1);
        }
        private static string Patch(string s)
        {
            s = ReplaceOnce(s, @"private\s+void\s+DrawHeader\(\)\s*\{[\s\S]*?\n[ \t]{8}\}\s*(?=private void Caps\()",
                "private void DrawHeader()\n        {\n            compactCaseHud.DrawHeader(this);\n        }\n\n        ", "DrawHeader");
            s = ReplaceOnce(s, @"private\s+void\s+Update\(\)\s*\{", "private readonly CompactCaseHUD compactCaseHud = new CompactCaseHUD();\n\n        private void Update()\n        {\n            compactCaseHud.Observe(this);", "Update");
            // Keep paused/terminal and message-bar click blocking, but remove the obsolete room toast exclusion.
            s = ReplaceOnce(s, @"bool roomNoticeVisible\s*=\s*Clock\.Now\s*<\s*roomEntryUntil[\s\S]*?return point\.y < 96 \|\| roomNoticeVisible \|\|", "return point.y < CompactCaseHUD.Height ||", "HUD click area");
            s = ReplaceOnce(s, @"if\s*\(Clock\.Now < roomEntryUntil\)\s*\{\s*Round\(new Rect\(450, 100, 380, 44\), panel\);\s*GUI\.Label\(new Rect\(450, 100, 380, 44\), roomEntryLabel, roomNotice\);\s*\}", "// Room names already appear in the scene; no duplicate room-entry popup.", "Room toast");
            s = ReplaceOnce(s, @"string hint = Hint\(\);", "string hint = CompactCaseHUD.Friendly(Hint());", "Tutorial hint");
            s = ReplaceOnce(s, @"Fill\(new Rect\(0, 650, 1280, 70\), panel\);\s*GUI\.Label\(new Rect\(30, 660, 1160, 50\), message, label\);", "compactCaseHud.DrawActionMessage(message);", "Bottom action feedback");
            s = ReplaceOnce(s, @"if \(!terminal\) DrawPenalty\(\);", "if (!terminal) DrawPenalty();\n            if (!terminal) compactCaseHud.DrawTimeNotice(this);", "Time warning draw");
            s = ReplaceOnce(s, @"if \(string\.IsNullOrEmpty\(concise\)\) return;", "if (string.IsNullOrEmpty(concise) || concise == \"Hurry\" || text.StartsWith(\"Time running out\")) return;\n            if (text.StartsWith(\"Coffee +1\")) concise = \"+1 Coffee\";\n            else if (text.StartsWith(\"Coffee inventory full\")) concise = \"Coffee inventory full\";", "Duplicate time message");
            s = ReplaceOnce(s, @"popupDetail = UnifiedLevelUI\.Tutorial \? """" : UnifiedLevelUI\.PopupDetail\(detailText\);", "popupDetail = UnifiedLevelUI.Tutorial ? \"\" : UnifiedLevelUI.PopupDetail(detailText);\n            if (!net.unlimitedNets && net.Nets == 1 && !string.IsNullOrEmpty(titleText) && titleText.StartsWith(\"Missed\")) popupDetail = \"Last net\";", "Last net feedback");
            // Keep the existing menu logic; the start overlay now begins at the new header edge.
            s = ReplaceOnce(s, @"Fill\(new Rect\(0, 96, 1280, 624\), new Color\(0f, 0f, 0f, \.38f\)\);", "Fill(new Rect(0, CompactCaseHUD.Height, 1280, 720 - CompactCaseHUD.Height), new Color(0f, 0f, 0f, .38f));", "Start overlay");
            return Marker + "\n" + s;
        }
    }
}
#endif
