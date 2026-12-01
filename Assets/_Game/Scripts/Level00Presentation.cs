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
        private static double guardPopupStart;
        public static void ResetGuardPopup() => guardPopupStart = Time.realtimeSinceStartupAsDouble;
        private static readonly Color Danger = new Color(1f, .36f, .32f);

        public static string Hint(GameManager game, bool moved, bool thiefInRange,
            HeatSightController heat, ShakeController shake, CoffeeInventory coffee)
        {
            if (!moved) return "WASD";
            if (heat.Active) return "F  Stop";
            if (game.rooms.Current == RoomId.TrainingStart)
            {
                if (coffee.Count == 0) return "Coffee";
                if (shake.IsShaking) return "Wait";
                return "Aim at next room + F";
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
                // CBC-L00-DOOR-FIX-v1
                // The existing F button is sufficient; no animated lines across the room.
                PromptUI.Continue(650f, "AIM AT NEXT ROOM + PRESS", 560f, "F");
                return false;
            }
            if (game.TipTitle == "Guard")
            {
                DrawGuardPopup();
                return PromptUI.Continue(650f, "GOT IT");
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
            Perk(new Rect(290, 492 + (1f - cards) * 20f, 340, 74), "F", Amber, "Aim at a room, scan it", cards);
            Perk(new Rect(650, 492 + (1f - cards) * 20f, 340, 74), "+10s", new Color(.35f, .9f, .5f), "More time in missions", cards);
        }

        // Freeze-frame popup the first time the player scans: the scan shows a guard, evade them.
        // Lighter dimming than the coffee screen so the highlighted guard stays visible behind it.
        private static void DrawGuardPopup()
        {
            float t = (float)(Time.realtimeSinceStartupAsDouble - guardPopupStart);
            float fade = Mathf.Clamp01(t / .2f);
            Fill(new Rect(0, 0, 1280, 720), new Color(0f, 0f, 0f, .45f * fade));

            Rect card = new Rect(290, 318 + (1f - fade) * 20f, 700, 290);
            Fill(new Rect(card.x - 3, card.y - 3, card.width + 6, card.height + 6), new Color(Danger.r, Danger.g, Danger.b, fade));
            Fill(card, new Color(Dark.r, Dark.g, Dark.b, .97f * fade));

            // Simple guard icon: body + view cone.
            Vector2 icon = new Vector2(card.x + 70, card.y + 62);
            float pop = EaseOutBack(Mathf.Clamp01(t / .45f));
            for (int i = -6; i <= 6; i++)
            {
                float a = i * 4.5f * Mathf.Deg2Rad;
                Line(icon, icon + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 62f * pop, 3f,
                    new Color(Amber.r, Amber.g, Amber.b, .4f * fade));
            }
            SoftDisk(icon, 20f * pop, new Color(Danger.r, Danger.g, Danger.b, fade));
            SoftDisk(icon, 9f * pop, new Color(Cream.r, Cream.g, Cream.b, fade));

            GUIStyle head = Style(20, new Color(Danger.r, Danger.g, Danger.b, fade));
            head.alignment = TextAnchor.MiddleLeft;
            GUIStyle big = Style(44, new Color(1f, 1f, 1f, fade));
            big.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(card.x + 160, card.y + 16, 500, 28), "WATCH OUT", head);
            GUI.Label(new Rect(card.x + 160, card.y + 42, 520, 52), "EVADE THE GUARD", big);

            float cards = Mathf.Clamp01((t - .3f) / .3f);
            Perk(new Rect(card.x + 20, card.y + 120 + (1f - cards) * 14f, 320, 96), "!", Danger,
                "Stay out of their yellow view cone", cards);
            Perk(new Rect(card.x + 360, card.y + 120 + (1f - cards) * 14f, 320, 96), "GO", Amber,
                "Sneak past while they look away", cards);

            // Time penalty warning for the real (timed) levels.
            float warn = Mathf.Clamp01((t - .55f) / .3f);
            Rect strip = new Rect(card.x + 20, card.y + 230, 660, 44);
            Fill(strip, new Color(Danger.r, Danger.g, Danger.b, .18f * warn));
            Fill(new Rect(strip.x, strip.y, 4, strip.height), new Color(Danger.r, Danger.g, Danger.b, warn));
            GameSymbols.Draw(new Rect(strip.x + 14, strip.y + 7, 30, 30), SymbolKind.Clock, new Color(Danger.r, Danger.g, Danger.b, warn));
            GUIStyle penalty = Style(20, new Color(1f, 1f, 1f, warn));
            penalty.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(strip.x + 56, strip.y, strip.width - 64, strip.height),
                "From the next level on, getting caught costs you 10 seconds", penalty);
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
            label.wordWrap = true;
            GUI.Label(new Rect(key.xMax + 16, box.y, box.width - 100, box.height), text, label);
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        // Coffee-in-hand lesson: a ghost cursor glides from the detective into the next room,
        // then the F key "presses". Uses the HUD's 1280 x 720 IMGUI coordinates.
        public static void DrawAimLesson(Camera camera, Vector3 playerWorld, Vector3 nextRoomWorld)
        {
            if (camera == null) return;
            Vector2 start = ClampPoint(ScreenPoint(camera, playerWorld) + new Vector2(15, 16));
            Vector2 target = ClampPoint(ScreenPoint(camera, nextRoomWorld));
            float t = (float)(Time.unscaledTimeAsDouble % 2.6);
            float progress = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - .2f) / 1.0f));
            DottedLine(start, target, new Color(Cyan.r, Cyan.g, Cyan.b, .45f));
            Ring(target, 26f + 4f * Mathf.Sin(Time.unscaledTime * 5f), new Color(Cyan.r, Cyan.g, Cyan.b, .8f));
            Cursor(Vector2.Lerp(start, target, progress));

            bool press = t >= 1.35f && t < 2.0f;
            Rect key = new Rect(Mathf.Clamp(target.x + 30, 30, 1200), Mathf.Clamp(target.y + 22, 155, 530), 54, 54);
            if (press) key.y += 3f;
            Fill(new Rect(key.x - 2, key.y - 2, key.width + 4, key.height + 4), press ? White : Amber);
            Fill(key, press ? Amber : Dark);
            GUI.Label(key, "F", Style(30, press ? Dark : Amber));
        }

        // Banner under the top HUD bar: "Aim your cursor at the next room, then press F".
        public static void DrawAimBanner()
        {
            const string text = "Aim your cursor at the next room, then press";
            GUIStyle label = Style(22, White);
            float textWidth = label.CalcSize(new GUIContent(text)).x;
            float width = 58f + textWidth + 14f + 44f + 18f;
            Rect pill = new Rect(640f - width / 2f, 104f, width, 52f);
            Fill(new Rect(pill.x - 3, pill.y - 3, pill.width + 6, pill.height + 6), Amber);
            Fill(pill, Panel);
            GameSymbols.Draw(new Rect(pill.x + 12, pill.y + 8, 36, 36), SymbolKind.Coffee, Amber);
            GUI.Label(new Rect(pill.x + 58, pill.y, textWidth, pill.height), text, label);
            float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 5f);
            Rect key = new Rect(pill.x + 58 + textWidth + 14, pill.y + 6, 40, 40);
            Fill(key, Color.Lerp(Amber, White, pulse * .35f));
            GUI.Label(key, "F", Style(24, Dark));
        }

        private static void DrawNet(GameManager game)
        {
            float t = Mathf.Max(0f, (float)((Time.realtimeSinceStartupAsDouble - netDemoStart) % 3.2d));
            float aim = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - .2f) / .95f));
            bool clicked = t >= 1.2f && t < 1.55f;

            // Compact demo in the original high inset. No aim trail, rotated
            // strokes, traveling grid, or duplicate nets on the game world.
            Rect box = new Rect(462, 96, 356, 114);
            Fill(box, Panel);
            Fill(new Rect(box.x, box.y, box.width, 2f), Cyan);
            GUI.Label(new Rect(box.x, box.y + 5f, box.width, 24f), "Net", Style(22, White));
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
