using System.Collections.Generic;
using UnityEngine;

namespace ColdBrewCase
{
    /// <summary>
    /// Level 3: one thief hides in a random room. He can break out when the detective corners him,
    /// and he quietly sneaks to a random neighbouring room every so often, so his route is never the same twice.
    /// </summary>
    public sealed class LevelThreeDirector : MonoBehaviour
    {
        public GameManager game;
        public ThiefController thief;
        public RoomManager rooms;
        public NotesManager notes;
        public Transform[] hidingSpots;
        public RoomZone hub;
        public float reactionSeconds = 2.5f;
        public float breakoutSpeed = 3.2f;

        [Header("Randomness")]
        [Tooltip("How many times the thief can break out when you corner him.")]
        [Min(0)] public int maxBreakouts = 2;
        [Tooltip("How many times the thief sneaks to another room while you are elsewhere.")]
        [Min(0)] public int maxRoams = 3;
        [Tooltip("Random wait (seconds) between sneaky room changes.")]
        public Vector2 roamDelay = new Vector2(12f, 24f);
        public float roamSpeed = 2.6f;
        [Tooltip("How far (world units) the hiding point can move away from the room's hide marker.")]
        [Min(0f)] public float spotJitter = 1.5f;

        [SerializeField] private int testSpot = -1;
        private readonly Dictionary<RoomId, Vector2> spots = new Dictionary<RoomId, Vector2>();
        private float openingWait = 1.5f, encounterSeconds;
        private RoomId encounterRoom;
        private int breakouts, roams;
        private double nextAttempt, nextRoamAt;
        private static readonly Vector2Int[] steps = {
            Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };

        private void Start()
        {
            foreach (Transform point in hidingSpots)
            {
                RoomId room = rooms.RoomAt(point.position);
                if (room != RoomId.Unknown && !spots.ContainsKey(room)) spots.Add(room, point.position);
            }
            int index = testSpot >= 0 ? Mathf.Clamp(testSpot, 0, hidingSpots.Length - 1) :
                Random.Range(0, hidingSpots.Length);
            Vector2 start = hidingSpots[index].position;
            RoomZone startRoom = rooms.Get(rooms.RoomAt(start));
            if (testSpot < 0 && startRoom != null) start = RandomSpotNear(start, startRoom);
            thief.StartHiddenAt(start);
        }

        private void Update()
        {
            if (game.IsActionPaused) return;
            if (game.State == RoundState.Opening)
            {
                openingWait -= Time.unscaledDeltaTime;
                if (openingWait <= 0) game.BeginHunt();
                return;
            }
            if (!game.CanRunAI || thief.Relocating || game.alert.RemainingSeconds <= 25f) return;
            if (nextRoamAt <= 0) ScheduleRoam();

            RoomId current = rooms.RoomAt(thief.body.position);
            if (rooms.Current != current)
            {
                encounterSeconds = 0;
                encounterRoom = RoomId.Unknown;
                TryRoam(current);
                return;
            }
            if (breakouts >= maxBreakouts) return;
            if (encounterRoom != current) { encounterRoom = current; encounterSeconds = 0; }
            if (Vector2.Distance(thief.body.position, rooms.player.position) > 4.5f ||
                Physics2D.Linecast(thief.body.position, rooms.player.position, thief.blockers).collider != null)
            { encounterSeconds = 0; return; }
            encounterSeconds += Time.unscaledDeltaTime;
            if (encounterSeconds < reactionSeconds || Vector2.Distance(thief.body.position, rooms.player.position) > 3.5f) return;
            if (Clock.Now < nextAttempt) return;
            nextAttempt = Clock.Now + .5d;
            TryBreakout(rooms.Get(current));
        }

        private void ScheduleRoam()
        {
            float min = Mathf.Max(1f, Mathf.Min(roamDelay.x, roamDelay.y));
            float max = Mathf.Max(min, Mathf.Max(roamDelay.x, roamDelay.y));
            nextRoamAt = Clock.Now + Random.Range(min, max);
        }

        // Quiet move while the detective is in another room.
        private void TryRoam(RoomId current)
        {
            if (roams >= maxRoams || Clock.Now < nextRoamAt) return;
            ScheduleRoam();
            RoomZone room = rooms.Get(current);
            if (room == null) return;
            if (!PickRandomNeighbor(room, rooms.Current, out RoomZone next, out Vector2[] path)) return;
            if (!thief.BeginRelocation(path, roamSpeed)) return;
            roams++;
        }

        // Loud move when the detective corners him: random room, and you hear where he went.
        private void TryBreakout(RoomZone current)
        {
            if (current == null) return;
            if (!PickRandomNeighbor(current, RoomId.Unknown, out RoomZone best, out Vector2[] path)) return;
            if (!thief.BeginRelocation(path, breakoutSpeed)) return;
            breakouts++;
            ScheduleRoam();
            notes.Hear(rooms.player.position, path[path.Length - 1]);
        }

        private bool PickRandomNeighbor(RoomZone current, RoomId avoid, out RoomZone chosen, out Vector2[] chosenPath)
        {
            chosen = null;
            chosenPath = null;
            var options = new List<RoomZone>();
            foreach (RoomZone next in current.neighbors)
                if (next != null && next != hub && next.id != avoid && spots.ContainsKey(next.id))
                    options.Add(next);

            // Shuffle, then take the first room we can actually reach.
            for (int i = options.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (options[i], options[j]) = (options[j], options[i]);
            }
            foreach (RoomZone next in options)
            {
                Vector2 target = RandomSpotNear(spots[next.id], next);
                Vector2[] path = FindPath(thief.body.position, target, current, next);
                if (path == null && target != spots[next.id])
                    path = FindPath(thief.body.position, spots[next.id], current, next);
                if (path == null) continue;
                chosen = next;
                chosenPath = path;
                return true;
            }
            return false;
        }

        // A random free point close to the room's hide marker, so he is not always on the exact same tile.
        private Vector2 RandomSpotNear(Vector2 spot, RoomZone room)
        {
            if (spotJitter <= 0f) return spot;
            for (int i = 0; i < 12; i++)
            {
                Vector2 candidate = spot + Random.insideUnitCircle * spotJitter;
                candidate = (Vector2)Vector2Int.RoundToInt(candidate * 2f) * .5f;
                Vector2 min = (Vector2)room.transform.position - room.size / 2f + Vector2.one * .8f;
                Vector2 max = (Vector2)room.transform.position + room.size / 2f - Vector2.one * .8f;
                if (candidate.x < min.x || candidate.y < min.y || candidate.x > max.x || candidate.y > max.y) continue;
                if (Physics2D.OverlapCircle(candidate, .45f, thief.blockers) != null) continue;
                return candidate;
            }
            return spot;
        }

        private Vector2[] FindPath(Vector2 from, Vector2 to, RoomZone first, RoomZone second)
        {
            Vector2Int start = Vector2Int.zero;
            float nearest = float.MaxValue;
            Vector2Int rounded = Vector2Int.RoundToInt(from * 2f);
            for (int x = -2; x <= 2; x++)
                for (int y = -2; y <= 2; y++)
                {
                    Vector2Int cell = rounded + new Vector2Int(x, y);
                    Vector2 point = (Vector2)cell * .5f;
                    float distance = Vector2.Distance(from, point);
                    if (distance >= nearest || !Clear(point, first, second)) continue;
                    Vector2 delta = point - from;
                    if (delta.sqrMagnitude > .0001f &&
                        Physics2D.CircleCast(from, .35f, delta.normalized, delta.magnitude, thief.blockers).collider != null) continue;
                    start = cell;
                    nearest = distance;
                }
            if (nearest == float.MaxValue) return null;
            Vector2Int goal = Vector2Int.RoundToInt(to * 2f);
            var queue = new Queue<Vector2Int>();
            var parents = new Dictionary<Vector2Int, Vector2Int>();
            queue.Enqueue(start);
            parents.Add(start, start);
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                if (cell == goal)
                {
                    var path = new List<Vector2>();
                    path.Add(to);
                    while (cell != start) { path.Add((Vector2)cell * .5f); cell = parents[cell]; }
                    path.Add((Vector2)start * .5f);
                    path.Reverse();
                    return path.ToArray();
                }
                foreach (Vector2Int step in steps)
                {
                    Vector2Int next = cell + step;
                    if (parents.ContainsKey(next) || !Clear((Vector2)next * .5f, first, second)) continue;
                    parents.Add(next, cell);
                    queue.Enqueue(next);
                }
            }
            return null;
        }

        private bool Clear(Vector2 point, RoomZone first, RoomZone second)
        {
            return (first.Contains(point) || second.Contains(point)) &&
                Physics2D.OverlapCircle(point, .35f, thief.blockers) == null;
        }
    }
}
