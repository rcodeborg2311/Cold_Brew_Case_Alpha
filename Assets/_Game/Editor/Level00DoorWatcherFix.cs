#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ColdBrewCase.EditorTools
{
    // Local source-only patch for the current main branch. Does not regenerate any scene.
    public static class Level00DoorWatcherFix
    {
        private const string Marker = "// CBC-L00-DOOR-FIX-v1";
        private const string Menu = "Tools/Cold Brew Case/Fix Level 00 Door Watcher and Lines";
        private static string Scripts => Path.Combine(Application.dataPath, "_Game", "Scripts");

        [MenuItem(Menu)]
        private static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            {
                EditorUtility.DisplayDialog("Level 00 fix", "Stop Play Mode and wait for compilation first.", "OK");
                return;
            }
            var originals = new Dictionary<string, string>();
            var updates = new Dictionary<string, string>();
            string backup = null;
            try
            {
                Prepare("RoomManager.cs", PatchRooms, originals, updates);
                Prepare("HeatSightController.cs", PatchHeat, originals, updates);
                Prepare("PlayerInputRouter.cs", PatchInput, originals, updates);
                Prepare("LevelZeroTutorial.cs", PatchTutorial, originals, updates);
                Prepare("GuardController.cs", PatchGuard, originals, updates);
                Prepare("AimReticle.cs", PatchReticle, originals, updates);
                Prepare("Level00Presentation.cs", PatchPresentation, originals, updates);
                if (updates.Count == 0)
                {
                    EditorUtility.DisplayDialog("Level 00 fix", "Already applied. No files changed.", "OK");
                    return;
                }
                if (!EditorUtility.DisplayDialog("Level 00 fix",
                    "Patch " + updates.Count + " existing scripts? Backups will be created. No scenes or assets are regenerated.",
                    "Apply", "Cancel")) return;

                backup = Path.Combine(Directory.GetParent(Application.dataPath).FullName,
                    "Library", "ColdBrewBackups", "Level00DoorFix-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
                Directory.CreateDirectory(backup);
                foreach (var item in updates) File.WriteAllText(Path.Combine(backup, item.Key), originals[item.Key], new UTF8Encoding(false));
                var written = new List<string>();
                AssetDatabase.StartAssetEditing();
                try
                {
                    foreach (var item in updates)
                    {
                        written.Add(item.Key);
                        File.WriteAllText(Path.Combine(Scripts, item.Key), item.Value, new UTF8Encoding(false));
                    }
                }
                catch
                {
                    foreach (string name in written) File.WriteAllText(Path.Combine(Scripts, name), originals[name], new UTF8Encoding(false));
                    throw;
                }
                finally { AssetDatabase.StopAssetEditing(); }
                Debug.Log("Level 00 door watcher and line fix applied. Backups: " + backup);
                AssetDatabase.Refresh();
                EditorUtility.DisplayDialog("Level 00 fix", "Applied. Wait for compilation, then restart Level 00.\n\nBackups: " + backup, "OK");
            }
            catch (Exception ex)
            {
                Debug.LogError("Level 00 fix stopped: " + ex.Message + (backup == null ? "" : "\nBackups: " + backup));
                EditorUtility.DisplayDialog("Level 00 fix stopped", ex.Message + "\nSee Console for details.", "OK");
            }
        }

        private static void Prepare(string name, Func<string, string> patch,
            Dictionary<string, string> originals, Dictionary<string, string> updates)
        {
            string path = Path.Combine(Scripts, name);
            string raw = File.ReadAllText(path);
            if (raw.Contains(Marker)) return;
            string source = raw.Replace("\r\n", "\n");
            string result;
            try { result = patch(source); }
            catch (Exception ex) { throw new InvalidOperationException(name + ": " + ex.Message + " No source changes have been written."); }
            if (result == source) throw new InvalidOperationException(name + ": expected a source change.");
            if (raw.Contains("\r\n")) result = result.Replace("\n", "\r\n");
            originals.Add(name, raw);
            updates.Add(name, result);
        }

        private static string Once(string s, string oldText, string newText)
        {
            int i = s.IndexOf(oldText, StringComparison.Ordinal);
            if (i < 0 || s.IndexOf(oldText, i + oldText.Length, StringComparison.Ordinal) >= 0)
                throw new InvalidOperationException("Source does not match the inspected main branch: " + oldText.Split('\n')[0].Trim());
            return s.Substring(0, i) + newText + s.Substring(i + oldText.Length);
        }

        private static string PatchRooms(string s)
        {
            return Once(s, "        private void RefreshLook()\n        {\n            if (input == null) return;", @"        // CBC-L00-DOOR-FIX-v1
        // The Street has just one exit. During the forced coffee lesson, the mouse
        // may be over the tutorial UI, so it must not determine the doorway target.
        public bool SelectTutorialCorridor()
        {
            if (!LevelNavigation.IsLevelZero || Current != RoomId.TrainingStart) return false;
            RoomZone current = Get(Current);
            if (current == null || current.neighbors == null) return false;
            foreach (RoomZone neighbor in current.neighbors)
            {
                if (neighbor == null || neighbor.id != RoomId.Corridor) continue;
                LookingAt = neighbor.id;
                return true;
            }
            return false;
        }

        private void RefreshLook()
        {
            // Hold this one tutorial target while scanning the Street. Normal mouse
            // selection resumes in the corridor and in every other level.
            if (heat != null && heat.Active && SelectTutorialCorridor()) return;
            if (input == null) return;");
        }

        private static string PatchHeat(string s)
        {
            return Once(s,
                "            CoffeeDrunk?.Invoke(rooms.Current, inventory.Count);",
                "            " + Marker + "\n            // Select before notifying the door watcher, not one frame later.\n            rooms.SelectTutorialCorridor();\n            CoffeeDrunk?.Invoke(rooms.Current, inventory.Count);");
        }

        private static string PatchInput(string s)
        {
            return Once(s,
                "        private void OnCoffee(InputAction.CallbackContext context) => heat.PressCoffee();",
                @"        // CBC-L00-DOOR-FIX-v1
        private void OnCoffee(InputAction.CallbackContext context)
        {
            // One input event closes the forced F prompt and consumes one cup.
            // Other pauses, other levels, and the ordinary F toggle are unchanged.
            if (LevelNavigation.IsLevelZero && game.ShowingTip && game.TipTitle == ""Scan"")
                game.CloseTip();
            heat.PressCoffee();
        }");
        }

        private static string PatchTutorial(string s)
        {
            s = Once(s, @"            // The doorway pause ends only with F, which drinks the coffee right away.
            if (game.TipTitle == ""Scan"" && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                game.CloseTip();
                heat.PressCoffee();
                return;
            }", @"            // CBC-L00-DOOR-FIX-v1
            // PlayerInputRouter handles the forced F prompt in the normal input callback.");
            // Keep the physical coffee gate and its amber beam; hide only the white core.
            s = Once(s, "            gateBeams[2].SetColor(new Color(1f, .95f, .8f, .95f * gateAmount));",
                "            gateBeams[2].SetVisible(false);");
            return s;
        }

        private static string PatchGuard(string s)
        {
            s = Once(s, @"            if (guardType != GuardType.DoorWatcher || watcherPhase != WatcherPhase.WatchingDoor ||
                tag == null || tag.rooms == null || watchedDoor == null) return;", @"            // CBC-L00-DOOR-FIX-v1
            if (guardType != GuardType.DoorWatcher ||
                tag == null || tag.rooms == null || watchedDoor == null) return;
            bool tutorialDoor = LevelNavigation.IsLevelZero && sourceRoom == RoomId.TrainingStart &&
                tag.Room == RoomId.Corridor;
            if (!tutorialDoor && watcherPhase != WatcherPhase.WatchingDoor) return;");
            return Once(s, "            // Let an aimed coffee scan open a brief route past this guard now.", @"            // A successful retry in the tutorial also restarts the safe-turn window,
            // including if the watcher was still returning home after a failed attempt.
            if (tutorialDoor && watcherPhase != WatcherPhase.WatchingDoor)
            {
                watcherPhase = WatcherPhase.TurningAway;
                watcherWait = 0f;
                return;
            }
            // Let an aimed coffee scan open a brief route past this guard now.");
        }

        private static string PatchReticle(string s)
        {
            s = Once(s, "            ring.enabled = directionLine.enabled = visible;", @"            // CBC-L00-DOOR-FIX-v1
            // Keep aim sampling, hit preview and the aiming ring; hide only the long tether in Level 00.
            ring.enabled = visible;
            directionLine.enabled = visible && !LevelNavigation.IsLevelZero;");
            return Once(s, "            Color color = Color.white;", "            Color color = LevelNavigation.IsLevelZero ? new Color(.25f, .9f, .96f) : Color.white;");
        }

        private static string PatchPresentation(string s)
        {
            s = Once(s, "                DrawScan(game, camera);", "                " + Marker + "\n                // The existing F button is sufficient; no animated lines across the room.");
            string start = "        private static void DrawNet(GameManager game)";
            string end = "        private static void DrawNetGrid(Vector2 center, float radius, Color color)";
            int a = s.IndexOf(start, StringComparison.Ordinal), b = s.IndexOf(end, StringComparison.Ordinal);
            if (a < 0 || b <= a || s.IndexOf(start, a + start.Length, StringComparison.Ordinal) >= 0 ||
                s.IndexOf(end, b + end.Length, StringComparison.Ordinal) >= 0)
                throw new InvalidOperationException("Expected the current Net animation methods.");
            string old = s.Substring(a, b - a);
            if (!old.Contains("DottedLine(") || !old.Contains("DrawNetGrid(netPos"))
                throw new InvalidOperationException("Unexpected Net animation body.");
            string replacement = @"        private static void DrawNet(GameManager game)
        {
            float t = Mathf.Max(0f, (float)((Time.realtimeSinceStartupAsDouble - netDemoStart) % 3.2d));
            float aim = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - .2f) / .95f));
            bool clicked = t >= 1.2f && t < 1.55f;

            // Compact demo in the original high inset. No aim trail, rotated
            // strokes, traveling grid, or duplicate nets on the game world.
            Rect box = new Rect(462, 96, 356, 114);
            Fill(box, Panel);
            Fill(new Rect(box.x, box.y, box.width, 2f), Cyan);
            GUI.Label(new Rect(box.x, box.y + 5f, box.width, 24f), ""Net"", Style(22, White));
            Vector2 player = new Vector2(box.x + 50f, box.y + 77f);
            Vector2 thief = new Vector2(box.x + box.width - 52f, box.y + 77f);
            SoftDisk(player, 13f, Cyan);
            SoftDisk(thief, 13f, ThiefPink);
            Vector2 mouse = Vector2.Lerp(player + new Vector2(24f, -26f),
                thief + new Vector2(-28f, -26f), aim);
            DrawMouse(mouse, clicked);
            if (t >= 1.38f)
            {
                // A single stationary net appears over the target after the click.
                GameSymbols.Draw(new Rect(thief.x - 24f, thief.y - 24f, 48f, 48f), SymbolKind.Net, Cyan);
            }
        }

";
            return Once(s, old, replacement);
        }
    }
}
#endif
