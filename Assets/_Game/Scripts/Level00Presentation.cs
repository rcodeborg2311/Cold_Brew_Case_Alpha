using UnityEngine;

namespace ColdBrewCase
{
    // Called only by the existing HUD while Level 00 is active.
    // Coordinates match the HUD's existing 1280 x 720 IMGUI matrix.
    public static class Level00Presentation
    {
        private static readonly Color Dark = new Color(.045f, .075f, .10f, .98f);
        private static readonly Color Panel = new Color(.055f, .085f, .115f, .98f);
        private static readonly Color Cyan = new Color(.25f, .9f, .96f);
        private static readonly Color White = Color.white;
        private static readonly Color ThiefPink = new Color(1f, .29f, .42f);
        private static readonly Color Amber = new Color(1f, .76f, .26f);
        private static readonly Color Cream = new Color(.97f, .94f, .88f);
        private static double netDemoStart, powerUpStart;
        public static void ResetNetDemo() => netDemoStart = Time.realtimeSinceStartupAsDouble;
        public static void ResetPowerUp() => powerUpStart = Time.realtimeSinceStartupAsDouble;

        public static string Hint(GameManager game, bool moved, bool thiefInRange,
            HeatSightController heat, ShakeController shake, CoffeeInventory coffee)
        {
            if (!moved) return "WASD";
            if (heat.Active) return "F  Stop";
            if (game.rooms.Current == RoomId.TrainingStart)
            {
                if (coffee.Count == 0) return "Coffee";
                if (shake.IsShaking) return "Wait";
                return "F  Scan";
            }
            if (game.rooms.Current == RoomId.Corridor)
            {
                NotesManager notes = game.GetComponent<NotesManager>();
                if (game.rooms.Get(RoomId.UpperLanding) != null)
                    return notes != null && notes.HasSound ? "Follow" : "Listen";
                return "Proceed";
            }
            if (game.rooms.Current == RoomId.UpperLanding) return "Return";
            if (shake.IsShaking) return "Wait";
            return thiefInRange ? "Click" : "Net";
        }

        public static string ShortMessage(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (text.StartsWith("Spotted")) return "Spotted";
            if (text.StartsWith("Coffee") || text.StartsWith("Collect coffee")) return "Coffee";
            if (text.StartsWith("Scanning")) return "Scanning";
            if (text.StartsWith("F: end scan")) return "Stop";
            if (text.StartsWith("Still shaking") || text.StartsWith("Shaking")) return "Wait";
            if (text.StartsWith("Aim away")) return "Aim";
            if (text.StartsWith("Follow the thief")) return "Follow";
            return text;
        }

        // True when the user clicks the visible Enter button; keyboard Enter is handled by HUDController.
        public static bool DrawCalloutTutorial(GameManager game, Camera camera)
        {
            if (game.TipTitle == "PowerUp")
            {
                DrawPowerUp();
                return PromptUI.Continue(650f, "GOT IT");
            }
            if (camera != null && game.TipTitle == "Scan")
            {
                // Forced use: this pause only ends when the player presses F (LevelZeroTutorial drinks the coffee).
                DrawScan(game, camera);
                PromptUI.Continue(650f, "DRINK COFFEE", 420f, "F");
                return false;
            }
            if (game.TipTitle == "Net") DrawNet(game);
            return PromptUI.Continue(650f);
        }

        // Full-screen "new power-up" moment the first time the player picks up coffee in the tutorial.
        private static void DrawPowerUp()
        {
            float t = (float)(Time.realtimeSinceStartupAsDouble - powerUpStart);
            float fade = Mathf.Clamp01(t / .2f);
            Fill(new Rect(0, 0, 1280, 720), new Color(0f, 0f, 0f, .75f * fade));

            Vector2 c = new Vector2(640f, 240f);
            // Warm glow behind the cup.
            float pop = EaseOutBack(Mathf.Clamp01(t / .45f));
            float breathe = 1f + .04f * Mathf.Sin(t * 4f);
            SoftDisk(c, 125f * pop * breathe, new Color(Amber.r, Amber.g, Amber.b, .16f));
            SoftDisk(c, 95f * pop * breathe, new Color(Amber.r, Amber.g, Amber.b, .28f));
            float size = 170f * pop;
            GameSymbols.Draw(new Rect(c.x - size / 2f, c.y - size / 2f, size, size), SymbolKind.Coffee, Cream);
            // Burst ring when the cup lands.
            if (t > .2f && t < .9f)
            {
                float w = (t - .2f) / .7f;
                CoffeePowerFx.DrawRing(c, Mathf.Lerp(80f, 330f, w), new Color(Amber.r, Amber.g, Amber.b, 1f - w));
            }

            float text = Mathf.Clamp01((t - .25f) / .3f);
            float slide = (1f - text) * 20f;
            GUI.Label(new Rect(0, 378 + slide, 1280, 30), "NEW POWER-UP", Style(22, new Color(Amber.r, Amber.g, Amber.b, text)));
            GUI.Label(new Rect(0, 405 + slide, 1280, 70), "COFFEE", Style(60, new Color(1f, 1f, 1f, text)));

            float cards = Mathf.Clamp01((t - .45f) / .3f);
            Perk(new Rect(290, 492 + (1f - cards) * 20f, 340, 74), "F", Amber, "Scan the next room", cards);
            Perk(new Rect(650, 492 + (1f - cards) * 20f, 340, 74), "+10s", new Color(.35f, .9f, .5f), "More time in missions", cards);
        }

        private static void Perk(Rect box, string badge, Color badgeColor, string text, float alpha)
        {
            Fill(box, new Color(Panel.r, Panel.g, Panel.b, .95f * alpha));
            Fill(new Rect(box.x, box.y, 4, box.height), new Color(badgeColor.r, badgeColor.g, badgeColor.b, alpha));
            Rect key = new Rect(box.x + 16, box.y + 13, 64, 48);
            Fill(key, new Color(badgeColor.r, badgeColor.g, badgeColor.b, alpha));
            GUI.Label(key, badge, Style(badge.Length > 1 ? 22 : 30, new Color(Dark.r, Dark.g, Dark.b, alpha)));
            GUIStyle label = Style(21, new Color(1f, 1f, 1f, alpha));
            label.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(key.xMax + 16, box.y, box.width - 100, box.height), text, label);
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        private static void DrawScan(GameManager game, Camera camera)
        {
            LevelZeroTutorial tutorial = game.GetComponent<LevelZeroTutorial>();
            if (tutorial == null || tutorial.watcher == null || tutorial.watcher.watchedDoor == null) return;
            Vector2 start = ScreenPoint(camera, game.player.transform.position);
            Vector2 door = ScreenPoint(camera, tutorial.watcher.watchedDoor.position);
            Vector2 target = ClampPoint(door + new Vector2(65, 0));
            start = ClampPoint(start + new Vector2(15, 16));
            float t = (float)(Time.unscaledTimeAsDouble % 2.8);
            float progress = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - .2f) / 1.1f));
            Vector2 cursor = Vector2.Lerp(start, target, progress);
            DottedLine(start, target, new Color(Cyan.r, Cyan.g, Cyan.b, .65f));
            Cursor(cursor);
            bool press = t >= 1.45f && t < 2.1f;
            Rect key = new Rect(Mathf.Clamp(target.x + 28, 30, 1200), Mathf.Clamp(target.y + 25, 155, 530), 54, 54);
            Fill(new Rect(key.x - 3, key.y - 3, key.width + 6, key.height + 6), Cyan);
            Fill(key, press ? Cyan : Dark);
            GUI.Label(key, "F", Style(32, press ? Dark : White));
        }

        private static void DrawNet(GameManager game)
        {
            float t = (float)((Time.realtimeSinceStartupAsDouble - netDemoStart) % 3.2d);
            t = Mathf.Max(0f, t);
            float aim = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - .15f) / .95f));
            bool clicked = t >= 1.18f && t < 1.58f;
            bool launch = t >= 1.20f;

            // Higher, smaller, cleaner inset that sits above the room play space.
            Rect box = new Rect(462, 96, 356, 114);
            Fill(new Rect(box.x - 2, box.y - 2, box.width + 4, box.height + 4), Cyan);
            Fill(box, Panel);
            GUI.Label(new Rect(box.x, box.y + 6, box.width, 24), "Net", Style(22, White));

            Vector2 player = new Vector2(box.x + 50f, box.y + 72f);
            Vector2 thief = new Vector2(box.x + box.width - 52f, box.y + 72f);
            Vector2 aimStart = player + new Vector2(22f, -4f);
            Vector2 cursor = Vector2.Lerp(aimStart, thief + new Vector2(-6f, -2f), aim);

            // Minimal scene: player, thief, one aim path, one cursor, one net.
            Disk(player, 13f, Cyan);
            Disk(thief, 13f, ThiefPink);
            DottedLine(player + new Vector2(16f, 0f), thief - new Vector2(16f, 0f), new Color(Cyan.r, Cyan.g, Cyan.b, .55f));
            Cursor(cursor);
            DrawMouse(new Vector2(cursor.x + 6f, box.y + 36f), clicked);

            if (launch)
            {
                float flight = Mathf.Clamp01((t - 1.2f) / .28f);
                Vector2 netPos = Vector2.Lerp(player, thief, flight);
                float size = Mathf.Lerp(8f, 18f, flight);
                DrawNetGrid(netPos, size, White);

                if (flight >= 1f)
                {
                    // Hold a single net on the thief instead of repeating or cluttering the room.
                    DrawNetGrid(thief, 18f, White);
                    float ring = 19f + 6f * Mathf.Sin(Mathf.Clamp01((t - 1.48f) / .6f) * Mathf.PI);
                    Ring(thief, ring, new Color(Cyan.r, Cyan.g, Cyan.b, .9f));
                }
            }
        }

        private static void DrawNetGrid(Vector2 center, float radius, Color color)
        {
            for (int i = -2; i <= 2; i++)
            {
                float offset = i * radius / 2f;
                Line(center + new Vector2(-radius, offset), center + new Vector2(radius, offset), 2, color);
                Line(center + new Vector2(offset, -radius), center + new Vector2(offset, radius), 2, color);
            }
        }

        // Smooth filled circle from a small generated texture (no stripes).
        private static Texture2D circle;
        private static void SoftDisk(Vector2 center, float radius, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (circle == null)
            {
                circle = new Texture2D(128, 128, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < 128; y++)
                    for (int x = 0; x < 128; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(64f, 64f));
                        circle.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(64f - d)));
                    }
                circle.Apply();
            }
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), circle);
            GUI.color = old;
        }

        private static void Disk(Vector2 center, float radius, Color color)
        {
            for (int y = -(int)radius; y <= (int)radius; y++)
            {
                float half = Mathf.Sqrt(Mathf.Max(0, radius * radius - y * y));
                Fill(new Rect(center.x - half, center.y + y, half * 2, 1.2f), color);
            }
        }

        private static Vector2 ScreenPoint(Camera camera, Vector3 point)
        {
            Vector3 p = camera.WorldToScreenPoint(point);
            return new Vector2(p.x * 1280f / Mathf.Max(1, Screen.width),
                (Screen.height - p.y) * 720f / Mathf.Max(1, Screen.height));
        }

        private static Vector2 ClampPoint(Vector2 p) => new Vector2(Mathf.Clamp(p.x, 20, 1260), Mathf.Clamp(p.y, 150, 570));

        private static GUIStyle Style(int size, Color color)
        {
            GUIStyle style = new GUIStyle(GUI.skin.label)
            { fontSize = size, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = color;
            return style;
        }

        private static void Fill(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void Line(Vector2 from, Vector2 to, float width, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Vector2 delta = to - from;
            if (delta.sqrMagnitude < .01f) return;
            Matrix4x4 old = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, from);
            Fill(new Rect(from.x, from.y - width / 2, delta.magnitude, width), color);
            GUI.matrix = old;
        }

        private static void DottedLine(Vector2 from, Vector2 to, Color color)
        {
            float length = Vector2.Distance(from, to);
            if (length < 1f) return;
            Vector2 direction = (to - from) / length;
            for (float d = 0; d < length; d += 17f)
                Line(from + direction * d, from + direction * Mathf.Min(d + 8f, length), 2f, color);
        }

        private static void Cursor(Vector2 p)
        {
            Vector2[] points = { p, p + new Vector2(0, 28), p + new Vector2(8, 20),
                p + new Vector2(14, 31), p + new Vector2(19, 29), p + new Vector2(12, 17),
                p + new Vector2(24, 17), p };
            for (int i = 0; i < points.Length - 1; i++) Line(points[i], points[i + 1], 5f, Dark);
            for (int i = 0; i < points.Length - 1; i++) Line(points[i], points[i + 1], 2.5f, White);
        }

        private static void DrawMouse(Vector2 center, bool click)
        {
            Rect body = new Rect(center.x - 15f, center.y - 22f, 30f, 44f);
            Fill(new Rect(body.x - 2f, body.y - 2f, body.width + 4f, body.height + 4f), White);
            Fill(body, Dark);
            Fill(new Rect(body.x + 2f, body.y + 2f, 11f, 18f), click ? Cyan : new Color(.24f, .31f, .37f));
            Fill(new Rect(body.x + 17f, body.y + 2f, 11f, 18f), new Color(.24f, .31f, .37f));
            Fill(new Rect(body.x + 14f, body.y, 2f, 21f), White);
            Fill(new Rect(body.x, body.y + 20f, body.width, 2f), White);
        }

        private static void Ring(Vector2 center, float radius, Color color)
        {
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f;
                float b = (i + 1) * Mathf.PI * 2f / 24f;
                Line(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius,
                    center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius, 2f, color);
            }
        }
    }
}
