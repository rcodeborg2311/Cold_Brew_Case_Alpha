using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColdBrewCase
{
    // Visual polish for every level. Installs itself when a level scene loads
    // (any scene with a GameManager), so no scene needs to be edited by hand.
    //  - Detective: cyan face, white outline, brown fedora and a magnifying glass.
    //  - Thief: red body, dark outline, black beanie, eye mask and a coffee bag, so the two never look alike.
    //  - Guards: police officers in blue with a peaked cap and gold badges.
    //  - Coffee pickups: take-away cup look (CoffeeLook) and power-up effects (CoffeePowerFx).
    //  - Thief leaves faint footprints that fade after a few seconds.
    //  - Catch celebration: slow motion, screen shake and a big "THIEF CAUGHT!" pop (the player won, not got caught).
    [DefaultExecutionOrder(300)]
    public sealed class GameFeel : MonoBehaviour
    {
        private static readonly Color PlayerColor = new Color(.2f, .95f, 1f);
        private static readonly Color ThiefColor = new Color(1f, .35f, .45f);
        private static readonly Color BagColor = new Color(.55f, .33f, .18f);
        private static readonly Color PrintColor = new Color(1f, .55f, .6f, .55f);

        private const float PrintSpacing = .45f;
        private const float PrintFadeSeconds = 3f;
        private const int MaxPrints = 40;
        private const float SlowMoSeconds = .7f;
        private const float SlowMoScale = .2f;
        private const float ShakeSeconds = .45f;
        private const float ShakeStrength = .25f;
        private const float PopSeconds = 1.6f;

        private GameManager game;
        private Transform cameraTransform;
        private Material material;

        private static readonly Color Ink = new Color(.08f, .08f, .11f);
        private static readonly Color HatColor = new Color(.36f, .23f, .14f);
        private static readonly Color HatBand = new Color(.95f, .85f, .6f);
        private static readonly Color Lens = new Color(.78f, .95f, 1f);
        private static readonly Color Beanie = new Color(.13f, .13f, .17f);
        private static readonly Color BeanieBand = new Color(.3f, .3f, .36f);
        private static readonly Color PoliceBlue = new Color(.22f, .4f, .9f);
        private static readonly Color PoliceNavy = new Color(.08f, .13f, .32f);
        private static readonly Color Gold = new Color(1f, .82f, .25f);

        // Extra pieces drawn on a character. They copy the body's visibility and stay layered relative to it.
        private sealed class Outfit
        {
            public readonly MeshRenderer body;
            public readonly List<GrayboxShape> pieces = new List<GrayboxShape>();
            public readonly List<int> offsets = new List<int>();
            public Outfit(MeshRenderer body) { this.body = body; }
            public GrayboxShape Add(GrayboxShape piece, int offset) { pieces.Add(piece); offsets.Add(offset); return piece; }
        }
        private readonly List<Outfit> outfits = new List<Outfit>();

        private struct Print { public GrayboxShape shape; public float bornAt; }
        private readonly List<Print> prints = new List<Print>();
        private Vector2 lastPrintAt;
        private bool leftFoot;

        private float celebrateStart = -1f;
        private GUIStyle popStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Time.timeScale = 1f;
            if (FindFirstObjectByType<GameManager>() == null) return;
            if (FindFirstObjectByType<GameFeel>() != null) return;
            new GameObject("GameFeel").AddComponent<GameFeel>();
        }

        private void Start()
        {
            game = FindFirstObjectByType<GameManager>();
            if (game == null || game.player == null || game.thief == null) { enabled = false; return; }
            CameraFollow follow = FindFirstObjectByType<CameraFollow>();
            cameraTransform = follow != null ? follow.transform : Camera.main != null ? Camera.main.transform : null;

            GrayboxShape playerShape = FindNormal(game.player.transform);
            GrayboxShape thiefShape = FindNormal(game.thief.transform);
            if (playerShape != null) material = playerShape.material;
            if (material == null && thiefShape != null) material = thiefShape.material;

            if (playerShape != null)
            {
                playerShape.SetColor(PlayerColor);
                DressDetective(game.player.transform, playerShape);
            }
            // Every thief (Level 4 has two) gets the burglar look; the main one also turns red.
            foreach (ThiefController thief in FindObjectsByType<ThiefController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                GrayboxShape body = FindNormal(thief.transform);
                if (body == null) continue;
                if (thief == game.thief) body.SetColor(ThiefColor);
                DressThief(thief.transform, body);
            }

            // Guards become police officers: blue uniform, police cap and a gold badge.
            foreach (GuardController guard in FindObjectsByType<GuardController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                GrayboxShape body = FindNormal(guard.transform);
                if (body == null) continue;
                body.SetColor(PoliceBlue);
                DressPolice(guard.transform, body);
            }

            // Coffee pickups get the new take-away cup look, and coffee gets power-up effects.
            foreach (CoffeePickup cup in FindObjectsByType<CoffeePickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (cup.GetComponent<CoffeeLook>() == null) cup.gameObject.AddComponent<CoffeeLook>().material = material;
            if (GetComponent<CoffeePowerFx>() == null) gameObject.AddComponent<CoffeePowerFx>();

            lastPrintAt = game.thief.transform.position;
            game.RoundEnded += OnRoundEnded;
        }

        // Detective: cyan face with a white outline, brown fedora and a magnifying glass.
        private void DressDetective(Transform root, GrayboxShape body)
        {
            var dress = new Outfit(body.GetComponent<MeshRenderer>());
            dress.Add(Piece(root, "Outline", Vector2.zero, new Vector2(.82f, .82f), PrimitiveKind.Circle, Color.white, 0), -1);
            dress.Add(Piece(root, "Eye L", new Vector2(-.1f, .01f), new Vector2(.09f, .11f), PrimitiveKind.Circle, Ink, 0), 1);
            dress.Add(Piece(root, "Eye R", new Vector2(.1f, .01f), new Vector2(.09f, .11f), PrimitiveKind.Circle, Ink, 0), 1);
            dress.Add(Piece(root, "Hat Brim", new Vector2(0f, .2f), new Vector2(.9f, .1f), PrimitiveKind.Box, HatColor, 0), 2);
            dress.Add(Piece(root, "Hat Crown", new Vector2(0f, .33f), new Vector2(.48f, .22f), PrimitiveKind.Box, HatColor, 0), 2);
            dress.Add(Piece(root, "Hat Band", new Vector2(0f, .26f), new Vector2(.48f, .06f), PrimitiveKind.Box, HatBand, 0), 3);
            dress.Add(Piece(root, "Glass Handle", new Vector2(.45f, -.31f), new Vector2(.07f, .2f), PrimitiveKind.Box, HatColor, 0), 2)
                .transform.localRotation = Quaternion.Euler(0, 0, 40f);
            dress.Add(Piece(root, "Glass Rim", new Vector2(.36f, -.2f), new Vector2(.27f, .27f), PrimitiveKind.Circle, Ink, 0), 3);
            dress.Add(Piece(root, "Glass Lens", new Vector2(.36f, -.2f), new Vector2(.18f, .18f), PrimitiveKind.Circle, Lens, 0), 4);
            outfits.Add(dress);
        }

        // Thief: red body with a dark outline, black beanie, eye mask and a coffee bag.
        private void DressThief(Transform root, GrayboxShape body)
        {
            var dress = new Outfit(body.GetComponent<MeshRenderer>());
            dress.Add(Piece(root, "Outline", Vector2.zero, new Vector2(.82f, .82f), PrimitiveKind.Circle, Ink, 0), -1);
            dress.Add(Piece(root, "Beanie", new Vector2(0f, .22f), new Vector2(.62f, .4f), PrimitiveKind.Circle, Beanie, 0), 1);
            dress.Add(Piece(root, "Beanie Pom", new Vector2(0f, .43f), new Vector2(.15f, .15f), PrimitiveKind.Circle, Beanie, 0), 1);
            dress.Add(Piece(root, "Beanie Band", new Vector2(0f, .12f), new Vector2(.6f, .08f), PrimitiveKind.Box, BeanieBand, 0), 2);
            dress.Add(Piece(root, "Mask", new Vector2(0f, -.01f), new Vector2(.72f, .15f), PrimitiveKind.Box, Ink, 0), 3);
            dress.Add(Piece(root, "Mask Eye L", new Vector2(-.13f, -.01f), new Vector2(.11f, .09f), PrimitiveKind.Circle, Color.white, 0), 4);
            dress.Add(Piece(root, "Mask Eye R", new Vector2(.13f, -.01f), new Vector2(.11f, .09f), PrimitiveKind.Circle, Color.white, 0), 4);
            dress.Add(Piece(root, "Bag", new Vector2(.38f, -.16f), new Vector2(.28f, .32f), PrimitiveKind.Box, BagColor, 0), 1);
            dress.Add(Piece(root, "BagTop", new Vector2(.38f, .02f), new Vector2(.2f, .07f), PrimitiveKind.Box, new Color(.35f, .2f, .1f), 0), 2);
            dress.Add(Piece(root, "Bean", new Vector2(.38f, -.16f), new Vector2(.12f, .16f), PrimitiveKind.Circle, new Color(.95f, .85f, .7f), 0), 2);
            outfits.Add(dress);
        }

        // Police guard: blue body, dark outline, peaked cap with a gold badge, and a badge on the chest.
        private void DressPolice(Transform root, GrayboxShape body)
        {
            var dress = new Outfit(body.GetComponent<MeshRenderer>());
            dress.Add(Piece(root, "Outline", Vector2.zero, new Vector2(.82f, .82f), PrimitiveKind.Circle, PoliceNavy, 0), -1);
            dress.Add(Piece(root, "Eye L", new Vector2(-.1f, .0f), new Vector2(.09f, .11f), PrimitiveKind.Circle, Color.white, 0), 1);
            dress.Add(Piece(root, "Eye R", new Vector2(.1f, .0f), new Vector2(.09f, .11f), PrimitiveKind.Circle, Color.white, 0), 1);
            dress.Add(Piece(root, "Pupil L", new Vector2(-.1f, -.01f), new Vector2(.045f, .06f), PrimitiveKind.Circle, Ink, 0), 2);
            dress.Add(Piece(root, "Pupil R", new Vector2(.1f, -.01f), new Vector2(.045f, .06f), PrimitiveKind.Circle, Ink, 0), 2);
            dress.Add(Piece(root, "Cap", new Vector2(0f, .3f), new Vector2(.6f, .22f), PrimitiveKind.Box, PoliceNavy, 0), 3);
            dress.Add(Piece(root, "Cap Band", new Vector2(0f, .22f), new Vector2(.6f, .05f), PrimitiveKind.Box, Ink, 0), 4);
            dress.Add(Piece(root, "Cap Visor", new Vector2(0f, .17f), new Vector2(.7f, .07f), PrimitiveKind.Box, Ink, 0), 4);
            dress.Add(Piece(root, "Cap Badge", new Vector2(0f, .31f), new Vector2(.13f, .13f), PrimitiveKind.Circle, Gold, 0), 5);
            dress.Add(Piece(root, "Chest Badge", new Vector2(.15f, -.18f), new Vector2(.12f, .12f), PrimitiveKind.Circle, Gold, 0), 2);
            outfits.Add(dress);
        }

        private static GrayboxShape FindNormal(Transform root)
        {
            Transform normal = root.Find("Normal");
            return normal != null ? normal.GetComponent<GrayboxShape>() : root.GetComponentInChildren<GrayboxShape>();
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

        private void OnRoundEnded()
        {
            if (game.State != RoundState.Won) return;
            celebrateStart = Time.unscaledTime;
            Time.timeScale = SlowMoScale;
        }

        private void Update()
        {
            if (game == null) return;
            UpdatePrints();
            if (celebrateStart >= 0f && Time.unscaledTime - celebrateStart > SlowMoSeconds && Time.timeScale != 1f)
                Time.timeScale = 1f;
        }

        private void LateUpdate()
        {
            if (game == null) return;
            // Extra pieces follow the visibility and draw order of the body they belong to.
            foreach (Outfit dress in outfits)
            {
                if (dress.body == null) continue;
                for (int i = 0; i < dress.pieces.Count; i++)
                {
                    GrayboxShape piece = dress.pieces[i];
                    if (piece == null) continue;
                    piece.SetVisible(dress.body.enabled);
                    MeshRenderer r = piece.GetComponent<MeshRenderer>();
                    r.sortingOrder = dress.body.sortingOrder + dress.offsets[i];
                }
            }

            // Screen shake runs after CameraFollow has placed the camera this frame.
            if (cameraTransform != null && celebrateStart >= 0f)
            {
                float t = Time.unscaledTime - celebrateStart;
                if (t < ShakeSeconds)
                {
                    float strength = ShakeStrength * (1f - t / ShakeSeconds);
                    cameraTransform.position += (Vector3)(Random.insideUnitCircle * strength);
                }
            }
        }

        private void UpdatePrints()
        {
            Vector2 at = game.thief.transform.position;
            bool canSee = game.thief.NormalVisible && game.State != RoundState.Won;
            if (!canSee) lastPrintAt = at;
            else if (Vector2.Distance(at, lastPrintAt) >= PrintSpacing)
            {
                Vector2 dir = (at - lastPrintAt).normalized;
                Vector2 side = new Vector2(-dir.y, dir.x) * (leftFoot ? .1f : -.1f);
                leftFoot = !leftFoot;
                AddPrint(at + side, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                lastPrintAt = at;
            }

            for (int i = prints.Count - 1; i >= 0; i--)
            {
                Print p = prints[i];
                float age = Time.time - p.bornAt;
                if (age >= PrintFadeSeconds || p.shape == null)
                {
                    if (p.shape != null) Destroy(p.shape.gameObject);
                    prints.RemoveAt(i);
                    continue;
                }
                Color c = PrintColor;
                c.a *= 1f - age / PrintFadeSeconds;
                p.shape.SetColor(c);
            }
        }

        private void AddPrint(Vector2 position, float angle)
        {
            if (prints.Count >= MaxPrints)
            {
                if (prints[0].shape != null) Destroy(prints[0].shape.gameObject);
                prints.RemoveAt(0);
            }
            GrayboxShape shape = Piece(null, "ThiefPrint", position, new Vector2(.1f, .17f),
                PrimitiveKind.Circle, PrintColor, 5);
            shape.transform.rotation = Quaternion.Euler(0, 0, angle);
            prints.Add(new Print { shape = shape, bornAt = Time.time });
        }

        private void OnGUI()
        {
            if (celebrateStart < 0f) return;
            float t = Time.unscaledTime - celebrateStart;
            if (t > PopSeconds) return;
            if (popStyle == null)
            {
                popStyle = new GUIStyle(GUI.skin.label) { fontSize = 72, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity,
                new Vector3(Screen.width / 1280f, Screen.height / 720f, 1));
            // Pop in big, settle, then fade out.
            float scale = t < .18f ? Mathf.Lerp(1.6f, 1f, t / .18f) : 1f;
            float alpha = t > PopSeconds - .4f ? (PopSeconds - t) / .4f : 1f;
            Vector2 pivot = new Vector2(640f, 160f);
            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), pivot);
            popStyle.normal.textColor = new Color(0f, 0f, 0f, .6f * alpha);
            GUI.Label(new Rect(193f, 113f, 900f, 100f), "THIEF CAUGHT!", popStyle);
            popStyle.normal.textColor = new Color(.35f, 1f, .5f, alpha);
            GUI.Label(new Rect(190f, 110f, 900f, 100f), "THIEF CAUGHT!", popStyle);
            GUI.matrix = old;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (game != null) game.RoundEnded -= OnRoundEnded;
            foreach (Print p in prints) if (p.shape != null) Destroy(p.shape.gameObject);
            prints.Clear();
        }
    }
}
