using UnityEngine;

namespace ColdBrewCase
{
    // One bright "ENTER  CONTINUE" button used by every pause screen, so players always see how to move on.
    // Drawn in the HUD's 1280 x 720 IMGUI space. Returns true when the button is clicked.
    public static class PromptUI
    {
        private static readonly Color Amber = new Color(1f, .76f, .26f);
        private static readonly Color AmberHot = new Color(1f, .86f, .45f);
        private static readonly Color Ink = new Color(.07f, .07f, .09f);
        private static GUIStyle keyStyle, wordStyle;

        public static bool Continue(float centerY, string word = "CONTINUE", float width = 380f, string keyName = "ENTER")
        {
            Styles();
            float t = Time.realtimeSinceStartup;
            float pulse = .5f + .5f * Mathf.Sin(t * 5f);
            Rect box = new Rect(640f - width / 2f, centerY - 32f, width, 64f);
            bool hover = box.Contains(Event.current.mousePosition);

            // Soft pulsing glow around the button, then a dark backing strip for contrast on any floor.
            float grow = 6f + 6f * pulse;
            Fill(new Rect(box.x - grow, box.y - grow, box.width + grow * 2f, box.height + grow * 2f),
                new Color(Amber.r, Amber.g, Amber.b, .18f + .2f * pulse));
            Fill(new Rect(box.x - 3f, box.y - 3f, box.width + 6f, box.height + 6f), Ink);
            Fill(box, hover ? AmberHot : Amber);

            // White key cap with a drop shadow, like a real keyboard key.
            Rect key = new Rect(box.x + 14f, box.y + 11f, 118f, 42f);
            float press = (t % 1.6f) < .18f ? 3f : 0f;
            Fill(new Rect(key.x, key.y + 4f, key.width, key.height), new Color(.55f, .4f, .12f));
            Rect cap = new Rect(key.x, key.y + press, key.width, key.height);
            Fill(cap, Color.white);
            GUI.Label(cap, keyName, keyStyle);
            GUI.Label(new Rect(key.xMax + 6f, box.y, box.xMax - key.xMax - 12f, box.height), word, wordStyle);

            return GUI.Button(box, GUIContent.none, GUIStyle.none);
        }

        private static void Styles()
        {
            if (keyStyle != null) return;
            keyStyle = new GUIStyle(GUI.skin.label)
            { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            keyStyle.normal.textColor = Ink;
            wordStyle = new GUIStyle(GUI.skin.label)
            { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            wordStyle.normal.textColor = Ink;
        }

        private static void Fill(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
