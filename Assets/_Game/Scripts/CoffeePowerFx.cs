using UnityEngine;

namespace ColdBrewCase
{
    // Makes coffee feel like a power-up in every level:
    //  - Pick up: a warm ring bursts from the detective and "+1 COFFEE" floats up.
    //  - Drink (F): screen flash, two shockwaves, a quick camera kick and a big "SCAN!" stamp.
    //  - While the scan runs: the screen edges glow amber so the player knows the power is on.
    // Added at runtime by GameFeel. Uses unscaled time so it still animates during freeze frames.
    [DefaultExecutionOrder(320)]
    public sealed class CoffeePowerFx : MonoBehaviour
    {
        private static readonly Color Amber = new Color(1f, .76f, .26f);
        private const float KickSeconds = .22f, KickStrength = .14f;

        private GameManager game;
        private HeatSightController heat;
        private CoffeeInventory inventory;
        private Camera worldCamera;
        private Transform cameraTransform;
        private float drankAt = -10f, pickedAt = -10f;
        private int lastCount;
        private GUIStyle stampStyle, popStyle;

        private void Start()
        {
            game = FindFirstObjectByType<GameManager>();
            if (game == null) { enabled = false; return; }
            heat = game.GetComponent<HeatSightController>();
            inventory = game.GetComponent<CoffeeInventory>();
            CameraFollow follow = FindFirstObjectByType<CameraFollow>();
            worldCamera = follow != null && follow.worldCamera != null ? follow.worldCamera : Camera.main;
            cameraTransform = follow != null ? follow.transform : worldCamera != null ? worldCamera.transform : null;
            if (heat != null) heat.CoffeeDrunk += OnDrunk;
            if (inventory != null) { lastCount = inventory.Count; inventory.Changed += OnInventory; }
        }

        private void OnDestroy()
        {
            if (heat != null) heat.CoffeeDrunk -= OnDrunk;
            if (inventory != null) inventory.Changed -= OnInventory;
        }

        private void OnDrunk(RoomId room, int left) => drankAt = Time.unscaledTime;

        private void OnInventory()
        {
            if (inventory.Count > lastCount) pickedAt = Time.unscaledTime;
            lastCount = inventory.Count;
        }

        // After CameraFollow (100) and GameFeel (300) have placed the camera.
        private void LateUpdate()
        {
            float t = Time.unscaledTime - drankAt;
            if (cameraTransform == null || t >= KickSeconds) return;
            cameraTransform.position += (Vector3)(Random.insideUnitCircle * KickStrength * (1f - t / KickSeconds));
        }

        private void OnGUI()
        {
            if (game == null || worldCamera == null) return;
            if (stampStyle == null)
            {
                stampStyle = new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                popStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / 1280f, Screen.height / 720f, 1));
            Vector2 player = ScreenPoint(game.player.transform.position);

            if (heat != null && heat.Active) DrawScanGlow();
            DrawPickup(player, Time.unscaledTime - pickedAt);
            DrawDrink(player, Time.unscaledTime - drankAt);
            GUI.matrix = old;
        }

        private void DrawPickup(Vector2 player, float t)
        {
            if (t < 0f || t > 1.1f) return;
            float wave = Mathf.Clamp01(t / .45f);
            Ring(player, Mathf.Lerp(20f, 110f, wave), 4f, new Color(Amber.r, Amber.g, Amber.b, 1f - wave));
            float alpha = Mathf.Clamp01((1.1f - t) / .35f);
            Rect r = new Rect(player.x - 150f, player.y - 70f - t * 45f, 300f, 40f);
            Text(r, "+1 COFFEE", popStyle, new Color(Amber.r, Amber.g, Amber.b, alpha));
        }

        private void DrawDrink(Vector2 player, float t)
        {
            if (t < 0f || t > 1.3f) return;
            // Warm flash.
            if (t < .25f) Fill(new Rect(0, 0, 1280, 720), new Color(1f, .9f, .65f, .45f * (1f - t / .25f)));
            // Two shockwaves, the second slightly behind the first.
            for (int i = 0; i < 2; i++)
            {
                float w = Mathf.Clamp01((t - i * .12f) / .6f);
                if (w <= 0f || w >= 1f) continue;
                Ring(player, Mathf.Lerp(30f, 760f, w), 8f * (1f - w) + 2f, new Color(Amber.r, Amber.g, Amber.b, .9f * (1f - w)));
            }
            // "SCAN!" stamp: slams in big, settles, fades.
            float scale = t < .15f ? Mathf.Lerp(1.9f, 1f, t / .15f) : 1f;
            float alpha = t > .9f ? Mathf.Clamp01((1.3f - t) / .4f) : 1f;
            Vector2 pivot = new Vector2(640f, Mathf.Clamp(player.y - 120f, 150f, 520f));
            Matrix4x4 old = GUI.matrix;
            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), pivot);
            Rect r = new Rect(pivot.x - 300f, pivot.y - 50f, 600f, 100f);
            Text(new Rect(r.x + 4f, r.y + 4f, r.width, r.height), "SCAN!", stampStyle, new Color(0f, 0f, 0f, .7f * alpha));
            Text(r, "SCAN!", stampStyle, new Color(Amber.r, Amber.g, Amber.b, alpha));
            GUI.matrix = old;
        }

        private void DrawScanGlow()
        {
            float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 6f);
            for (int i = 0; i < 4; i++)
            {
                float size = 10f + i * 10f;
                Color c = new Color(Amber.r, Amber.g, Amber.b, (.1f + .08f * pulse) * (1f - i / 4f));
                Fill(new Rect(0, 0, 1280, size), c);
                Fill(new Rect(0, 720 - size, 1280, size), c);
                Fill(new Rect(0, 0, size, 720), c);
                Fill(new Rect(1280 - size, 0, size, 720), c);
            }
        }

        private Vector2 ScreenPoint(Vector3 world)
        {
            Vector3 p = worldCamera.WorldToScreenPoint(world);
            return new Vector2(p.x * 1280f / Mathf.Max(1, Screen.width), (Screen.height - p.y) * 720f / Mathf.Max(1, Screen.height));
        }

        private static void Text(Rect rect, string text, GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        private static void Fill(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        // A smooth ring drawn from one generated texture: no rotated pieces, so no stray lines.
        private static Texture2D ringTexture;
        private static void Ring(Vector2 center, float radius, float width, Color color) => DrawRing(center, radius, color);

        public static void DrawRing(Vector2 center, float radius, Color color)
        {
            if (Event.current.type != EventType.Repaint || radius <= 0f) return;
            if (ringTexture == null)
            {
                const int size = 256;
                ringTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(size / 2f, size / 2f));
                        float a = Mathf.Clamp01(size / 2f - d) * Mathf.Clamp01(d - (size / 2f - 7f));
                        ringTexture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                ringTexture.Apply();
            }
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), ringTexture);
            GUI.color = old;
        }
    }
}
