using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace ColdBrewCase
{
    [Serializable]
    public sealed class LeaderboardEntry
    {
        public string id, name, clientUtc;
        public float totalSeconds, level1, level2, level3, level4;
    }

    [Serializable]
    internal sealed class LeaderboardList
    {
        public List<LeaderboardEntry> entries = new List<LeaderboardEntry>();
    }

    // Sent to the same Apps Script as the analytics rows. The script puts it in a "Leaderboard" tab.
    [Serializable]
    internal sealed class LeaderboardPost
    {
        public string eventName = "leaderboard_entry";
        public string id, name, clientUtc, buildId;
        public float totalSeconds, level1, level2, level3, level4;
    }

    /// <summary>
    /// Stores and loads leaderboard entries: online (Google Sheet, shared by everyone) plus a copy
    /// on this device (PlayerPrefs), so the board still works offline.
    /// </summary>
    public static class Leaderboard
    {
        public static string SheetUrl =
            "https://script.google.com/macros/s/AKfycbwfxdAWde6MOHK-FwGFZ0QStvy-1sYSwJLoLCGKWGDHYVjpV6-Wu4As69ppMRjqfWz_Aw/exec";
        public static string BuildId = "leaderboard-2026-11-30";
        public const int MaxNameLength = 16;
        private const int KeepLocal = 50;
        private const string LocalKey = "ColdBrewCase.Leaderboard";
        private const string NameKey = "ColdBrewCase.PlayerName";

        public static readonly List<LeaderboardEntry> Entries = new List<LeaderboardEntry>();
        public static bool Loading { get; private set; }
        public static string Status { get; private set; } = "";

        public static string LastName
        {
            get => PlayerPrefs.GetString(NameKey, "");
            set { PlayerPrefs.SetString(NameKey, value ?? ""); PlayerPrefs.Save(); }
        }

        /// <summary>Trims, removes odd characters and caps the length. Empty means "not valid".</summary>
        public static string CleanName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var sb = new StringBuilder();
            foreach (char c in raw)
            {
                if (char.IsControl(c)) continue;
                if (char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '.' || c == '-' || c == '\'')
                    sb.Append(c);
            }
            string name = sb.ToString().Trim();
            while (name.Contains("  ")) name = name.Replace("  ", " ");
            while (name.Length > 0 && (name[0] == '-' || name[0] == '.' || name[0] == '\'')) name = name.Substring(1);
            if (name.Length > MaxNameLength) name = name.Substring(0, MaxNameLength).Trim();
            return name;
        }

        public static string FormatTime(float seconds)
        {
            if (seconds < 0f) seconds = 0f;
            int minutes = Mathf.FloorToInt(seconds / 60f);
            float rest = seconds - minutes * 60f;
            return minutes + ":" + rest.ToString("00.0");
        }

        // ---------- Local copy ----------

        private static List<LeaderboardEntry> LoadLocal()
        {
            string json = PlayerPrefs.GetString(LocalKey, "");
            if (string.IsNullOrEmpty(json)) return new List<LeaderboardEntry>();
            try
            {
                LeaderboardList list = JsonUtility.FromJson<LeaderboardList>(json);
                return list != null && list.entries != null ? list.entries : new List<LeaderboardEntry>();
            }
            catch (Exception) { return new List<LeaderboardEntry>(); }
        }

        public static void SaveLocal(LeaderboardEntry entry)
        {
            List<LeaderboardEntry> local = LoadLocal();
            local.RemoveAll(e => e == null || e.id == entry.id);
            local.Add(entry);
            Sort(local);
            if (local.Count > KeepLocal) local.RemoveRange(KeepLocal, local.Count - KeepLocal);
            PlayerPrefs.SetString(LocalKey, JsonUtility.ToJson(new LeaderboardList { entries = local }));
            PlayerPrefs.Save();
            Merge(local);
        }

        private static void Sort(List<LeaderboardEntry> list) =>
            list.Sort((a, b) => a.totalSeconds.CompareTo(b.totalSeconds));

        private static void Merge(List<LeaderboardEntry> extra)
        {
            var seen = new HashSet<string>();
            foreach (LeaderboardEntry e in Entries) if (e != null && !string.IsNullOrEmpty(e.id)) seen.Add(e.id);
            foreach (LeaderboardEntry e in extra)
            {
                if (e == null || e.totalSeconds <= 0f) continue;
                if (!string.IsNullOrEmpty(e.id) && !seen.Add(e.id)) continue;
                Entries.Add(e);
            }
            Sort(Entries);
        }

        public static int RankOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < Entries.Count; i++) if (Entries[i].id == id) return i + 1;
            return -1;
        }

        // ---------- Online (same Apps Script as analytics) ----------

        public static IEnumerator Refresh()
        {
            if (Loading) yield break;
            Loading = true;
            Status = "Loading...";
            Entries.Clear();
            Merge(LoadLocal());

            string url = SheetUrl + (SheetUrl.Contains("?") ? "&" : "?") + "mode=leaderboard";
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = 15;
                yield return req.SendWebRequest();
                bool ok = req.result == UnityWebRequest.Result.Success;
                LeaderboardList online = null;
                if (ok)
                {
                    try { online = JsonUtility.FromJson<LeaderboardList>(req.downloadHandler.text); }
                    catch (Exception) { online = null; }
                }
                if (online != null && online.entries != null && online.entries.Count > 0)
                {
                    Merge(online.entries);
                    Status = "";
                }
                else Status = ok ? "" : "Offline: showing scores saved on this device.";
            }
            Loading = false;
        }

        public static IEnumerator Submit(LeaderboardEntry entry)
        {
            var post = new LeaderboardPost
            {
                id = entry.id, name = entry.name, clientUtc = entry.clientUtc, buildId = BuildId,
                totalSeconds = entry.totalSeconds,
                level1 = entry.level1, level2 = entry.level2, level3 = entry.level3, level4 = entry.level4
            };
            using (var req = new UnityWebRequest(SheetUrl, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(post)));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "text/plain");
                req.timeout = 15;
                yield return req.SendWebRequest();
            }
        }

        // ---------- Drawing (IMGUI, 1280 x 720 coordinates) ----------

        private static readonly Color Ink = new Color32(16, 25, 28, 255);
        private static readonly Color Surface = new Color32(28, 44, 48, 255);
        private static readonly Color Gold = new Color32(209, 173, 107, 255);
        private static readonly Color Paper = new Color32(238, 233, 221, 255);
        private static readonly Color Muted = new Color32(143, 177, 173, 255);
        private static readonly Color Green = new Color32(142, 211, 171, 255);
        private static GUIStyle cell, cellBold, cellRight, head;

        private static void Styles()
        {
            if (cell != null) return;
            cell = new GUIStyle(GUI.skin.label) { fontSize = 19, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0) };
            cellBold = new GUIStyle(cell) { fontStyle = FontStyle.Bold };
            cellRight = new GUIStyle(cell) { alignment = TextAnchor.MiddleRight };
            head = new GUIStyle(cell) { fontSize = 13, fontStyle = FontStyle.Bold };
        }

        public static void Fill(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void Text(Rect rect, string text, GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        /// <summary>Draws the top runs. The row with highlightId is marked in gold (shown even if outside the top rows).</summary>
        public static void DrawTable(Rect area, string highlightId, int maxRows = 10)
        {
            Styles();
            float x = area.x, w = area.width;
            float[] cols = { 0f, .09f, .42f, .53f, .64f, .75f, .86f };
            string[] titles = { "RANK", "DETECTIVE", "LVL 1", "LVL 2", "LVL 3", "LVL 4", "TOTAL" };
            for (int c = 0; c < titles.Length; c++)
                Text(new Rect(x + 18 + cols[c] * w, area.y, w * .12f, 26), titles[c], head, Gold);

            if (Entries.Count == 0)
            {
                Text(new Rect(x + 18, area.y + 44, w - 36, 34),
                    Loading ? "Loading..." : "No runs yet. Finish Levels 1-4 without losing to be the first!", cell, Muted);
                return;
            }

            int highlightRank = RankOf(highlightId);
            int rows = Mathf.Min(maxRows, Entries.Count);
            float rowH = Mathf.Min(38f, (area.height - 34f) / (maxRows + 1));
            float y = area.y + 32;
            for (int i = 0; i < rows; i++)
            {
                DrawRow(new Rect(x, y, w, rowH - 4), i + 1, Entries[i], cols, i + 1 == highlightRank);
                y += rowH;
            }
            if (highlightRank > rows)
            {
                Text(new Rect(x + 18, y, 60, rowH - 4), "...", cell, Muted);
                y += rowH;
                DrawRow(new Rect(x, y, w, rowH - 4), highlightRank, Entries[highlightRank - 1], cols, true);
            }
        }

        private static void DrawRow(Rect r, int rank, LeaderboardEntry e, float[] cols, bool mine)
        {
            Fill(r, mine ? new Color(Gold.r, Gold.g, Gold.b, .22f) : Surface);
            if (mine) Fill(new Rect(r.x, r.y, 4, r.height), Gold);
            Color main = mine ? Gold : Paper;
            float w = r.width;
            Color rankColor = rank == 1 ? Gold : rank <= 3 ? Green : Muted;
            Text(new Rect(r.x + 18 + cols[0] * w, r.y, w * .08f, r.height), "#" + rank, cellBold, rankColor);
            Text(new Rect(r.x + 18 + cols[1] * w, r.y, w * .32f, r.height), string.IsNullOrEmpty(e.name) ? "Detective" : e.name, cellBold, main);
            float[] levels = { e.level1, e.level2, e.level3, e.level4 };
            for (int i = 0; i < 4; i++)
                Text(new Rect(r.x + 18 + cols[2 + i] * w, r.y, w * .1f, r.height), FormatTime(levels[i]), cell, Muted);
            Text(new Rect(r.x + 18 + cols[6] * w, r.y, w * .12f, r.height), FormatTime(e.totalSeconds), cellBold, main);
        }
    }

    /// <summary>
    /// Tracks one leaderboard run: started from START GAME with a name, then Levels 1-4 must all be
    /// won in one go. Only real play time counts (no popups, Enter screens, pauses or loading).
    /// Any loss ends the run. After winning Level 4 the entry is saved and the leaderboard is shown.
    /// </summary>
    public sealed class LeaderboardRun : MonoBehaviour
    {
        // Scene order: index 0 = tutorial (not timed), 1-4 = the timed levels on the board.
        private static readonly string[] Paths =
        {
            HomeScreen.LevelZeroPath, HomeScreen.LevelOnePath, HomeScreen.LevelTwoPath,
            HomeScreen.LevelThreePath, HomeScreen.LevelFourPath
        };
        private const int FirstTimedLevel = 1, LastLevel = 4;

        private static LeaderboardRun instance;
        private static LeaderboardRun Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("Leaderboard Run");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<LeaderboardRun>();
                }
                return instance;
            }
        }

        public static bool Active => instance != null && instance.active && !instance.failed;

        private bool active, failed, showBoard;
        private string playerName = "", entryId = "";
        private readonly float[] seconds = new float[5];
        private readonly bool[] won = new bool[5];
        private GameManager game;
        private int level = -1;
        private float finalTotal;
        private GUIStyle title, body, button;

        public static void Begin(string name)
        {
            LeaderboardRun run = Instance;
            run.active = true;
            run.failed = false;
            run.showBoard = false;
            run.playerName = name;
            run.entryId = Guid.NewGuid().ToString("N");
            Array.Clear(run.seconds, 0, run.seconds.Length);
            Array.Clear(run.won, 0, run.won.Length);
            Leaderboard.LastName = name;
        }

        public static void Cancel()
        {
            if (instance == null) return;
            instance.Unhook();
            instance.active = false;
            instance.showBoard = false;
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; Unhook(); }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Unhook();
            showBoard = false;
            if (scene.path == HomeScreen.ScenePath) { active = false; return; }
            if (!active) return;
            level = Array.IndexOf(Paths, scene.path);
            game = FindFirstObjectByType<GameManager>();
            if (game != null) game.RoundEnded += OnRoundEnded;
        }

        private void Unhook()
        {
            if (game != null) game.RoundEnded -= OnRoundEnded;
            game = null;
            level = -1;
        }

        private void Update()
        {
            if (!active || failed || game == null || level < FirstTimedLevel || level > LastLevel) return;
            // Only count time while the detective can actually play.
            if (game.State != RoundState.Playing || game.IsActionPaused) return;
            seconds[level] += Mathf.Min(Time.unscaledDeltaTime, .25f);
        }

        private void OnRoundEnded()
        {
            if (!active || game == null) return;
            if (game.State != RoundState.Won)
            {
                failed = true;
                return;
            }
            if (level >= 0) won[level] = true;
            if (level != LastLevel || failed) return;
            for (int i = FirstTimedLevel; i <= LastLevel; i++) if (!won[i]) return;
            Complete();
        }

        private void Complete()
        {
            active = false;
            finalTotal = 0f;
            for (int i = FirstTimedLevel; i <= LastLevel; i++) finalTotal += seconds[i];
            var entry = new LeaderboardEntry
            {
                id = entryId,
                name = playerName,
                clientUtc = DateTime.UtcNow.ToString("O"),
                totalSeconds = finalTotal,
                level1 = seconds[1], level2 = seconds[2], level3 = seconds[3], level4 = seconds[4]
            };
            Leaderboard.SaveLocal(entry);
            StartCoroutine(SubmitThenRefresh(entry));
            showBoard = true;
        }

        private IEnumerator SubmitThenRefresh(LeaderboardEntry entry)
        {
            yield return Leaderboard.Submit(entry);
            yield return Leaderboard.Refresh();
            Leaderboard.SaveLocal(entry); // keep our own run on the board even if offline
        }

        // ---------- Overlay ----------

        private void OnGUI()
        {
            bool lostNote = failed && game != null && game.State == RoundState.Lost && level >= 0;
            if (!showBoard && !lostNote) return;
            GUI.depth = -1000; // on top of the HUD and win screen
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity,
                new Vector3(Screen.width / 1280f, Screen.height / 720f, 1f));
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontSize = 44, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                body = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                button = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }

            if (showBoard) DrawBoard();
            else
            {
                Rect note = new Rect(290, 104, 700, 46);
                Leaderboard.Fill(note, new Color(.06f, .08f, .11f, .95f));
                Leaderboard.Fill(new Rect(note.x, note.y, 4, note.height), new Color(1f, .36f, .32f));
                body.normal.textColor = Color.white;
                GUI.Label(note, "Leaderboard run over: you have to finish Levels 1-4 without losing.", body);
            }
            GUI.matrix = old;
        }

        private void DrawBoard()
        {
            Color gold = new Color32(209, 173, 107, 255);
            Leaderboard.Fill(new Rect(0, 0, 1280, 720), new Color(.04f, .06f, .08f, .97f));
            title.normal.textColor = gold;
            GUI.Label(new Rect(0, 40, 1280, 60), "LEADERBOARD", title);
            int rank = Leaderboard.RankOf(entryId);
            body.normal.textColor = Color.white;
            string line = playerName + ", you finished Levels 1-4 in " + Leaderboard.FormatTime(finalTotal) +
                (rank > 0 ? "   -   Rank #" + rank : "");
            GUI.Label(new Rect(140, 100, 1000, 34), line, body);
            if (!string.IsNullOrEmpty(Leaderboard.Status))
            {
                body.normal.textColor = new Color32(143, 177, 173, 255);
                GUI.Label(new Rect(140, 132, 1000, 28), Leaderboard.Status, body);
            }
            Leaderboard.DrawTable(new Rect(140, 172, 1000, 440), entryId, 10);

            Event e = Event.current;
            Rect cont = new Rect(490, 630, 300, 58);
            bool hover = cont.Contains(e.mousePosition);
            Leaderboard.Fill(cont, hover ? Color.Lerp(gold, Color.white, .25f) : gold);
            button.normal.textColor = new Color32(16, 25, 28, 255);
            GUI.Label(cont, "CONTINUE", button);
            bool close = GUI.Button(cont, GUIContent.none, GUIStyle.none);
            if (e.type == EventType.KeyDown &&
                (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.keyCode == KeyCode.Escape))
            {
                close = true;
                e.Use();
            }
            // Swallow every other click so nothing behind the board reacts.
            GUI.Button(new Rect(0, 0, 1280, 720), GUIContent.none, GUIStyle.none);
            if (close) showBoard = false;
        }
    }
}
