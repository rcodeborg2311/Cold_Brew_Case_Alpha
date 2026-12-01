using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ColdBrewCase
{
    // Level 00 only: teach the trail, coffee scan, and net with freeze frames.
    // Coffee is a forced power-up lesson: picking it up shows a full-screen "new power-up" moment,
    // and the doorway out of the Street works the same way every time (also after being caught and reset):
    //  - No scan running: a glowing barrier blocks the doorway ("Grab the coffee first").
    //  - Holding a coffee at the doorway: the game pauses until the player presses F, which drinks it.
    //  - Scan running: the barrier drops, the guard looks away, and the player can walk through.
    public sealed class LevelZeroTutorial : MonoBehaviour
    {
        public GameManager game;
        public RoomManager rooms;
        public GuardController guard;
        public Transform coffee;
        public GuardController watcher;
        [Tooltip("How far the thief runs before the first freeze.")]
        public float thiefRunBeforeFreeze = 3f;

        [Header("Street freeze")]
        public string goalLabel = "Thief";
        public string footprintsLabel = "Trail";
        public string coffeeLabel = "Coffee";

        [Header("Doorway freeze")]
        public string scanLabel = "Scan";
        [Min(1f)] public float scanPromptDistance = 3f;

        [Header("Hideout freeze")]
        public string guardLabel = "Dodge";
        public string thiefLabel = "Net";

        [Header("Coffee gate")]
        public string gateNeedCoffee = "Grab the coffee first";
        public string gateDrink = "Press F to drink coffee";

        private Vector3 thiefStart;
        private bool streetShown, hideoutShown, powerUpShown, gateTried, gateClosed, guardShown;
        private GameObject gate;
        private Collider2D gateCollider;
        private GrayboxShape[] gateBeams;
        private float gateAmount;
        private GUIStyle gateStyle;
        private CoffeePickup practiceCup;
        private CoffeeInventory inventory;
        private HeatSightController heat;
        private ShakeController shake;

        private void Awake()
        {
            if (game == null) game = FindFirstObjectByType<GameManager>();
            if (rooms == null) rooms = FindFirstObjectByType<RoomManager>();
            foreach (GuardController candidate in FindObjectsByType<GuardController>(FindObjectsSortMode.None))
            {
                if (candidate.guardType == GuardType.DoorWatcher && watcher == null) watcher = candidate;
                if (candidate.guardType == GuardType.Patrol && guard == null) guard = candidate;
            }
            if (coffee == null)
            {
                CoffeePickup cup = FindFirstObjectByType<CoffeePickup>();
                if (cup != null) coffee = cup.transform;
            }
            if (coffee != null) practiceCup = coffee.GetComponent<CoffeePickup>();
            inventory = game.GetComponent<CoffeeInventory>();
            heat = game.GetComponent<HeatSightController>();
            shake = game.GetComponent<ShakeController>();
        }

        private void OnEnable()
        {
            rooms.CurrentChanged += OnRoom;
            if (inventory != null) inventory.Changed += OnCoffeeCount;
            if (heat != null) heat.CoffeeDrunk += OnScan;
        }

        private void OnDisable()
        {
            rooms.CurrentChanged -= OnRoom;
            if (inventory != null) inventory.Changed -= OnCoffeeCount;
            if (heat != null) heat.CoffeeDrunk -= OnScan;
        }

        // First scan: freeze and show the guard popup (the scan reveals the guard in the next room).
        private void OnScan(RoomId room, int remaining)
        {
            if (guardShown || game.State != RoundState.Playing) return;
            guardShown = true;
            Level00Presentation.ResetGuardPopup();
            GuardController target = watcher != null ? watcher : guard;
            Vector3 at = target != null ? target.transform.position : game.player.transform.position;
            game.ShowTip("Guard", "", new TipCallout(at, "Guard", TipSide.Above));
        }

        private int lastCoffeeCount;

        // First coffee pickup: freeze and show the power-up screen.
        // Any pickup in this tutorial also steadies the hands, so after being caught mid-scan
        // the player can scan again the moment they grab the coffee (no "Wait").
        private void OnCoffeeCount()
        {
            bool pickedUp = inventory.Count > lastCoffeeCount;
            lastCoffeeCount = inventory.Count;
            if (pickedUp && shake != null && shake.IsShaking) shake.Clear();

            if (powerUpShown || inventory.Count == 0 || game.State != RoundState.Playing) return;
            powerUpShown = true;
            Level00Presentation.ResetPowerUp();
            game.ShowTip("PowerUp", "", new TipCallout(game.player.transform.position, "", TipSide.Above));
        }


        // An invisible wall in the Street -> Corridor doorway with a pulsing amber barrier on top.
        // Built when the hunt starts, so the thief's opening run is never blocked.
        private void BuildGate()
        {
            GameObject north = GameObject.Find("Street Corridor Door North");
            GameObject south = GameObject.Find("Street Corridor Door South");
            Collider2D northWall = north != null ? north.GetComponentInChildren<Collider2D>() : null;
            Collider2D southWall = south != null ? south.GetComponentInChildren<Collider2D>() : null;
            Vector2 center;
            float height;
            if (northWall != null && southWall != null)
            {
                // The gap runs from the lower wall's top edge to the upper wall's bottom edge.
                float top = Mathf.Max(northWall.bounds.min.y, southWall.bounds.min.y);
                float bottom = Mathf.Min(northWall.bounds.max.y, southWall.bounds.max.y);
                height = Mathf.Max(.5f, top - bottom);
                center = new Vector2(northWall.bounds.center.x, (top + bottom) / 2f);
            }
            else if (watcher != null && watcher.watchedDoor != null)
            {
                center = watcher.watchedDoor.position;
                height = 2.5f;
            }
            else return;

            gate = new GameObject("Coffee Gate");
            gate.layer = north != null ? north.layer : LayerMask.NameToLayer("Walls");
            gate.transform.position = center;
            var box = gate.AddComponent<BoxCollider2D>();
            box.size = new Vector2(.35f, height + .2f);
            gateCollider = box;

            GrayboxShape any = game.player.GetComponentInChildren<GrayboxShape>();
            Material material = any != null ? any.material : null;
            gateBeams = new[]
            {
                GatePiece("Glow", new Vector2(.5f, height), new Color(1f, .76f, .26f, .25f), 30, material),
                GatePiece("Beam", new Vector2(.16f, height), new Color(1f, .76f, .26f, .7f), 31, material),
                GatePiece("Core", new Vector2(.05f, height), new Color(1f, .95f, .8f, .95f), 32, material),
            };
        }

        private GrayboxShape GatePiece(string name, Vector2 size, Color color, int order, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(gate.transform, false);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            GrayboxShape shape = go.AddComponent<GrayboxShape>();
            shape.shape = PrimitiveKind.Box;
            shape.material = material;
            shape.color = color;
            shape.sortingOrder = order;
            shape.Rebuild();
            return shape;
        }

        // Closed whenever no scan is running and the player is in the Street, so the guard can never
        // see them sneak in unscanned. Never closes on top of the player (that would shove them).
        private void UpdateGate()
        {
            if (gate == null) return;
            Vector2 player = game.player.transform.position;
            float gateX = gate.transform.position.x;
            bool want = !heat.Active && rooms.Current == RoomId.TrainingStart;
            // If the barrier has to close while the detective stands in the doorway (for example right after
            // being sent back by the guard), step them back into the Street first so they are not shoved.
            if (want && !gateClosed && Mathf.Abs(player.x - gateX) < .75f && player.x <= gateX)
                game.player.Teleport(new Vector2(gateX - 1.1f, player.y));
            gateClosed = want;
            gateCollider.enabled = gateClosed;

            // Slide the barrier up/down instead of popping.
            gateAmount = Mathf.MoveTowards(gateAmount, gateClosed ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            gate.transform.localScale = new Vector3(1f, Mathf.Max(.001f, gateAmount), 1f);
            float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 5f);
            gateBeams[0].SetColor(new Color(1f, .76f, .26f, (.15f + .2f * pulse) * gateAmount));
            gateBeams[1].SetColor(new Color(1f, .76f, .26f, (.55f + .3f * pulse) * gateAmount));
            gateBeams[2].SetVisible(false);
        }

        private void OnGUI()
        {
            if (gate == null || game == null || !game.CanMove || game.ShowingTip) return;
            Camera cam = game.hud != null && game.hud.worldCamera != null ? game.hud.worldCamera : Camera.main;
            if (cam == null) return;
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / 1280f, Screen.height / 720f, 1));

            bool hasCoffee = inventory != null && inventory.Count > 0;
            bool canScan = hasCoffee && heat != null && !heat.Active && (shake == null || !shake.IsShaking) &&
                rooms.Current == RoomId.TrainingStart;
            if (canScan)
            {
                // Right after picking up the coffee: show how to aim at the next room and press F.
                Level00Presentation.DrawAimBanner();
                Level00Presentation.DrawAimLesson(cam, game.player.transform.position, NextRoomAimPoint());
            }
            else if (gateClosed && !hasCoffee &&
                Vector2.Distance(game.player.transform.position, gate.transform.position) <= 3.5f)
            {
                DrawGatePill(cam, gateNeedCoffee);
            }
            GUI.matrix = old;
        }

        // A point just inside the Corridor, past the doorway, for the cursor to aim at.
        private Vector3 NextRoomAimPoint()
        {
            Vector2 door = gate.transform.position;
            RoomZone corridor = rooms.Get(RoomId.Corridor);
            if (corridor == null) return door;
            Vector2 into = (Vector2)corridor.transform.position - door;
            return into.sqrMagnitude < .01f ? door : door + into.normalized * Mathf.Min(2.5f, into.magnitude);
        }

        private void DrawGatePill(Camera cam, string text)
        {
            if (gateStyle == null)
                gateStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            Vector3 p = cam.WorldToScreenPoint(gate.transform.position);
            Vector2 at = new Vector2(p.x * 1280f / Screen.width, (Screen.height - p.y) * 720f / Screen.height);
            float width = gateStyle.CalcSize(new GUIContent(text)).x + 76f;
            Rect pill = new Rect(Mathf.Clamp(at.x - width / 2f, 10f, 1270f - width), Mathf.Clamp(at.y - 150f, 110f, 560f), width, 50f);
            if (Event.current.type == EventType.Repaint)
            {
                Color oldColor = GUI.color;
                GUI.color = new Color(1f, .76f, .26f);
                GUI.DrawTexture(new Rect(pill.x - 3f, pill.y - 3f, pill.width + 6f, pill.height + 6f), Texture2D.whiteTexture);
                GUI.color = new Color(.06f, .08f, .11f, .97f);
                GUI.DrawTexture(pill, Texture2D.whiteTexture);
                GUI.color = oldColor;
                GameSymbols.Draw(new Rect(pill.x + 12f, pill.y + 7f, 36f, 36f), SymbolKind.Coffee, new Color(1f, .76f, .26f));
            }
            gateStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(pill.x + 58f, pill.y, pill.width - 62f, pill.height), text, gateStyle);
        }

        private void Start() => thiefStart = game.thief.transform.position;

        private void Update()
        {
            UpdateGate();
            // Only one Enter in the tutorial: the "Follow" freeze frame. Skip the extra "Ready? START" screen.
            if (game.AwaitingHuntStart && !game.ShowingTip && !game.ShowingHowToPlay && !game.ManualPaused)
                game.ConfirmHuntStart();
            // CBC-L00-DOOR-FIX-v1
            // PlayerInputRouter handles the forced F prompt in the normal input callback.
            if (game.IsActionPaused) return;
            if (!gateTried && game.State == RoundState.Playing) { gateTried = true; BuildGate(); gateClosed = true; gateAmount = 1f; }
            if (game.State == RoundState.Opening)
            {
                if (streetShown) return;
                Vector3 thief = game.thief.transform.position;
                if (Vector2.Distance(thief, thiefStart) < thiefRunBeforeFreeze) return;
                streetShown = true;
                var callouts = new List<TipCallout>
                {
                    new TipCallout(thief, goalLabel, TipSide.Right),
                    new TipCallout(Vector3.Lerp(thiefStart, thief, .5f), footprintsLabel, TipSide.Below)
                };
                if (coffee != null && coffee.gameObject.activeInHierarchy)
                    callouts.Add(new TipCallout(coffee.position, coffeeLabel, TipSide.Right));
                game.ShowTip("Follow", "", callouts.ToArray());
                return;
            }

            if (game.State != RoundState.Playing || watcher == null || watcher.watchedDoor == null ||
                rooms.Current != RoomId.TrainingStart || inventory == null || heat == null) return;

            // A wrong scan or a failed entry must not permanently strand a practice player.
            // Reuse the original coffee pickup, at its original location, only in Level 00.
            if (!heat.Active && inventory.Count == 0 && practiceCup != null &&
                !practiceCup.gameObject.activeSelf)
                practiceCup.RestorePracticePickup();

            // Every time (not only the first) the player reaches the doorway holding coffee with no scan
            // running, pause until they press F. That also covers retries after being caught.
            if (game.ShowingTip || inventory.Count == 0 || heat.Active ||
                (shake != null && shake.IsShaking)) return;

            Vector3 door = watcher.watchedDoor.position;
            if (Vector2.Distance(game.player.transform.position, door) > scanPromptDistance) return;
            // Point to the entrance, not the hidden guard. The HUD animates aim + the F key.
            game.ShowTip("Scan", "", new TipCallout(door, scanLabel, TipSide.Above));
        }

        private void OnRoom(RoomId room)
        {
            if (hideoutShown || room != RoomId.TrainingHideout || game.State != RoundState.Playing) return;
            hideoutShown = true;
            var callouts = new List<TipCallout>();
            if (guard != null) callouts.Add(new TipCallout(guard.transform.position, guardLabel, TipSide.Below));
            if (game.thief != null)
                callouts.Add(new TipCallout(game.thief.transform.position, thiefLabel, TipSide.Above));
            // Always use the callout tutorial path so the HUD draws the animation.
            if (callouts.Count == 0)
                callouts.Add(new TipCallout(game.player.transform.position, "Net", TipSide.Above));
            Level00Presentation.ResetNetDemo();
            game.ShowTip("Net", "", callouts.ToArray());
        }
    }
}
