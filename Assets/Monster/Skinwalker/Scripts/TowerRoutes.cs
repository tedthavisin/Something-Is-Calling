using System;
using System.Collections.Generic;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>How the skinwalker gets along one stretch of a route.</summary>
    public enum RouteKind { Ground, Stairs, Ladder, Climb, Catwalk, Cab, Door }

    /// <summary>Which part of the lookout tower a point is in.</summary>
    public enum TowerZone { Ground, Stairs, UnderHatch, Climbing, Catwalk, Cab }

    /// <summary>Something that has to be open before the skinwalker can use a stretch of route.</summary>
    public enum RouteGate { None, Hatch, Door }

    /// <summary>
    /// The routes the skinwalker can take round the lookout tower, as a graph of points in the tower's own space:
    /// a ring on the ground, the twenty switchback flights and the ship's ladder up to the hatch, the four legs up to
    /// the catwalk, the catwalk itself, and the cab (through the hatch, or the door from the catwalk).
    /// Measurements come from the tower's meshes (see LookoutTower/README.md); +Z is north and the door faces south.
    /// </summary>
    public sealed class TowerRoutes
    {
        public struct Edge
        {
            public int to;
            public RouteKind kind;
            public RouteGate gate;
            public float length;
        }

        public sealed class Node
        {
            public string name;
            public Vector3 local;
            /// <summary>Follows the terrain height instead of <see cref="local"/>.y.</summary>
            public bool onGround;
            public TowerZone zone;
            /// <summary>Stair landing number, 1 (first) to 20 (under the hatch); 0 at the foot of the stairs; -1 off the stairs.</summary>
            public int landing = -1;
            public readonly List<Edge> edges = new List<Edge>();
        }

        // ---- tower measurements (tower-local metres)
        public const int Landings = 20;
        public const float LandingRise = 28.1f / Landings;    // landings every ~1.4 m; the last is at 28.1 m
        public const float LaneWest = -1.24f, LaneEast = -0.28f; // the two lanes of switchback flights
        public const float FlightEndZ = 0.86f, LandingZ = 1.25f;
        public const float CabFloorY = 30.5f, CabHalf = 3.62f, CatwalkR = 4.15f, CatwalkOuter = 4.9f;
        /// <summary>The hatch in the cab floor (x/z, tower-local).</summary>
        public static readonly Rect HatchXZ = Rect.MinMaxRect(-1.66f, -1.31f, -0.84f, 0.28f);
        static readonly Rect StairwellXZ = Rect.MinMaxRect(-2.0f, -2.1f, 0.5f, 2.0f);

        public readonly List<Node> nodes = new List<Node>();
        public readonly Transform tower;
        readonly Func<Vector3, float> _groundY;

        public int StairEntry { get; private set; }
        public int UnderHatch { get; private set; }
        public int LadderMid { get; private set; }
        public int HatchTop { get; private set; }
        public int CabCentre { get; private set; }
        public int CabDoorInside { get; private set; }
        public int CatwalkSouth { get; private set; }
        public readonly int[] LegBases = new int[4];
        public readonly int[] Catwalk = new int[8];

        public TowerRoutes(Transform tower, Func<Vector3, float> groundY)
        {
            this.tower = tower;
            _groundY = groundY;
            Build();
        }

        public Vector3 Pos(int i)
        {
            var n = nodes[i];
            Vector3 w = tower.TransformPoint(n.local);
            if (n.onGround && _groundY != null) w.y = _groundY(w);
            return w;
        }

        public Vector3 Centre => tower.position;

        // ------------------------------------------------------------------------------------------------ build
        void Build()
        {
            // Ground ring round the tower, outside the legs (9.6 m apart at the ground).
            var ring = new int[8];
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;    // 0 = north, clockwise
                ring[i] = Add($"Ground {i}", new Vector3(Mathf.Sin(a) * 8.5f, 0f, Mathf.Cos(a) * 8.5f), TowerZone.Ground, true);
            }
            for (int i = 0; i < 8; i++) Link(ring[i], ring[(i + 1) % 8], RouteKind.Ground);

            // The stairs: in from the south, then twenty flights switching between the west lane (climbing north)
            // and the east lane (climbing south), with a landing at each end.
            StairEntry = Add("Stair entry", new Vector3(LaneWest, 0f, -3.4f), TowerZone.Ground, true);
            Link(StairEntry, ring[4], RouteKind.Ground);
            Link(StairEntry, ring[3], RouteKind.Ground);
            Link(StairEntry, ring[5], RouteKind.Ground);
            int foot = Add("Stair foot", new Vector3(LaneWest, 0.05f, -1.85f), TowerZone.Stairs);
            nodes[foot].landing = 0;
            Link(StairEntry, foot, RouteKind.Ground);

            int prev = foot;
            for (int k = 0; k < Landings; k++)
            {
                bool north = k % 2 == 0;
                float lane = north ? LaneWest : LaneEast, other = north ? LaneEast : LaneWest;
                float s = north ? 1f : -1f;
                float yb = Mathf.Max(0.05f, k * LandingRise), yt = (k + 1) * LandingRise;
                int bottom = Add($"Flight {k + 1} bottom", new Vector3(lane, yb, -s * FlightEndZ), TowerZone.Stairs, landing: k);
                Link(prev, bottom, RouteKind.Stairs);
                int top = Add($"Flight {k + 1} top", new Vector3(lane, yt, s * FlightEndZ), TowerZone.Stairs, landing: k + 1);
                Link(bottom, top, RouteKind.Stairs);
                int a = Add($"Landing {k + 1}a", new Vector3(lane, yt, s * LandingZ), TowerZone.Stairs, landing: k + 1);
                int b = Add($"Landing {k + 1}b", new Vector3(other, yt, s * LandingZ), TowerZone.Stairs, landing: k + 1);
                Link(top, a, RouteKind.Stairs);
                Link(a, b, RouteKind.Stairs);
                prev = b;
            }
            // The last landing's west corner is right under the hatch: standing there, its head is just below the lid.
            UnderHatch = prev;
            nodes[UnderHatch].name = "Under the hatch";
            nodes[UnderHatch].zone = TowerZone.UnderHatch;

            LadderMid = Add("Ladder", new Vector3(LaneWest, 29.3f, -0.35f), TowerZone.UnderHatch, landing: Landings);
            HatchTop = Add("Through the hatch", new Vector3(LaneWest, CabFloorY, 0.6f), TowerZone.Cab);
            Link(UnderHatch, LadderMid, RouteKind.Ladder);
            Link(LadderMid, HatchTop, RouteKind.Ladder, RouteGate.Hatch);

            CabCentre = Add("Cab centre", new Vector3(0f, CabFloorY, 0f), TowerZone.Cab);
            CabDoorInside = Add("Cab door (inside)", new Vector3(0f, CabFloorY, -2.9f), TowerZone.Cab);
            Link(HatchTop, CabCentre, RouteKind.Cab);
            Link(CabCentre, CabDoorInside, RouteKind.Cab);

            // Catwalk ring: N, NE, E, SE, S, SW, W, NW.
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                float x = Mathf.Round(Mathf.Sin(a)), z = Mathf.Round(Mathf.Cos(a));
                Catwalk[i] = Add($"Catwalk {i}", new Vector3(x * CatwalkR, CabFloorY, z * CatwalkR), TowerZone.Catwalk);
            }
            for (int i = 0; i < 8; i++) Link(Catwalk[i], Catwalk[(i + 1) % 8], RouteKind.Catwalk);
            CatwalkSouth = Catwalk[4];
            Link(CabDoorInside, CatwalkSouth, RouteKind.Door, RouteGate.Door);

            // The four legs: from the foot of each corner leg up its outside, out under the catwalk's edge, up over
            // the railing and down onto the catwalk's corner. Legs run from 4.8 m out at the ground to ~3.3 m at the top.
            int leg = 0;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                var d = new Vector3(sx, 0f, sz);
                int baseN = Add($"Leg {leg} foot", d * 5.12f, TowerZone.Ground, true);
                int upper = Add($"Leg {leg} top", d * 3.68f + Vector3.up * 27.4f, TowerZone.Climbing);
                int under = Add($"Leg {leg} under catwalk", d * CatwalkOuter + Vector3.up * 27.6f, TowerZone.Climbing);
                int edge = Add($"Leg {leg} catwalk edge", d * CatwalkOuter + Vector3.up * 29.9f, TowerZone.Climbing);
                int rail = Add($"Leg {leg} railing", d * 4.75f + Vector3.up * 31.75f, TowerZone.Climbing);
                int corner = Catwalk[CornerIndex(sx, sz)];
                Link(baseN, upper, RouteKind.Climb);
                Link(upper, under, RouteKind.Climb);
                Link(under, edge, RouteKind.Climb);
                Link(edge, rail, RouteKind.Climb);
                Link(rail, corner, RouteKind.Catwalk);
                Link(baseN, ring[CornerIndex(sx, sz)], RouteKind.Ground);
                LegBases[leg++] = baseN;
            }
        }

        // N=0, NE=1, E=2, SE=3, S=4, SW=5, W=6, NW=7
        static int CornerIndex(int sx, int sz) => sx > 0 ? (sz > 0 ? 1 : 3) : (sz > 0 ? 7 : 5);

        int Add(string name, Vector3 local, TowerZone zone, bool onGround = false, int landing = -1)
        {
            nodes.Add(new Node { name = name, local = local, zone = zone, onGround = onGround, landing = landing });
            return nodes.Count - 1;
        }

        void Link(int a, int b, RouteKind kind, RouteGate gate = RouteGate.None)
        {
            float len = Vector3.Distance(Pos(a), Pos(b));
            nodes[a].edges.Add(new Edge { to = b, kind = kind, gate = gate, length = len });
            nodes[b].edges.Add(new Edge { to = a, kind = kind, gate = gate, length = len });
        }

        // ------------------------------------------------------------------------------------------------ queries
        public Edge? EdgeBetween(int a, int b)
        {
            foreach (var e in nodes[a].edges) if (e.to == b) return e;
            return null;
        }

        /// <summary>Shortest route from <paramref name="start"/> to <paramref name="goal"/>, using only edges <paramref name="passable"/> allows.</summary>
        public bool FindPath(int start, int goal, Func<Edge, bool> passable, List<int> path)
        {
            path.Clear();
            int n = nodes.Count;
            var dist = new float[n];
            var from = new int[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) { dist[i] = float.PositiveInfinity; from[i] = -1; }
            dist[start] = 0f;
            for (int iter = 0; iter < n; iter++)
            {
                int u = -1;
                float best = float.PositiveInfinity;
                for (int i = 0; i < n; i++)
                    if (!done[i] && dist[i] < best) { best = dist[i]; u = i; }
                if (u < 0 || u == goal) break;
                done[u] = true;
                foreach (var e in nodes[u].edges)
                {
                    if (passable != null && !passable(e)) continue;
                    float cost = e.length * (e.kind == RouteKind.Climb ? 1.3f : 1f);
                    if (dist[u] + cost < dist[e.to]) { dist[e.to] = dist[u] + cost; from[e.to] = u; }
                }
            }
            if (float.IsPositiveInfinity(dist[goal])) return false;
            for (int v = goal; v >= 0; v = from[v]) path.Add(v);
            path.Reverse();
            return true;
        }

        /// <summary>The nearest node to <paramref name="world"/> that <paramref name="filter"/> accepts, or -1.</summary>
        public int Nearest(Vector3 world, Func<Node, bool> filter)
        {
            int best = -1;
            float bestD = float.PositiveInfinity;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (filter != null && !filter(nodes[i])) continue;
                float d = (Pos(i) - world).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>The first node found on stair landing <paramref name="landing"/> (0 = the foot of the stairs).</summary>
        public int LandingNode(int landing)
        {
            for (int i = 0; i < nodes.Count; i++)
                if (nodes[i].landing == landing && nodes[i].zone != TowerZone.Climbing) return i;
            return -1;
        }

        /// <summary>Which part of the tower a world point is in.</summary>
        public TowerZone ZoneAt(Vector3 world)
        {
            Vector3 p = tower.InverseTransformPoint(world);
            if (p.y > CabFloorY - 0.7f && p.y < CabFloorY + 3.2f)
            {
                if (Mathf.Abs(p.x) < CabHalf && Mathf.Abs(p.z) < CabHalf) return TowerZone.Cab;
                if (Mathf.Abs(p.x) < CatwalkOuter + 0.2f && Mathf.Abs(p.z) < CatwalkOuter + 0.2f) return TowerZone.Catwalk;
            }
            if (p.y > 0.25f && p.y < CabFloorY && StairwellXZ.Contains(new Vector2(p.x, p.z)))
                return p.y > Landings * LandingRise - 0.4f ? TowerZone.UnderHatch : TowerZone.Stairs;
            return TowerZone.Ground;
        }

        /// <summary>Roughly which landing a point on the stairs is at.</summary>
        public int LandingAt(Vector3 world)
        {
            float y = tower.InverseTransformPoint(world).y;
            return Mathf.Clamp(Mathf.FloorToInt(y / LandingRise + 0.3f), 0, Landings);
        }

        /// <summary>Is a world point standing on the (closed) hatch lid?</summary>
        public bool OnHatch(Vector3 world, float margin = 0.15f)
        {
            Vector3 p = tower.InverseTransformPoint(world);
            if (p.y < CabFloorY - 0.25f || p.y > CabFloorY + 0.6f) return false;
            return p.x > HatchXZ.xMin - margin && p.x < HatchXZ.xMax + margin &&
                   p.z > HatchXZ.yMin - margin && p.z < HatchXZ.yMax + margin;
        }

        public Vector3 HatchCentre => tower.TransformPoint(new Vector3(HatchXZ.center.x, CabFloorY - 0.05f, HatchXZ.center.y));
    }
}
