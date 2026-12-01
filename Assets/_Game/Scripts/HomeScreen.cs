// CBC-FourCaseCampaign-v1
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColdBrewCase
{
    // Home presentation only. All saved progress and existing scene-loading APIs are retained.
    public sealed class HomeScreen : MonoBehaviour
    {
        public const string ScenePath = "Assets/_Game/Scenes/Home.unity";
        public const string LevelZeroPath = "Assets/_Game/Scenes/Level00.unity";
        public const string LevelOnePath = "Assets/_Game/Scenes/Level01.unity";
        public const string LevelTwoPath = "Assets/_Game/Scenes/Level02.unity";
        public const string LevelThreePath = "Assets/_Game/Scenes/Level03.unity";
        public const string LevelFourPath = "Assets/_Game/Scenes/Level04.unity";

        [Tooltip("Shown at the bottom of the home screen. Put your team name here.")]
        public string credit = "Bob The Builder";

        private static readonly string[] Paths = { LevelZeroPath, LevelOnePath, LevelTwoPath, LevelThreePath, LevelFourPath };
        private static readonly string[] Names = { "Tutorial", "First Pursuit", "Two-Floor Pursuit", "The Hideout Hunt", "Double Pursuit" };
        private static readonly Color Ink = new Color32(16, 25, 28, 255);
        private static readonly Color Surface = new Color32(28, 44, 48, 255);
        private static readonly Color Hover = new Color32(35, 62, 67, 255);
        private static readonly Color Rule = new Color32(50, 68, 72, 255);
        private static readonly Color Gold = new Color32(209, 173, 107, 255);
        private static readonly Color Paper = new Color32(238, 233, 221, 255);
        private static readonly Color Muted = new Color32(143, 177, 173, 255);
        private static readonly Color Dim = new Color32(52, 75, 77, 255);
        private static readonly Color Green = new Color32(142, 211, 171, 255);
        private enum Page { Main, Cases, Controls, Name, Board }
        private Page page;
        private bool loading;
        private string message = "";
        private PlaytestStatsPage statsPage;
        private Texture2D detectiveSip;
        private double animationStart;
        private GUIStyle plain, label, bold, large, heading, small, tiny, right, centered, nameField;
        private string nameInput = "";
        private bool focusName;

        public static bool TryLoad(string path)
        {
            int index = SceneUtility.GetBuildIndexByScenePath(path);
            if (index < 0) return false;
            SceneManager.LoadScene(index);
            return true;
        }

        // Keep the exact key used by LevelNavigation and existing player saves.
        private static string BestKey(string scenePath) => "ColdBrewCase.Campaign.v2.Best." + scenePath;
        public static void RecordWin(string scenePath, float secondsLeft)
        {
            string key = BestKey(scenePath);
            if (!PlayerPrefs.HasKey(key) || secondsLeft > PlayerPrefs.GetFloat(key))
            {
                PlayerPrefs.SetFloat(key, secondsLeft);
                PlayerPrefs.Save();
            }
        }
        private static bool TryGetBest(string scenePath, out float secondsLeft)
        {
            string key = BestKey(scenePath);
            secondsLeft = PlayerPrefs.GetFloat(key, 0f);
            return PlayerPrefs.HasKey(key);
        }

        private void Awake()
        {
            statsPage = FindFirstObjectByType<PlaytestStatsPage>();
            detectiveSip = Resources.Load<Texture2D>("ColdBrewHome/DetectiveSip");
            animationStart = Time.realtimeSinceStartupAsDouble;
            // Coming back to the home screen always ends a leaderboard run.
            LeaderboardRun.Cancel();
            nameInput = Leaderboard.LastName;
        }

        private void Play(string path)
        {
            if (loading) return;
            loading = true;
            message = "";
            // Use the same existing progression gate as the pause menu.
            if (LevelNavigation.TryVisit(path)) return;
            loading = false;
            message = LevelNavigation.IsUnlocked(path)
                ? "This level is unavailable. Check the build scene list."
                : "Complete the previous case to unlock this one.";
        }

        private static GUIStyle Make(int size, FontStyle weight, TextAnchor alignment)
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = size, fontStyle = weight, alignment = alignment,
                wordWrap = false, clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0)
            };
        }
        private void Styles()
        {
            if (label != null) return;
            plain = new GUIStyle();
            label = Make(20, FontStyle.Normal, TextAnchor.MiddleLeft);
            bold = Make(19, FontStyle.Bold, TextAnchor.MiddleLeft);
            large = Make(68, FontStyle.Bold, TextAnchor.MiddleLeft);
            heading = Make(38, FontStyle.Bold, TextAnchor.MiddleLeft);
            small = Make(16, FontStyle.Normal, TextAnchor.MiddleLeft);
            tiny = Make(12, FontStyle.Bold, TextAnchor.MiddleLeft);
            right = Make(13, FontStyle.Normal, TextAnchor.MiddleRight);
            centered = Make(16, FontStyle.Bold, TextAnchor.MiddleCenter);
        }
        private static void Fill(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
        private static void Text(Rect rect, string value, GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            GUI.Label(rect, value ?? "", style);
        }
        private bool Action(Rect rect, string caption, bool primary = false, string detail = "", bool available = true)
        {
            bool previous = GUI.enabled;
            bool active = previous && available && !loading;
            bool over = active && rect.Contains(Event.current.mousePosition);
            Fill(rect, primary ? (over ? Color.Lerp(Gold, Paper, .22f) : Gold) : over ? Hover : Surface);
            if (!primary) Fill(new Rect(rect.x, rect.y, rect.width, 1f), Rule);
            Color ink = primary ? Ink : available ? Paper : Muted;
            Text(new Rect(rect.x + 20, rect.y, rect.width - 36, rect.height), caption, bold, ink);
            if (primary)
            {
                // Simple arrow, no external icon or font dependency.
                for (int i = 0; i < 12; i++)
                {
                    float half = (12 - i) * .58f;
                    Fill(new Rect(rect.xMax - 34 + i, rect.center.y - half, 1.3f, half * 2), Ink);
                }
            }
            else if (!string.IsNullOrEmpty(detail))
                Text(new Rect(rect.x + 20, rect.y, rect.width - 40, rect.height), detail, right, Muted);
            GUI.enabled = active;
            bool pressed = GUI.Button(rect, GUIContent.none, plain);
            GUI.enabled = previous;
            return pressed;
        }
        private void Show(Page next)
        {
            page = next;
            message = "";
        }
        // A single sprite sheet: idle, raise cup, sip, lower cup with red eyes, hold.
        // Independent of all gameplay, input, and coffee inventory.
        private void DrawDetective()
        {
            if (detectiveSip == null || Event.current.type != EventType.Repaint) return;
            float t = (float)((Time.realtimeSinceStartupAsDouble - animationStart) % 6.4d);
            int frame;
            if (t < 1.0f) frame = 0;
            else if (t < 1.8f) frame = Mathf.Clamp(1 + Mathf.FloorToInt((t - 1f) / .8f * 6f), 1, 6);
            else if (t < 2.5f) frame = 6;
            else if (t < 3.3f) frame = Mathf.Clamp(7 + Mathf.FloorToInt((t - 2.5f) / .8f * 6f), 7, 12);
            else if (t < 5.8f) frame = 13 + Mathf.FloorToInt((t - 3.3f) * 3f) % 3;
            else frame = 0;
            Rect uv = new Rect((frame % 4) * .25f, 1f - (frame / 4 + 1) * .25f, .25f, .25f);
            Color old = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(new Rect(651, 105, 512, 512), detectiveSip, uv, true);
            GUI.color = old;
        }
        private void DrawMain()
        {
            Fill(new Rect(0, 0, 1280, 720), Ink);
            Fill(new Rect(90, 58, 96, 3), Gold);
            Text(new Rect(86, 140, 560, 90), "COLD BREW", large, Gold);
            Text(new Rect(86, 214, 560, 90), "CASE", large, Paper);
            Text(new Rect(90, 308, 510, 40), "A stealth detective game", label, Muted);
            DrawDetective();
            if (Action(new Rect(90, 377, 398, 58), "START GAME", true)) { Show(Page.Name); focusName = true; return; }
            if (Action(new Rect(90, 447, 193, 47), "CASE FILES")) Show(Page.Cases);
            if (Action(new Rect(295, 447, 193, 47), "HOW TO PLAY")) Show(Page.Controls);
            if (Action(new Rect(90, 509, 193, 47), "LEADERBOARD")) { Show(Page.Board); StartCoroutine(Leaderboard.Refresh()); }
            if (Action(new Rect(295, 509, 193, 47), "ANALYTICS"))
            {
                if (statsPage != null) { message = ""; statsPage.Open(); }
                else message = "Analytics page is unavailable.";
            }
            int completed = LevelNavigation.CompletedCaseCount;
            // Tutorial is a prerequisite, not a counted case.
            for (int i = 1; i < Paths.Length; i++)
            {
                bool done = LevelNavigation.IsCompleted(Paths[i]);
                Fill(new Rect(90 + (i - 1) * 35, 625, 28, 4), done ? Gold : Dim);
            }
            Text(new Rect(90, 587, 398, 30), "CASES CLEARED  " + completed + " / " + LevelNavigation.CaseCount, tiny, Muted);
            Text(new Rect(250, 615, 238, 24), LevelNavigation.IsCompleted(LevelZeroPath) ? "Tutorial complete" : "Tutorial not completed", right, Muted);
            Fill(new Rect(90, 660, 1100, 1), Rule);
            Text(new Rect(90, 667, 700, 32), credit, small, Muted);
            if (loading || message.Length > 0)
            {
                Fill(new Rect(86, 577, 530, 66), Ink);
                Text(new Rect(90, 577, 526, 60), loading ? "Loading..." : message, small, Gold);
            }
        }
        private void PageHeader(string title, string description)
        {
            Fill(new Rect(0, 0, 1280, 720), Ink);
            Fill(new Rect(68, 53, 4, 28), Gold);
            Text(new Rect(84, 52, 680, 30), "COLD BREW CASE", tiny, Gold);
            Text(new Rect(68, 100, 900, 60), title, heading, Paper);
            Text(new Rect(68, 163, 900, 30), description, small, Muted);
            if (Action(new Rect(1032, 55, 180, 46), "BACK")) Show(Page.Main);
            Fill(new Rect(68, 206, 1144, 1), Rule);
            Fill(new Rect(68, 665, 1144, 1), Rule);
            Text(new Rect(68, 670, 750, 32), "ESC  /  BACK TO HOME", tiny, Muted);
            Text(new Rect(750, 670, 462, 32), credit, right, Muted);
        }
        private void DrawCases()
        {
            PageHeader("Case files", "Tutorial + four cases. Complete the tutorial, then each case in order.");
            for (int i = 0; i < Paths.Length; i++)
            {
                string path = Paths[i];
                bool unlocked = LevelNavigation.IsUnlocked(path);
                bool available = LevelNavigation.CanVisit(path);
                bool cleared = TryGetBest(path, out float best);
                float y = 222 + i * 82;
                Rect r = new Rect(68, y, 1144, 70);
                bool hover = available && !loading && r.Contains(Event.current.mousePosition);
                Fill(r, hover ? Hover : Surface);
                Fill(new Rect(r.x, r.y, 4, r.height), unlocked ? Gold : Dim);
                Text(new Rect(90, y, 75, 70), i.ToString("00"), heading, unlocked ? Gold : Muted);
                Text(new Rect(184, y + 5, 410, 34), Names[i], bold, unlocked ? Paper : Muted);
                Text(new Rect(184, y + 38, 410, 24), i == 0 ? "Untimed tutorial (not counted)" : "Timed case", small, Muted);
                string state = !unlocked ? "LOCKED" : !available ? "NOT IN BUILD" : cleared ? (i == 0 ? "COMPLETED" : "CLEARED") : "AVAILABLE";
                Text(new Rect(640, y + 8, 330, 27), state, tiny, !unlocked || !available ? Muted : cleared ? Green : Gold);
                if (cleared && i > 0)
                    Text(new Rect(640, y + 35, 330, 25), "Best: " + Mathf.CeilToInt(best) + "s left", small, Muted);
                if (Action(new Rect(1007, y + 12, 184, 46), available ? (cleared ? "REPLAY" : "PLAY") : "LOCKED", available, "", available)) { Play(path); return; }
            }
            if (message.Length > 0) Text(new Rect(68, 634, 1144, 30), message, small, Gold);
        }
        // START GAME: ask for a name, then start a leaderboard run from the tutorial.
        private void DrawName()
        {
            PageHeader("New run", "Finish Levels 1-4 in one go, without losing, to get on the leaderboard.");
            Text(new Rect(68, 236, 600, 28), "ENTER YOUR NAME", tiny, Gold);
            string clean = Leaderboard.CleanName(nameInput);
            bool valid = clean.Length > 0 && !loading;

            Event e = Event.current;
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
            {
                e.Use();
                if (valid) { StartRun(clean); return; }
            }

            if (nameField == null)
            {
                nameField = new GUIStyle(GUI.skin.textField)
                {
                    fontSize = 28, alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(18, 18, 0, 0)
                };
                nameField.normal.textColor = Paper;
                nameField.focused.textColor = Paper;
                nameField.hover.textColor = Paper;
            }
            Rect field = new Rect(68, 268, 600, 62);
            Fill(new Rect(field.x - 2, field.y - 2, field.width + 4, field.height + 4), Gold);
            Fill(field, Surface);
            GUI.SetNextControlName("PlayerName");
            nameInput = GUI.TextField(field, nameInput ?? "", Leaderboard.MaxNameLength + 4, nameField);
            if (focusName) { GUI.FocusControl("PlayerName"); focusName = false; }
            if (nameInput.Length > Leaderboard.MaxNameLength) nameInput = nameInput.Substring(0, Leaderboard.MaxNameLength);

            if (Action(new Rect(68, 356, 398, 58), "START", true, "", valid)) { StartRun(clean); return; }
            Text(new Rect(68, 432, 1144, 28), valid || loading ? "Press ENTER or START." : "Type a name to start (letters and numbers, up to " + Leaderboard.MaxNameLength + ").", small, Muted);
            Text(new Rect(68, 470, 1144, 28), "Your time only counts while you play: tutorial popups, pauses and loading are not counted.", small, Muted);
            Text(new Rect(68, 500, 1144, 28), "The tutorial is untimed and excluded from the four-case total. Losing ends the run.", small, Muted);
            if (message.Length > 0) Text(new Rect(68, 634, 1144, 30), message, small, Gold);
        }

        private void StartRun(string name)
        {
            LeaderboardRun.Begin(name);
            Play(LevelZeroPath);
            if (!loading) LeaderboardRun.Cancel(); // the level did not load
        }

        private void DrawBoard()
        {
            PageHeader("Leaderboard", "Fastest full runs of Levels 1-4 in one go.");
            Leaderboard.DrawTable(new Rect(68, 222, 1144, 404), Leaderboard.LastName.Length > 0 ? MyBestId() : "", 10);
            string status = Leaderboard.Loading ? "Loading..." : Leaderboard.Status;
            if (status.Length > 0) Text(new Rect(68, 634, 1144, 30), status, small, Gold);
        }

        // Highlights the best run with the last name typed on this device.
        private static string MyBestId()
        {
            string name = Leaderboard.LastName;
            foreach (LeaderboardEntry entry in Leaderboard.Entries)
                if (entry.name == name) return entry.id;
            return "";
        }

        private void DrawControls()
        {
            PageHeader("Field guide", "Catch every thief before time runs out.");
            string[,] controls = {
                { "WASD / ARROWS", "Move the detective" },
                { "FOOTPRINTS", "Step on the clue to hear the thief's direction" },
                { "F", "Drink coffee to scan a neighboring room; press again to stop" },
                { "MOUSE + CLICK", "Aim and throw a net" },
                { "GUARDS", "Avoid their vision cones" },
                { "P / II", "Pause and navigate between unlocked levels" },
                { "ENTER", "Start the hunt or continue a tutorial prompt" },
            };
            for (int i = 0; i < controls.GetLength(0); i++)
            {
                float y = 220 + i * 52;
                Fill(new Rect(68, y, 1144, 46), Surface);
                Fill(new Rect(82, y + 7, 240, 32), Ink);
                Text(new Rect(96, y + 7, 214, 32), controls[i,0], tiny, Gold);
                Text(new Rect(350, y, 840, 46), controls[i,1], label, Paper);
            }
        }
        private void OnGUI()
        {
            Styles();
            Matrix4x4 previousMatrix = GUI.matrix;
            bool previousEnabled = GUI.enabled;
            try
            {
                GUI.matrix = Matrix4x4.identity;
                Fill(new Rect(0, 0, Screen.width, Screen.height), Ink);
                float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
                if (scale <= 0) return;
                Vector3 offset = new Vector3((Screen.width - 1280f * scale) / 2f, (Screen.height - 720f * scale) / 2f, 0f);
                GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1f));
                if (statsPage != null && statsPage.IsOpen)
                {
                    // Keep the existing dashboard and Google Sheet integration untouched.
                    Fill(new Rect(0, 0, 1280, 720), new Color(.04f, .06f, .08f));
                    statsPage.Draw();
                    return;
                }
                Event e = Event.current;
                if (page != Page.Main && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
                {
                    Show(Page.Main);
                    e.Use();
                }
                switch (page)
                {
                    case Page.Cases: DrawCases(); break;
                    case Page.Controls: DrawControls(); break;
                    case Page.Name: DrawName(); break;
                    case Page.Board: DrawBoard(); break;
                    default: DrawMain(); break;
                }
            }
            finally
            {
                GUI.matrix = previousMatrix;
                GUI.enabled = previousEnabled;
            }
        }
        private void OnDestroy() => GameSymbols.Cleanup();
    }
}
