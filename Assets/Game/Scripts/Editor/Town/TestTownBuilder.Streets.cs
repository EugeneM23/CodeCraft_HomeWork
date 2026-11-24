using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// The town's road network and what stands along it by rule: street lamps by the kerb at a regular spacing (both
    /// sides of the wider streets, staggered; one side of the narrow ones) and on every corner of every junction, never
    /// in a driveway's mouth or at a gate; power lines on poles at the back of the pavement along the residential
    /// streets; a hydrant at each junction; stop signs on the minor approaches, traffic lights at the main crossroads.
    /// </summary>
    public static partial class TestTownBuilder
    {
        private const float KERB = VoxelTerrain.KERB;

        /// <summary>A street: centre line A→B (along X or Z), carriageway half-width, pavement width, rank (3 main .. 1 minor), its lamp side.</summary>
        private readonly struct Street
        {
            public readonly string Name;
            public readonly Vector2 A, B;
            public readonly float Half, Side;
            public readonly int Rank;

            /// <summary>Which pavement carries a narrow street's lamps: +1 the left of A→B (north / west), -1 the right.</summary>
            public readonly int LampSide;

            public Street(string name, float ax, float az, float bx, float bz, float half, float side, int rank, int lampSide)
            {
                Name = name;
                A = new Vector2(ax, az);
                B = new Vector2(bx, bz);
                Half = half;
                Side = side;
                Rank = rank;
                LampSide = lampSide;
            }

            public bool AlongX => Mathf.Abs(B.y - A.y) < 0.01f;
            public Vector2 Dir => (B - A).normalized;

            /// <summary>Left of A→B.</summary>
            public Vector2 Normal => new(-Dir.y, Dir.x);

            /// <summary>From the centre line to the back of the pavement.</summary>
            public float Edge => Half + KERB + Side;

            public float Length => (B - A).magnitude;
        }

        private static readonly Street[] Streets =
        {
            new("Main Street", -HALF_MAP, 0f, HALF_MAP, 0f, 3.5f, 3f, 3, 0),
            new("Mill Road", -18f, -HALF_MAP, -18f, HALF_MAP, 3f, 2.2f, 2, 0),
            new("Oak Street", -HALF_MAP, 34f, HALF_MAP, 34f, 2.75f, 2f, 1, 1),
            new("Elm Street", -HALF_MAP, -40f, HALF_MAP, -40f, 2.75f, 2f, 1, -1),
            new("Station Road", 40f, -40f, 40f, 0f, 2.75f, 2f, 1, -1),
            new("Birch Lane", 26f, 34f, 26f, HALF_MAP, 2.5f, 1.6f, 1, 1)
        };

        private const int MAIN = 0, MILL = 1, OAK = 2, ELM = 3, STATION = 4, BIRCH = 5;

        /// <summary>Where an E-W street (Ew) and a N-S street (Ns) meet.</summary>
        private readonly struct Junction
        {
            public readonly Vector2 At;
            public readonly int Ew, Ns;

            public Junction(Vector2 at, int ew, int ns)
            {
                At = at;
                Ew = ew;
                Ns = ns;
            }

            /// <summary>Whether the street goes on from the junction toward +1 or -1 (east/north) along its own axis.</summary>
            public bool Arm(int street, int sign)
            {
                Street s = Streets[street];
                float here = s.AlongX ? At.x : At.y;
                float lo = Mathf.Min(s.AlongX ? s.A.x : s.A.y, s.AlongX ? s.B.x : s.B.y);
                float hi = Mathf.Max(s.AlongX ? s.A.x : s.A.y, s.AlongX ? s.B.x : s.B.y);
                return sign > 0 ? hi > here + 1f : lo < here - 1f;
            }
        }

        private static List<Junction> Junctions()
        {
            var list = new List<Junction>();
            for (int i = 0; i < Streets.Length; i++)
            for (int j = 0; j < Streets.Length; j++)
            {
                Street a = Streets[i], b = Streets[j];
                if (!a.AlongX || b.AlongX)
                    continue;
                float x = b.A.x, z = a.A.y;
                bool onA = x >= Mathf.Min(a.A.x, a.B.x) - 0.01f && x <= Mathf.Max(a.A.x, a.B.x) + 0.01f;
                bool onB = z >= Mathf.Min(b.A.y, b.B.y) - 0.01f && z <= Mathf.Max(b.A.y, b.B.y) + 0.01f;
                if (onA && onB)
                    list.Add(new Junction(new Vector2(x, z), i, j));
            }

            return list;
        }

        private static readonly List<Vector2> s_lamps = new();

        private static void PlaceStreetFurniture()
        {
            List<Junction> junctions = Junctions();
            CornerLamps(junctions);
            StreetLamps(junctions);
            PowerLines();
            Signs(junctions);
            Hydrants(junctions);
        }

        /// <summary>A lamp on every corner of every junction, where both streets' pavements meet, past the rounded kerb.</summary>
        private static void CornerLamps(List<Junction> junctions)
        {
            foreach (Junction j in junctions)
            {
                Street ew = Streets[j.Ew], ns = Streets[j.Ns];
                foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                {
                    // A corner only where both streets go on that way (a T's far side is a plain pavement).
                    if (!j.Arm(j.Ew, sx) || !j.Arm(j.Ns, sz))
                        continue;
                    var at = new Vector2(j.At.x + sx * (ns.Half + KERB + 1.3f), j.At.y + sz * (ew.Half + KERB + 1.3f));
                    TryLamp(at, Vector2.right * sx, 0f);
                }
            }
        }

        /// <summary>Lamps by the kerb along each street: wide ones both sides staggered, narrow ones on their lamp side.</summary>
        private static void StreetLamps(List<Junction> junctions)
        {
            for (int i = 0; i < Streets.Length; i++)
            {
                Street s = Streets[i];
                float spacing = s.Rank >= 3 ? 24f : 26f;
                int[] sides = s.Rank >= 2 ? new[] { 1, -1 } : new[] { s.LampSide };
                foreach (int side in sides)
                {
                    float start = side > 0 || s.Rank < 2 ? spacing * 0.5f : spacing;
                    for (float t = start; t < s.Length - 2f; t += spacing)
                    {
                        Vector2 p = s.A + s.Dir * t + s.Normal * side * (s.Half + KERB + 0.45f);
                        if (NearJunction(junctions, i, p, 3f))
                            continue;
                        TryLamp(p, s.Dir, s.AlongX ? 0f : 90f);
                    }
                }
            }
        }

        /// <summary>Whether a point of street <paramref name="street"/> lies within a crossing street's pavement plus <paramref name="margin"/>.</summary>
        private static bool NearJunction(List<Junction> junctions, int street, Vector2 p, float margin)
        {
            foreach (Junction j in junctions)
            {
                if (j.Ew != street && j.Ns != street)
                    continue;
                Street other = Streets[j.Ew == street ? j.Ns : j.Ew];
                float d = Streets[street].AlongX ? Mathf.Abs(p.x - j.At.x) : Mathf.Abs(p.y - j.At.y);
                if (d < other.Edge + margin)
                    return true;
            }

            return false;
        }

        /// <summary>A lamp here, or a little along <paramref name="along"/> to clear a driveway, a gate or another lamp.</summary>
        private static bool TryLamp(Vector2 p, Vector2 along, float yaw)
        {
            foreach (float shift in new[] { 0f, 1.5f, -1.5f, 3f, -3f })
            {
                Vector2 q = p + along * shift;
                if (Mathf.Abs(q.x) > HALF_MAP - 1f || Mathf.Abs(q.y) > HALF_MAP - 1f || Blocked(q, 0.8f))
                    continue;
                bool close = false;
                foreach (Vector2 l in s_lamps)
                    close |= (l - q).sqrMagnitude < 9f;
                if (close)
                    return false;
                s_lamps.Add(q);
                Prop(TownPropKind.StreetLamp, new Vector3(q.x, 0f, q.y), yaw, pavement: true);
                return true;
            }

            return false;
        }

        private static bool Blocked(Vector2 q, float margin)
        {
            foreach (Rect r in s_keepClear)
                if (q.x > r.xMin - margin && q.x < r.xMax + margin && q.y > r.yMin - margin && q.y < r.yMax + margin)
                    return true;
            return false;
        }

        /// <summary>
        /// Power lines along the residential streets, on the pavement across from the lamps: wooden poles at the back of
        /// the pavement every 20-30 m, three wires from each pole to the next, the last pole on its own.
        /// </summary>
        private static void PowerLines()
        {
            Line(OAK, -1);
            Line(ELM, 1);
        }

        /// <summary>Poles along a street every 24-28 m, kept out of junctions, driveway mouths and the map's last metres.</summary>
        private static void Line(int street, int side)
        {
            Street s = Streets[street];
            List<Junction> junctions = Junctions();
            var poles = new List<float>();
            float z0 = s.A.y + side * (s.Edge - 0.35f);
            for (float x = -HALF_MAP + 3f; x < HALF_MAP - 2f; x += 26f)
            {
                foreach (float shift in new[] { 0f, 2f, -2f, 4f, -4f })
                {
                    var q = new Vector2(x + shift, z0);
                    if (q.x < -HALF_MAP + 2f || q.x > HALF_MAP - 2f || NearJunction(junctions, street, q, 2f) || Blocked(q, 0.6f))
                        continue;
                    poles.Add(q.x);
                    break;
                }
            }

            Line(street, side, poles.ToArray());
        }

        private static void Line(int street, int side, float[] at)
        {
            Street s = Streets[street];
            float z = s.A.y + side * (s.Edge - 0.35f);
            for (int i = 0; i + 1 < at.Length; i++)
            {
                float length = at[i + 1] - at[i];
                Prop(TownPropKind.PowerSpan, new Vector3(at[i] - 0.2f + length * 0.5f, 0f, z), 0f, length, pavement: true);
            }

            Prop(TownPropKind.PowerPole, new Vector3(at[^1], 0f, z), 90f, pavement: true);
        }

        /// <summary>
        /// Stop signs on the minor street's approaches to a junction, traffic lights on every approach to the main
        /// crossroads; each on the right-hand pavement before the stop line, facing the traffic that comes.
        /// </summary>
        private static void Signs(List<Junction> junctions)
        {
            foreach (Junction j in junctions)
            {
                bool lights = Streets[j.Ew].Rank >= 3 && Streets[j.Ns].Rank >= 2;
                foreach (int street in new[] { j.Ew, j.Ns })
                {
                    int other = street == j.Ew ? j.Ns : j.Ew;
                    bool minor = Streets[street].Rank < Streets[other].Rank || (Streets[street].Rank == Streets[other].Rank && !j.Arm(street, 1) | !j.Arm(street, -1));
                    if (!lights && !minor)
                        continue;
                    Street s = Streets[street];
                    Vector2 axis = s.AlongX ? Vector2.right : Vector2.up;
                    foreach (int arm in new[] { -1, 1 })
                    {
                        if (!j.Arm(street, arm))
                            continue;
                        Vector2 d = -arm * axis;                       // travelling toward the junction
                        var right = new Vector2(d.y, -d.x);
                        Vector2 p = j.At - d * (Streets[other].Half + KERB + 4.2f) + right * (s.Half + KERB + 0.5f);
                        float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                        if (Blocked(p, 0.3f))
                            continue;
                        Prop(lights ? TownPropKind.TrafficLight : TownPropKind.StopSign, new Vector3(p.x, 0f, p.y), yaw, pavement: true);
                        KeepClear(p.x - 0.5f, p.y - 0.5f, p.x + 0.5f, p.y + 0.5f);
                    }
                }
            }
        }

        /// <summary>A hydrant at each junction, on one corner's pavement by the kerb, a little past the corner lamp.</summary>
        private static void Hydrants(List<Junction> junctions)
        {
            foreach (Junction j in junctions)
            {
                Street ew = Streets[j.Ew], ns = Streets[j.Ns];
                foreach (int sx in new[] { 1, -1 })
                {
                    int sz = j.Arm(j.Ns, 1) ? 1 : -1;
                    if (!j.Arm(j.Ew, sx))
                        continue;
                    var p = new Vector2(j.At.x + sx * (ns.Edge + 1.6f), j.At.y + sz * (ew.Half + KERB + 0.5f));
                    if (Blocked(p, 0.4f))
                        continue;
                    Prop(TownPropKind.Hydrant, new Vector3(p.x, 0f, p.y), 0f, pavement: true);
                    break;
                }
            }
        }
    }
}
