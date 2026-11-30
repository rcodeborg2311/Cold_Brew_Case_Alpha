using UnityEngine;

namespace ColdBrewCase
{
    // Replaces the old brown square on every coffee pickup with a take-away coffee cup that looks like a power-up:
    //  - Shaded white cup, brown sleeve with a bean logo, dark lid with a sip hole, and rising steam.
    //  - Bounces like a game collectible (hop, squash on landing, shadow on the floor) inside a pulsing warm glow.
    //  - In Level 0 a bouncing arrow points at it until the player has picked up their first coffee.
    // Added at runtime by GameFeel, so no scene has to change. It follows the pickup's room visibility.
    [DefaultExecutionOrder(310)]
    public sealed class CoffeeLook : MonoBehaviour
    {
        private static readonly Color Glow = new Color(1f, .72f, .25f, .28f);
        private static readonly Color Cup = new Color(.97f, .95f, .9f);
        private static readonly Color CupShade = new Color(.82f, .79f, .73f);
        private static readonly Color Sleeve = new Color(.62f, .37f, .18f);
        private static readonly Color SleeveShade = new Color(.48f, .28f, .13f);
        private static readonly Color Lid = new Color(.2f, .12f, .08f);
        private static readonly Color LidShine = new Color(.42f, .28f, .2f);
        private static readonly Color Bean = new Color(.98f, .82f, .5f);
        private static readonly Color Arrow = new Color(1f, .76f, .26f);

        public Material material;
        private RoomVisibility visibility;
        private Transform cup;
        private GrayboxShape glow, ring, shadow, arrow;
        private GrayboxShape[] steam;
        private GrayboxShape[] parts;
        private CoffeeInventory inventory;
        private bool showArrow;
        private float seed;

        private void Start()
        {
            visibility = GetComponent<RoomVisibility>();
            if (visibility == null || visibility.visual == null) { enabled = false; return; }
            if (material == null) material = visibility.visual.material;
            CoffeePickup pickup = GetComponent<CoffeePickup>();
            inventory = pickup != null ? pickup.inventory : null;
            showArrow = LevelNavigation.IsLevelZero;
            seed = Random.value * 10f;

            shadow = Piece(transform, "Shadow", new Vector2(0f, -.34f), new Vector2(.42f, .12f), PrimitiveKind.Circle, new Color(0f, 0f, 0f, .35f), 17);
            glow = Piece(transform, "Glow", Vector2.zero, new Vector2(1.05f, 1.05f), PrimitiveKind.Circle, Glow, 18);
            ring = Piece(transform, "Ring", Vector2.zero, new Vector2(.8f, .8f), PrimitiveKind.Circle, new Color(1f, .85f, .5f, .22f), 19);
            cup = new GameObject("Cup").transform;
            cup.SetParent(transform, false);
            parts = new[]
            {
                // Cup body: lit left edge, shaded right edge, slightly narrower base.
                Piece(cup, "Base", new Vector2(0f, -.24f), new Vector2(.26f, .08f), PrimitiveKind.Box, CupShade, 21),
                Piece(cup, "Body", new Vector2(0f, -.04f), new Vector2(.34f, .38f), PrimitiveKind.Box, Cup, 21),
                Piece(cup, "Body Shade", new Vector2(.135f, -.04f), new Vector2(.07f, .38f), PrimitiveKind.Box, CupShade, 22),
                Piece(cup, "Body Shine", new Vector2(-.11f, .0f), new Vector2(.035f, .26f), PrimitiveKind.Box, Color.white, 22),
                // Cardboard sleeve with a coffee-bean logo.
                Piece(cup, "Sleeve", new Vector2(0f, -.06f), new Vector2(.37f, .15f), PrimitiveKind.Box, Sleeve, 23),
                Piece(cup, "Sleeve Shade", new Vector2(.15f, -.06f), new Vector2(.07f, .15f), PrimitiveKind.Box, SleeveShade, 24),
                Piece(cup, "Bean", new Vector2(0f, -.06f), new Vector2(.08f, .11f), PrimitiveKind.Circle, Bean, 25),
                Piece(cup, "Bean Line", new Vector2(0f, -.06f), new Vector2(.015f, .09f), PrimitiveKind.Box, Sleeve, 26),
                // Lid with a rim, a shine line and a sip hole.
                Piece(cup, "Lid", new Vector2(0f, .17f), new Vector2(.42f, .08f), PrimitiveKind.Box, Lid, 23),
                Piece(cup, "Lid Shine", new Vector2(-.04f, .195f), new Vector2(.3f, .015f), PrimitiveKind.Box, LidShine, 24),
                Piece(cup, "Lid Top", new Vector2(0f, .235f), new Vector2(.3f, .06f), PrimitiveKind.Box, Lid, 23),
                Piece(cup, "Sip Hole", new Vector2(.07f, .24f), new Vector2(.07f, .025f), PrimitiveKind.Box, new Color(.05f, .03f, .02f), 24),
            };
            steam = new GrayboxShape[3];
            for (int i = 0; i < steam.Length; i++)
                steam[i] = Piece(cup, "Steam" + i, Vector2.zero, new Vector2(.09f, .09f), PrimitiveKind.Circle, Color.white, 27);
            arrow = Piece(transform, "Arrow", new Vector2(0f, .85f), new Vector2(.3f, .22f), PrimitiveKind.Triangle, Arrow, 28);
            arrow.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
        }

        private GrayboxShape Piece(Transform parent, string name, Vector2 position, Vector2 size,
            PrimitiveKind kind, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            GrayboxShape shape = go.AddComponent<GrayboxShape>();
            shape.shape = kind;
            shape.material = material;
            shape.color = color;
            shape.sortingOrder = order;
            shape.Rebuild();
            return shape;
        }

        // Runs after RoomVisibility and VisualSymbol: copy their decision, then hide the old square.
        private void LateUpdate()
        {
            bool visible = visibility.visual.GetComponent<Renderer>().enabled;
            // Fetched every frame: VisualSymbol builds its icon parts in its own Start.
            foreach (Renderer r in visibility.visual.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

            float t = Time.time + seed;
            // Collectible bounce: hop up, squash a little when it lands.
            float hop = Mathf.Abs(Mathf.Sin(t * 3.2f));
            float squash = hop < .25f ? (1f - hop / .25f) * .12f : 0f;
            cup.localPosition = new Vector3(0f, hop * .14f - squash * .15f, 0f);
            cup.localScale = new Vector3(1f + squash, 1f - squash, 1f);
            shadow.transform.localScale = new Vector3(.42f - hop * .12f, .12f - hop * .03f, 1f);
            shadow.SetColor(new Color(0f, 0f, 0f, .35f - hop * .15f));

            float pulse = .5f + .5f * Mathf.Sin(t * 4f);
            glow.transform.localScale = Vector3.one * (.95f + .2f * pulse);
            glow.SetColor(new Color(Glow.r, Glow.g, Glow.b, .18f + .18f * pulse));
            float wave = (t * .9f) % 1f;
            ring.transform.localScale = Vector3.one * Mathf.Lerp(.5f, 1.3f, wave);
            ring.SetColor(new Color(1f, .85f, .5f, .35f * (1f - wave)));
            for (int i = 0; i < steam.Length; i++)
            {
                float k = (t * .8f + i / 3f) % 1f;
                steam[i].transform.localPosition = new Vector3((i - 1) * .08f + Mathf.Sin((t + i) * 5f) * .03f,
                    .3f + k * .32f, 0f);
                steam[i].transform.localScale = Vector3.one * Mathf.Lerp(.07f, .13f, k);
                steam[i].SetColor(new Color(1f, 1f, 1f, .65f * (1f - k)));
            }

            // Level 0 arrow, only until the first coffee has been picked up.
            if (showArrow && inventory != null && inventory.Count > 0) showArrow = false;
            arrow.transform.localPosition = new Vector3(0f, .85f + Mathf.Abs(Mathf.Sin(t * 4f)) * .18f, 0f);

            shadow.SetVisible(visible);
            glow.SetVisible(visible);
            ring.SetVisible(visible);
            arrow.SetVisible(visible && showArrow);
            foreach (GrayboxShape p in parts) p.SetVisible(visible);
            foreach (GrayboxShape s in steam) s.SetVisible(visible);
        }
    }
}
