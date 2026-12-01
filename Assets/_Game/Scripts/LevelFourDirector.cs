using System.Collections.Generic;
using UnityEngine;

namespace ColdBrewCase
{
    /// <summary>
    /// Runs the pair of thieves together. Each round both thieves pick a different random hideout room,
    /// sometimes take a detour through another room on the way, and hide on a random free spot there.
    /// </summary>
    public sealed class LevelFourDirector : MonoBehaviour
    {
        public GameManager game;
        public HUDController hud;
        public ThiefController firstThief;
        public ThiefController secondThief;
        [Tooltip("Only the first point (start position) is used when Randomize Hideouts is on.")]
        public Transform[] firstRoute;
        [Tooltip("Only the first point (start position) is used when Randomize Hideouts is on.")]
        public Transform[] secondRoute;
        public float runSpeed = 7.5f;
        public float startDelay = 1.25f;

        [Header("Randomness")]
        public bool randomizeHideouts = true;
        [Tooltip("Chance (0-1) that a thief runs through an extra random room before hiding.")]
        [Range(0f, 1f)] public float detourChance = .5f;
        [Tooltip("Rooms the thieves never hide in. The starting courtyard is always skipped.")]
        public RoomId[] neverHideIn = new RoomId[0];

        private readonly List<RaycastHit2D> firstHits = new List<RaycastHit2D>(8);
        private readonly List<RaycastHit2D> secondHits = new List<RaycastHit2D>(8);
        private Vector2[] firstPath;
        private Vector2[] secondPath;
        private int firstPoint = 1;
        private int secondPoint = 1;
        private float waited, firstStuck, secondStuck;
        private bool firstAtHideout;
        private bool secondAtHideout;
        private bool firstCaught;
        private bool secondCaught;
        private Rigidbody2D openingPlayerBody;
        private bool playerWasSimulated;
        private RigidbodyType2D playerBodyType;
        private RigidbodyConstraints2D playerConstraints;

        // Grid path-finding (0.5 world-unit cells).
        private const float Cell = .5f;
        private const float ThiefRadius = .4f;
        private readonly Dictionary<Vector2Int, bool> clearCache = new Dictionary<Vector2Int, bool>();
        private static readonly Vector2Int[] steps = {
            Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };

        private void Start()
        {
            if (firstThief == null || secondThief == null || firstRoute == null || secondRoute == null ||
                firstRoute.Length < 1 || secondRoute.Length < 1)
            {
                Debug.LogError("Level 4 needs two thieves and a route (at least a start point) for each thief.", this);
                enabled = false;
                return;
            }

            runSpeed = ThiefSpeedProgression.OpeningSpeed(runSpeed);
            FreezePlayerDuringOpening();
            firstThief.enabled = false;
            secondThief.enabled = false;
            PlaceAtStart(firstThief, firstRoute[0].position);
            PlaceAtStart(secondThief, secondRoute[0].position);

            firstPath = ToPoints(firstRoute);
            secondPath = ToPoints(secondRoute);
            if (randomizeHideouts) BuildRandomRoutes();
            if (firstPath.Length < 2 || secondPath.Length < 2)
            {
                Debug.LogError("Level 4 thief routes need at least two points.", this);
                enabled = false;
                return;
            }
            hud.Show("Follow the two thieves", 5f);
        }

        private static Vector2[] ToPoints(Transform[] route)
        {
            var points = new Vector2[route.Length];
            for (int i = 0; i < route.Length; i++) points[i] = route[i].position;
            return points;
        }

        private static void PlaceAtStart(ThiefController thief, Vector2 point)
        {
            thief.body.position = point;
            thief.transform.position = point;
            Physics2D.SyncTransforms();
        }

        // ---------- Random route building ----------

        private void BuildRandomRoutes()
        {
            RoomManager rooms = game != null ? game.rooms : null;
            if (rooms == null || rooms.zones == null || rooms.zones.Length == 0) return;
            Physics2D.SyncTransforms();

            Vector2 firstStart = firstRoute[0].position;
            Vector2 secondStart = secondRoute[0].position;
            RoomId startRoom = rooms.RoomAt(firstStart);

            var hideouts = new List<RoomZone>();
            foreach (RoomZone zone in rooms.zones)
                if (zone != null && zone.id != startRoom && zone.id != rooms.RoomAt(secondStart) &&
                    System.Array.IndexOf(neverHideIn, zone.id) < 0)
                    hideouts.Add(zone);
            Shuffle(hideouts);

            RoomZone firstRoom = null;
            Vector2[] newFirst = null;
            foreach (RoomZone room in hideouts)
            {
                newFirst = RouteTo(firstThief, firstStart, room, rooms, startRoom);
                if (newFirst == null) continue;
                firstRoom = room;
                break;
            }
            if (newFirst == null) { Debug.LogWarning("Level 4: no random route for thief one, using the scene route.", this); return; }

            Vector2[] newSecond = null;
            foreach (RoomZone room in hideouts)
            {
                if (room == firstRoom) continue;
                newSecond = RouteTo(secondThief, secondStart, room, rooms, startRoom);
                if (newSecond != null) break;
            }
            if (newSecond == null) { Debug.LogWarning("Level 4: no random route for thief two, using the scene route.", this); return; }

            firstPath = newFirst;
            secondPath = newSecond;
        }

        private Vector2[] RouteTo(ThiefController thief, Vector2 start, RoomZone hideout, RoomManager rooms, RoomId startRoom)
        {
            if (!RandomFreePoint(thief, hideout, true, out Vector2 hidePoint)) return null;

            var points = new List<Vector2> { start };
            Vector2 from = start;

            // Sometimes run through an extra random room first, so the route itself changes too.
            if (Random.value < detourChance)
            {
                var detours = new List<RoomZone>();
                foreach (RoomZone zone in rooms.zones)
                    if (zone != null && zone != hideout && zone.id != startRoom) detours.Add(zone);
                Shuffle(detours);
                foreach (RoomZone detour in detours)
                {
                    if (!RandomFreePoint(thief, detour, false, out Vector2 via)) continue;
                    List<Vector2> leg = GridPath(thief, from, via);
                    if (leg == null) continue;
                    List<Vector2> rest = GridPath(thief, via, hidePoint);
                    if (rest == null) continue;
                    points.AddRange(leg);
                    points.AddRange(rest);
                    return points.ToArray();
                }
            }

            List<Vector2> direct = GridPath(thief, from, hidePoint);
            if (direct == null) return null;
            points.AddRange(direct);
            return points.ToArray();
        }

        // Corners keep hideouts away from doorways. Detour points can be anywhere free.
        private bool RandomFreePoint(ThiefController thief, RoomZone room, bool corner, out Vector2 point)
        {
            Vector2 center = room.transform.position;
            Vector2 half = room.size / 2f - Vector2.one * 1.2f;
            for (int i = 0; i < 30; i++)
            {
                Vector2 offset = new Vector2(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y));
                if (corner && (Mathf.Abs(offset.x) < 1.8f || Mathf.Abs(offset.y) < 1.8f)) continue;
                Vector2Int cell = Vector2Int.RoundToInt((center + offset) / Cell);
                Vector2 candidate = (Vector2)cell * Cell;
                if (!room.Contains(candidate) || !IsClear(thief, cell)) continue;
                if (Physics2D.OverlapCircle(candidate, ThiefRadius + .15f, thief.blockers) != null) continue;
                point = candidate;
                return true;
            }
            point = center;
            return false;
        }

        private bool IsClear(ThiefController thief, Vector2Int cell)
        {
            if (clearCache.TryGetValue(cell, out bool clear)) return clear;
            Vector2 point = (Vector2)cell * Cell;
            clear = game.rooms.RoomAt(point) != RoomId.Unknown &&
                Physics2D.OverlapCircle(point, ThiefRadius, thief.blockers) == null;
            clearCache[cell] = clear;
            return clear;
        }

        // Breadth-first search over the whole level; returns points after 'from', ending at 'to'.
        private List<Vector2> GridPath(ThiefController thief, Vector2 from, Vector2 to)
        {
            Vector2Int start = Vector2Int.RoundToInt(from / Cell);
            if (!IsClear(thief, start))
            {
                bool found = false;
                foreach (Vector2Int step in steps)
                    if (IsClear(thief, start + step)) { start += step; found = true; break; }
                if (!found) return null;
            }
            Vector2Int goal = Vector2Int.RoundToInt(to / Cell);
            if (!IsClear(thief, goal)) return null;

            var queue = new Queue<Vector2Int>();
            var parents = new Dictionary<Vector2Int, Vector2Int>();
            queue.Enqueue(start);
            parents.Add(start, start);
            int guard = 0;
            while (queue.Count > 0 && guard++ < 40000)
            {
                Vector2Int cell = queue.Dequeue();
                if (cell == goal)
                {
                    var path = new List<Vector2>();
                    while (cell != start) { path.Add((Vector2)cell * Cell); cell = parents[cell]; }
                    path.Add((Vector2)start * Cell);
                    path.Reverse();
                    path[path.Count - 1] = to;
                    return Simplify(thief, path);
                }
                foreach (Vector2Int step in steps)
                {
                    Vector2Int next = cell + step;
                    if (parents.ContainsKey(next) || !IsClear(thief, next)) continue;
                    parents.Add(next, cell);
                    queue.Enqueue(next);
                }
            }
            return null;
        }

        // Drops in-between grid points when the straight line is free, so the run looks smooth.
        private static List<Vector2> Simplify(ThiefController thief, List<Vector2> path)
        {
            if (path.Count <= 2) return path;
            var result = new List<Vector2> { path[0] };
            int anchor = 0;
            while (anchor < path.Count - 1)
            {
                int far = anchor + 1;
                for (int i = path.Count - 1; i > anchor + 1; i--)
                {
                    Vector2 delta = path[i] - path[anchor];
                    if (Physics2D.CircleCast(path[anchor], ThiefRadius, delta.normalized, delta.magnitude,
                        thief.blockers).collider == null) { far = i; break; }
                }
                result.Add(path[far]);
                anchor = far;
            }
            return result;
        }

        private static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        // ---------- Opening run ----------

        private void FixedUpdate()
        {
            if (game.State != RoundState.Opening || game.IsActionPaused) return;
            if (waited < startDelay)
            {
                waited += Time.fixedDeltaTime;
                return;
            }

            firstAtHideout |= MoveAlongRoute(firstThief, firstPath, ref firstPoint, firstHits, ref firstStuck);
            secondAtHideout |= MoveAlongRoute(secondThief, secondPath, ref secondPoint, secondHits, ref secondStuck);
            if (!firstAtHideout || !secondAtHideout) return;

            firstThief.StartHiddenAt(firstPath[firstPath.Length - 1]);
            secondThief.StartHiddenAt(secondPath[secondPath.Length - 1]);
            firstThief.enabled = true;
            secondThief.enabled = true;
            RestorePlayerAfterOpening();
            game.BeginHunt();
            hud.Show("Find both thieves", 6f);
        }

        private void FreezePlayerDuringOpening()
        {
            if (game == null || game.player == null || game.player.body == null) return;

            openingPlayerBody = game.player.body;
            playerWasSimulated = openingPlayerBody.simulated;
            playerBodyType = openingPlayerBody.bodyType;
            playerConstraints = openingPlayerBody.constraints;
            game.player.Stop();
            openingPlayerBody.simulated = false;
        }

        private void RestorePlayerAfterOpening()
        {
            if (openingPlayerBody == null) return;

            openingPlayerBody.bodyType = playerBodyType;
            openingPlayerBody.constraints = playerConstraints;
            openingPlayerBody.simulated = playerWasSimulated;
            openingPlayerBody.linearVelocity = Vector2.zero;
            if (game != null && game.player != null) game.player.Stop();
            openingPlayerBody = null;
        }

        private Vector2 MoveStep(ThiefController thief, Vector2[] route, ref int point,
            List<RaycastHit2D> hits)
        {
            if (point >= route.Length) return Vector2.zero;
            Vector2 target = route[point];
            Vector2 delta = target - thief.body.position;
            if (delta.magnitude < .08f)
            {
                point++;
                return Vector2.zero;
            }

            Vector2 step = Vector2.ClampMagnitude(delta, runSpeed * Time.fixedDeltaTime);
            return BodyMover.SafeDelta(thief.body, step, thief.blockers, hits);
        }

        private bool MoveAlongRoute(ThiefController thief, Vector2[] route, ref int point,
            List<RaycastHit2D> hits, ref float stuck)
        {
            int before = point;
            Vector2 step = MoveStep(thief, route, ref point, hits);
            if (step.sqrMagnitude > .000001f)
            {
                thief.body.MovePosition(thief.body.position + step);
                stuck = 0f;
            }
            else if (point == before && point < route.Length)
            {
                // Safety net: never let a thief get stuck on a corner during the opening run.
                stuck += Time.fixedDeltaTime;
                if (stuck > 1f)
                {
                    PlaceAtStart(thief, route[point]);
                    point++;
                    stuck = 0f;
                }
            }
            return point >= route.Length;
        }

        public bool TryCapture(ThiefController target)
        {
            if (!game.AllowAction() || target == null || !target.CanBeCaptured) return false;
            if (target == firstThief && !firstCaught) firstCaught = true;
            else if (target == secondThief && !secondCaught) secondCaught = true;
            else return false;

            target.Capture();
            if (firstCaught && secondCaught)
            {
                game.CompleteMultiThiefWin();
                return true;
            }

            if (game.thief == target)
                game.thief = firstCaught ? secondThief : firstThief;
            hud.Popup("Thief caught!", "1/2 remaining", new Color(.35f, .9f, .65f), 2.6f);
            return true;
        }
    }
}
