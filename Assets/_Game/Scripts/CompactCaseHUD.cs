// CBC-FourCaseCampaign-v1
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColdBrewCase
{
    // Pure presentation. One instance per HUD, so notices reset on every new attempt.
    public sealed class CompactCaseHUD
    {
        public const float Height = 76f;
        private static readonly Color Ink = new Color32(16, 25, 28, 255);
        private static readonly Color Surface = new Color32(28, 44, 48, 255);
        private static readonly Color Hover = new Color32(40, 60, 64, 255);
        private static readonly Color Rule = new Color32(52, 70, 72, 255);
        private static readonly Color Gold = new Color32(209, 173, 107, 255);
        private static readonly Color Paper = new Color32(238, 233, 221, 255);
        private static readonly Color Muted = new Color32(151, 174, 174, 255);
        private static readonly Color Red = new Color32(255, 112, 112, 255);
        private static readonly Color Orange = new Color32(245, 180, 103, 255);
        private static readonly Color Cyan = new Color32(119, 215, 230, 255);
        private static readonly Color Green = new Color32(142, 211, 171, 255);
        private static readonly int[] thresholds = { 30, 15, 10 };
        private readonly bool[] warned = new bool[thresholds.Length];
        private float previousSeconds = float.PositiveInfinity;
        private double noticeUntil;
        private int noticeSeconds;
        private string notice = "";
        private Color noticeColor;
        private GUIStyle small, large, number, center, toast;
        private string caseNumber;

        public void Observe(HUDController hud)
        {
            if (hud.game.State != RoundState.Playing || hud.alert.untimed || hud.game.IsActionPaused) return;
            float remaining = hud.alert.RemainingSeconds;
            // Choose the most urgent crossed threshold. A sudden fine can skip several.
            int crossed = -1;
            for (int i = 0; i < thresholds.Length; i++)
            {
                if (!warned[i] && previousSeconds > thresholds[i] && remaining <= thresholds[i])
                {
                    warned[i] = true;
                    crossed = thresholds[i];
                }
            }
            previousSeconds = remaining;
            if (crossed > 0 && remaining > 5f)
            {
                int seconds = Mathf.Max(1, Mathf.CeilToInt(remaining));
                notice = seconds + " seconds left";
                noticeSeconds = seconds;
                noticeColor = crossed <= 10 ? Red : crossed <= 15 ? Orange : Gold;
                noticeUntil = Clock.Now + 2d;
            }
            // Do not replay outdated warnings if coffee adds time back.
            if (Mathf.CeilToInt(remaining) > noticeSeconds) noticeUntil = 0d;
        }

        private static GUIStyle Style(int size, FontStyle weight, TextAnchor anchor)
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = size, fontStyle = weight, alignment = anchor,
                clipping = TextClipping.Clip, wordWrap = false,
                padding = new RectOffset(0, 0, 0, 0)
            };
        }
        private void Styles()
        {
            if (small != null) return;
            small = Style(13, FontStyle.Bold, TextAnchor.MiddleLeft);
            large = Style(22, FontStyle.Bold, TextAnchor.MiddleLeft);
            number = Style(28, FontStyle.Bold, TextAnchor.MiddleLeft);
            center = Style(20, FontStyle.Bold, TextAnchor.MiddleCenter);
            toast = Style(22, FontStyle.Bold, TextAnchor.MiddleCenter);
        }
        private static void Fill(Rect r, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
        private static void Text(Rect rect, string value, GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            GUI.Label(rect, value ?? "", style);
        }
        private static void Divider(float x) => Fill(new Rect(x, 14, 1, 46), Rule);
        private bool Button(Rect r, string value)
        {
            Fill(r, r.Contains(Event.current.mousePosition) && GUI.enabled ? Hover : Surface);
            Text(r, value, center, Paper);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }
        private static string Goal(GameManager game)
        {
            switch (game.State)
            {
                case RoundState.Opening: return game.AwaitingHuntStart ? "Ready to start" : "Follow the thief";
                case RoundState.Extracting: return "Thief escaping";
                case RoundState.Won: return LevelNavigation.IsLevelZero ? "Tutorial complete" : "Case cleared";
                case RoundState.Lost: return game.Outcome == "NoNets" ? "Out of nets" : "Thief escaped";
                default: return game.levelFourDirector != null ? "Catch both thieves" : "Catch the thief";
            }
        }
        public void DrawHeader(HUDController hud)
        {
            Styles();
            Fill(new Rect(0, 0, 1280, Height), Ink);
            Fill(new Rect(0, Height - 2, 1280, 2), Gold);
            if (caseNumber == null)
            {
                string name = SceneManager.GetActiveScene().name;
                caseNumber = name.StartsWith("Level") && int.TryParse(name.Substring(5), out int n)
                    ? n.ToString("00") : "--";
            }
            Rect badge = new Rect(18, 15, 46, 46);
            Fill(badge, Gold);
            Text(badge, caseNumber, center, Ink);
            Text(new Rect(77, 12, 196, 22), LevelNavigation.IsLevelZero ? "TUTORIAL" : "CASE FILE", small, Gold);
            Text(new Rect(77, 31, 196, 30), Goal(hud.game), large, Paper);
            Divider(285);

            GameSymbols.Draw(new Rect(305, 24, 32, 32), SymbolKind.Coffee, hud.coffee.Count > 0 ? Gold : Muted);
            Text(new Rect(349, 10, 140, 24), "COFFEE", small, Muted);
            Text(new Rect(349, 31, 140, 32), hud.coffee.Count + " / " + hud.coffee.capacity, number, Paper);
            Divider(480);

            bool unlimited = hud.net.unlimitedNets;
            Color netsColor = unlimited || hud.net.Nets > 1 ? Paper : hud.net.Nets == 1 ? Orange : Red;
            GameSymbols.Draw(new Rect(501, 24, 30, 30), SymbolKind.Net, netsColor);
            Text(new Rect(542, 10, 139, 24), "NETS", small, Muted);
            // Plain language avoids relying on a font with the infinity glyph.
            Text(new Rect(542, 31, 138, 32), unlimited ? "Unlimited" : hud.net.Nets.ToString(), unlimited ? large : number, netsColor);
            Divider(687);

            // Leave this slot quiet in normal play. It becomes useful during scan or shake.
            if (hud.heat.Active || hud.shake.IsShaking)
            {
                bool scan = hud.heat.Active;
                float remaining = scan ? hud.heat.Remaining : hud.shake.Remaining;
                float duration = scan ? hud.heat.tuning.heatSeconds : hud.shake.tuning.shakeSeconds;
                Color status = scan ? Cyan : Orange;
                Text(new Rect(707, 12, 176, 24), scan ? "COFFEE SCAN" : "SHAKY AIM", small, status);
                Text(new Rect(707, 30, 176, 27), Mathf.CeilToInt(remaining) + "s" + (scan ? "" : " to steady"), large, Paper);
                Fill(new Rect(707, 62, 174, 3), Rule);
                Fill(new Rect(707, 62, 174 * Mathf.Clamp01(remaining / Mathf.Max(.1f, duration)), 3), status);
            }
            Divider(899);

            if (hud.alert.untimed)
            {
                Text(new Rect(918, 12, 180, 22), LevelNavigation.IsLevelZero ? "TUTORIAL MODE" : "PRACTICE", small, Gold);
                Text(new Rect(918, 31, 180, 30), "No timer", large, Paper);
            }
            else
            {
                float remaining = hud.alert.RemainingSeconds;
                int seconds = Mathf.Max(0, Mathf.CeilToInt(remaining));
                Color timerColor = remaining <= 10f ? Red : remaining <= 15f ? Orange : Paper;
                Text(new Rect(918, 8, 170, 23), "TIME LEFT", small, Muted);
                Text(new Rect(918, 26, 170, 34), (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00"), number, timerColor);
                Fill(new Rect(918, 62, 170, 3), Rule);
                Fill(new Rect(918, 62, 170 * Mathf.Clamp01(1f - hud.alert.Value), 3), remaining <= 15f ? timerColor : Gold);
            }
            if (Button(new Rect(1110, 17, 94, 42), "Pause")) hud.game.TogglePause();
            if (Button(new Rect(1214, 17, 48, 42), "?")) hud.game.OpenHowToPlay();
        }
        public void DrawTimeNotice(HUDController hud)
        {
            if (hud.alert.untimed || hud.game.State != RoundState.Playing || hud.game.IsActionPaused) return;
            float remaining = hud.alert.RemainingSeconds;
            if (remaining <= 0f) return;
            Styles();
            if (remaining <= 5f)
            {
                int seconds = Mathf.CeilToInt(remaining);
                Pill(new Rect(500, 86, 280, 45), seconds + (seconds == 1 ? " second left" : " seconds left"), Red);
            }
            else if (Clock.Now < noticeUntil && !string.IsNullOrEmpty(notice))
                Pill(new Rect(460, 86, 360, 45), notice, noticeColor);
        }
        private void Pill(Rect rect, string message, Color accent)
        {
            Fill(rect, Ink);
            Fill(new Rect(rect.x, rect.y, 4, rect.height), accent);
            Text(new Rect(rect.x + 10, rect.y, rect.width - 20, rect.height), message, toast, accent);
        }
        public void DrawActionMessage(string value)
        {
            Styles();
            string text = Friendly(value);
            if (string.IsNullOrEmpty(text)) return;
            float width = Mathf.Clamp(toast.CalcSize(new GUIContent(text)).x + 48f, 190f, 1160f);
            Color accent = text == "Guard spotted you" || text == "Missed" ? Red : text == "+1 Coffee" || text == "+1 Net" ? Green : Gold;
            Pill(new Rect(640 - width / 2, 660, width, 42), text, accent);
        }
        public static string Friendly(string value)
        {
            switch (value)
            {
                case "WASD": return "WASD to move";
                case "F  Scan": return "Press F to scan";
                case "F  Stop": return "Press F to end scan";
                case "Coffee": return "Collect coffee";
                case "Empty": return "Collect coffee";
                case "Wait": case "Shaky": return "Wait for steady aim";
                case "Listen": return "Step on the footprints";
                case "Follow": return "Follow the trail";
                case "Click": return "Click to throw net";
                case "Net": return "Aim at the thief";
                case "Proceed": return "Enter the next room";
                case "Return": return "Return to the corridor";
                case "Spotted": return "Guard spotted you";
                case "Full": return "Coffee inventory full";
                case "Stop": return "Press F to end scan";
                case "Hurry": return ""; // Dedicated time warnings replace the old vague warning.
                default: return value ?? "";
            }
        }
    }
}
