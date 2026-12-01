using System.Collections.Generic;
using UnityEngine;

namespace ColdBrewCase
{
    [DefaultExecutionOrder(110)]
    public sealed class AimReticle : MonoBehaviour
    {
        public PlayerInputRouter input;
        public NetThrower net;
        public ShakeController shake;
        public GameManager game;
        public LineRenderer ring, directionLine;

        // World-space dots, not a scrolling texture. The original solid tether is
        // disabled, while its material and sorting settings are reused.
        private const float DotSpacing = .22f;
        private const float DotWidth = .065f;
        private const float PlayerClearance = .34f;
        private readonly List<LineRenderer> dots = new List<LineRenderer>();

        private LineRenderer GetDot(int index)
        {
            if (index < dots.Count) return dots[index];
            GameObject go = new GameObject("Aim Dot " + index);
            go.transform.SetParent(transform, false);
            go.layer = directionLine.gameObject.layer;
            LineRenderer dot = go.AddComponent<LineRenderer>();
            dot.sharedMaterial = directionLine.sharedMaterial;
            dot.sortingLayerID = directionLine.sortingLayerID;
            dot.sortingOrder = directionLine.sortingOrder;
            dot.useWorldSpace = true;
            dot.alignment = directionLine.alignment;
            dot.loop = false;
            dot.positionCount = 2;
            dot.numCapVertices = 6;
            dot.startWidth = dot.endWidth = DotWidth;
            dot.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dot.receiveShadows = false;
            dot.enabled = false;
            dots.Add(dot);
            return dot;
        }

        private void HideDots(int first = 0)
        {
            for (int i = first; i < dots.Count; i++) dots[i].enabled = false;
        }

        private void DrawDots(Vector2 origin, Vector2 end, float clearance, Color color)
        {
            Vector2 delta = end - origin;
            float distance = delta.magnitude;
            float first = PlayerClearance + DotWidth * .5f;
            float last = distance - clearance - DotWidth * .5f;
            if (distance < .001f || last < first)
            {
                HideDots();
                return;
            }
            Vector2 axis = delta / distance;
            color.a *= .8f;
            int count = Mathf.Min(128, 1 + Mathf.FloorToInt((last - first) / DotSpacing));
            for (int i = 0; i < count; i++)
            {
                LineRenderer dot = GetDot(i);
                Vector2 center = origin + axis * (first + i * DotSpacing);
                // Very short segment with rounded caps gives a near-circular dot.
                dot.SetPosition(0, center - axis * .006f);
                dot.SetPosition(1, center + axis * .006f);
                dot.startColor = dot.endColor = color;
                dot.enabled = true;
            }
            HideDots(count);
        }

        private void OnDisable()
        {
            HideDots();
            if (ring != null) ring.enabled = false;
            if (directionLine != null) directionLine.enabled = false;
        }

        private void OnDestroy()
        {
            foreach (LineRenderer dot in dots)
                if (dot != null) Destroy(dot.gameObject);
            dots.Clear();
        }

        private void LateUpdate()
        {
            Vector2 cursor = input.SampleCursor();

            bool visible = game.State == RoundState.Playing &&
                !game.IsActionPaused &&
                !input.PointerOverUI;

            // Keep the aim sampling, hit preview and ring in every level.
            ring.enabled = visible;
            directionLine.enabled = false;

            if (!visible)
            {
                HideDots();
                net.ClearDisplayedAim();
                net.hud.ThiefInNetRange = false;
                return;
            }

            net.SampleDisplayedAim(cursor);

            RaycastHit2D hit = net.PreviewHit(
                net.DisplayedDirection,
                net.DisplayedDistance
            );

            ThiefController target = hit.collider == null
                ? null
                : hit.collider.GetComponentInParent<ThiefController>();

            bool unknownThief = target == game.thief &&
                !target.NormalVisible &&
                !net.hud.memory.Known;
            net.hud.ThiefInNetRange =
                net.Ready &&
                target == game.thief &&
                target.CanBeCaptured &&
                !unknownThief;

            Vector2 end = (Vector2)net.player.position +
                net.DisplayedDirection * net.DisplayedDistance;

            // Do not reveal an undiscovered hiding spot through the reticle.
            if (hit.collider != null && !unknownThief)
                end = hit.centroid;

            Color color = LevelNavigation.IsLevelZero ? new Color(.25f, .9f, .96f) : Color.white;

            if (!net.Ready)
                color = Color.gray;
            else if (hit.collider != null && !unknownThief)
                color = target == game.thief && target.CanBeCaptured
                    ? Color.green
                    : Color.red;
            else if (Vector2.Distance(cursor, net.player.position) >
                     net.tuning.netRange)
                color = Color.yellow;

            ring.startColor = ring.endColor =
                directionLine.startColor = directionLine.endColor = color;

            float spread = net.DisplayedDistance *
                Mathf.Sin(
                    net.tuning.maxWobbleDegrees *
                    shake.Intensity *
                    Mathf.Deg2Rad
                );

            float radius = net.tuning.netRadius + spread;
            const int points = 40;

            ring.positionCount = points;
            ring.loop = true;

            for (int i = 0; i < points; i++)
            {
                float angle = i * Mathf.PI * 2f / points;

                ring.SetPosition(
                    i,
                    end + new Vector2(
                        Mathf.Cos(angle),
                        Mathf.Sin(angle)
                    ) * radius
                );
            }

            // Stop the dotted guide at the displayed circle's near edge.
            // When the ring becomes an X, stop just before the X instead.
            bool blocked = net.Ready && hit.collider != null && !unknownThief &&
                (target != game.thief || !target.CanBeCaptured);
            DrawDots(net.player.position, end, blocked ? .22f : radius, color);

            // A blocked path ends with an X.
            if (blocked)
            {
                ring.loop = false;
                ring.positionCount = 5;

                ring.SetPosition(0, end + new Vector2(-.15f, -.15f));
                ring.SetPosition(1, end + new Vector2(.15f, .15f));
                ring.SetPosition(2, end);
                ring.SetPosition(3, end + new Vector2(-.15f, .15f));
                ring.SetPosition(4, end + new Vector2(.15f, -.15f));
            }
        }
    }
}
