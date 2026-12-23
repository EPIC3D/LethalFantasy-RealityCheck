using System.Collections.Generic;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// One low-poly hologram: see-through faces and lines in three levels of detail, written in true metres and stored
    /// one unit tall. x runs to the right, y up, z away from the viewer (the front of a thing is at -z).
    /// </summary>
    internal sealed class HoloModel
    {
        internal const int Main = 0, Detail = 1, Fine = 2, None = -1;
        internal struct Edge { public Vector3 a, b; public int level; }

        internal readonly List<Edge> edges = new List<Edge>();
        internal readonly List<Vector3> tris = new List<Vector3>();
        /// <summary>Full width for a height of one, and twice how far it reaches towards the viewer.</summary>
        internal float width, depth;

        internal HoloModel Done(float height)
        {
            float k = 1f / height, mx = 0, mz = 0;
            for (int i = 0; i < edges.Count; i++)
            {
                var e = edges[i]; e.a *= k; e.b *= k; edges[i] = e;
                mx = Mathf.Max(mx, Mathf.Max(Mathf.Abs(e.a.x), Mathf.Abs(e.b.x)));
                mz = Mathf.Max(mz, Mathf.Max(-e.a.z, -e.b.z));
            }
            for (int i = 0; i < tris.Count; i++) tris[i] *= k;
            width = 2 * mx; depth = 2 * mz;
            return this;
        }

        internal static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);

        internal void Line(Vector3 a, Vector3 b, int level) { if (level != None) edges.Add(new Edge { a = a, b = b, level = level }); }

        internal void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            tris.Add(a); tris.Add(b); tris.Add(c);
            tris.Add(a); tris.Add(c); tris.Add(d);
        }

        internal void Loop(Vector3[] r, int level) { for (int i = 0; i < r.Length; i++) Line(r[i], r[(i + 1) % r.Length], level); }

        internal static Vector3[] Rect(float cx, float cz, float hx, float hz, float y) =>
            new[] { P(cx - hx, y, cz - hz), P(cx + hx, y, cz - hz), P(cx + hx, y, cz + hz), P(cx - hx, y, cz + hz) };

        internal static Vector3[] Ellipse(int n, float cx, float cz, float rx, float rz, float y)
        {
            var r = new Vector3[n];
            for (int i = 0; i < n; i++) { float a = i * 2 * Mathf.PI / n; r[i] = P(cx + Mathf.Sin(a) * rx, y, cz - Mathf.Cos(a) * rz); }
            return r;
        }

        /// <summary>The wall between two rings with the same number of points.</summary>
        internal void Loft(Vector3[] lo, Vector3[] hi, int posts, int every = 1)
        {
            for (int i = 0; i < lo.Length; i++)
            {
                int j = (i + 1) % lo.Length;
                Face(lo[i], lo[j], hi[j], hi[i]);
                if (i % every == 0) Line(lo[i], hi[i], posts);
            }
        }

        internal void Cap(Vector3[] r) { for (int i = 1; i + 1 < r.Length; i++) { tris.Add(r[0]); tris.Add(r[i]); tris.Add(r[i + 1]); } }

        /// <summary>A box, or a tapering one when the top half sizes differ.</summary>
        internal Vector3[][] Block(float cx, float cz, float hx, float hz, float y0, float y1, int level = Main, float topX = -1, float topZ = -1)
        {
            var lo = Rect(cx, cz, hx, hz, y0); var hi = Rect(cx, cz, topX < 0 ? hx : topX, topZ < 0 ? hz : topZ, y1);
            Loop(lo, level); Loop(hi, level);
            if (level == Fine) for (int i = 0; i < 4; i++) Line(lo[i], hi[i], level);   // no faces: they would stay when the lines are left out
            else { Loft(lo, hi, level); Cap(hi); }
            return new[] { lo, hi };
        }

        internal void Tip(Vector3[] r, Vector3 top, int level, int every = 1)
        {
            for (int i = 0; i < r.Length; i++)
            {
                tris.Add(r[i]); tris.Add(r[(i + 1) % r.Length]); tris.Add(top);
                if (i % every == 0) Line(r[i], top, level);
            }
        }

        internal void Tube(Vector3 a, Vector3 b, float r0, float r1, int n, int level)
        {
            Vector3 d = (b - a).normalized;
            Vector3 u = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized, w = Vector3.Cross(d, u);
            var lo = new Vector3[n]; var hi = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float t = i * 2 * Mathf.PI / n; Vector3 o = u * Mathf.Cos(t) + w * Mathf.Sin(t);
                lo[i] = a + o * r0; hi[i] = b + o * r1;
            }
            Loft(lo, hi, level); Loop(lo, level); Loop(hi, level);
        }

        /// <summary>A point on the wall a-b (bottom) c-d (top, d above a): u along, v up.</summary>
        internal static Vector3 On(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u, float v) =>
            Vector3.LerpUnclamped(Vector3.LerpUnclamped(a, b, u), Vector3.LerpUnclamped(d, c, u), v);

        /// <summary>Upright lines that split every wall of a four-sided block into n strips.</summary>
        internal void Ribs(Vector3[][] block, int n, int level)
        {
            for (int s = 0; s < 4; s++)
                for (int i = 1; i < n; i++)
                    Line(Vector3.Lerp(block[0][s], block[0][(s + 1) % 4], i / (float)n), Vector3.Lerp(block[1][s], block[1][(s + 1) % 4], i / (float)n), level);
        }

        /// <summary>Level lines that split a block into n floors.</summary>
        internal void Floors(Vector3[][] block, int n, int level)
        {
            for (int i = 1; i < n; i++)
            {
                var ring = new Vector3[block[0].Length];
                for (int s = 0; s < ring.Length; s++) ring[s] = Vector3.Lerp(block[0][s], block[1][s], i / (float)n);
                Loop(ring, level);
            }
        }

        /// <summary>A rectangle on a wall, given in parts of its width and height.</summary>
        internal void Pane(Vector3[][] block, int wall, float u0, float u1, float v0, float v1, int level)
        {
            Vector3 a = block[0][wall], b = block[0][(wall + 1) % 4], c = block[1][(wall + 1) % 4], d = block[1][wall];
            Loop(new[] { On(a, b, c, d, u0, v0), On(a, b, c, d, u1, v0), On(a, b, c, d, u1, v1), On(a, b, c, d, u0, v1) }, level);
        }

        internal void Panes(Vector3[][] block, int wall, int nu, int nv, float fillU, float fillV, int level, int fromRow = 0)
        {
            for (int j = fromRow; j < nv; j++)
                for (int i = 0; i < nu; i++)
                    Pane(block, wall, (i + 0.5f - fillU / 2) / nu, (i + 0.5f + fillU / 2) / nu, (j + 0.5f - fillV / 2) / nv, (j + 0.5f + fillV / 2) / nv, level);
        }
    }

    /// <summary>The things and mountains of the height examples, with just enough lines to be recognised;
    /// the Fine ones are only drawn on a big hologram. Each is made once, on first use.</summary>
    internal static class HoloModels
    {
        private const int Main = HoloModel.Main, Detail = HoloModel.Detail, Fine = HoloModel.Fine;
        private static readonly Dictionary<string, HoloModel> made = new Dictionary<string, HoloModel>();

        /// <summary>The model for a height example, or null when it has none (people, a curb).</summary>
        internal static HoloModel For(string n)
        {
            if (!made.TryGetValue(n, out var m)) made[n] = m = Make(n);
            return m;
        }

        internal const string Airliner = "airliner height", Cumulus = "low clouds", Cirrus = "cirrus clouds";

        /// <summary>Something built, to stand beside her at its real size (no animals, mountains or planes).</summary>
        internal static bool IsBuilding(string n) => n != "a giraffe" && n != Airliner && !HoloTable.IsMountain(n) && For(n) != null;

        private static HoloModel Make(string n)
        {
            switch (n)
            {
                case "a chair": return Chair();
                case "a stool": return Stool();
                case "a wine bottle": return Bottle();
                case "a giraffe": return Giraffe();
                case Airliner: return Plane();
                case "Table Mountain": return Block3D(2.8f, -0.8f, 0.2f, "493729262526303234384047595536513733313031323639435464696840564541403837414450616478745641605856525046506266719197715036717674726357626484979788604232929393877575929898979579553933929396979899979796968766525044949798989796959493898272756164809696969490898782818689868479");
                case "Mount Vesuvius": return Block3D(2.4f, -0.39f, 0.13f, "796566687075788078726660545149696668707481868885786962565249666670737685928190827365575350666771758089887684857566595551676670758089959092857568605551716769747886939993857467625551766769717481889088817366635751726768697176818381767066635751756868697172757775706764615650");
                case "Mount St. Helens": return Block3D(2.0f, -0.39f, 0.13f, "636876839178717070858781726965637078859483737373849183777267657280879485747675819386807667656977859188757575889385797366616672798492838289969184777266596470768591979997938979747064576269748288899290888376706461596267738082848786828075676459586166717578798180797570656258");
                case "Mount Olympus": return Block3D(2.0f, -0.39f, 0.13f, "686359666665707788898983705952716863697474768388919080676058767271718082819188939282746864807681778489909989858278706458828387878789948578787374726356818489878992949376726565646559798491939093949487806959555757788288939191889085796958544950798285878985858779736965554844");
                case "Mount Fuji": return Block3D(2.0f, -0.39f, 0.13f, "465056616874798080767368635752465158657280868887827670645854475258667684939692847771656055485460677482949394867871656055495461687685929992857871656056505561677481879186827670645955505561677277808382767266625754515560646870747675706662585550505558626365687070656358555248");
                case "Matterhorn": return Block3D(1.6f, -0.39f, 0.13f, "676564636161676361585350525561696764646264717069665751525666716765656569768474736658535459717369737170769985797564565556676772696666718579686664585758626263626164667378666664615860605960595759636975747264626061595857575453606366718073686365555656555251555966657084787167");
                case "Mont Blanc": return Block3D(1.8f, -0.39f, 0.13f, "696869717485887979848179696158677174727375888482868676666263636668697177889287888283827973585761646774899992837475757867545356607179899281777268716965434854597176818975756763676268374456636468728170656258565770365053565863647372605350536569313747555257586664554950566872");
                case "Kilimanjaro": return Block3D(2.4f, -0.39f, 0.13f, "626468706975808686848278757472646771727476909694888278767472676972747681929695898278757472697172767885949996918277747372707174767989979796898175727171707375778289959591857974706869707274778086898883807673696767697073797881828078767469676564697173767677767574727067656362");
                case "Denali": return Block3D(1.8f, -0.39f, 0.13f, "535364807880819091888175767158556675788084848688848176726150596775717278919192898273777361616568697380939995877569686862706869707688928785797464656556676060677480787675656752495548474647557468615659575554474544434346566775635654535349464544424554636574676052505460565555");
                case "Mount Everest": return Block3D(1.8f, -0.39f, 0.13f, "676864647072707682756658586562696768667581757375846960606659666465666878848281878270646058636467737074869990858982746561686872817979888883767679766767717070767574848376686273817868716873767372817865616164738071676869707171746669616161677267697373707273756461606062626570");
                case "a lighthouse": return Lighthouse();
                case Cumulus: return LowCloud();
                case Cirrus: return HighCloud();
                case "a house": return House();
                case "townhouse": return Townhouse();
                case "tower block": return TowerBlock();
                case "Statue of Liberty": return Liberty();
                case "high-rise": return HighRise();
                case "Big Ben": return BigBen();
                case "Washington Mon.": return Washington();
                case "Eiffel Tower": return Eiffel();
                case "Empire State": return EmpireState();
                case "Tokyo Skytree": return Skytree();
                case "Burj Khalifa": return Burj();
                default: return null;
            }
        }

        private static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);

        private static HoloModel Bottle()
        {
            var m = new HoloModel();
            float[][] rings = { new[] { 0f, 0.038f }, new[] { 0.19f, 0.038f }, new[] { 0.225f, 0.015f }, new[] { 0.3f, 0.014f } };
            for (int k = 0; k + 1 < rings.Length; k++)
            {
                var a = HoloModel.Ellipse(8, 0, 0, rings[k][1], rings[k][1], rings[k][0]); var b = HoloModel.Ellipse(8, 0, 0, rings[k + 1][1], rings[k + 1][1], rings[k + 1][0]);
                m.Loft(a, b, Main, 2); m.Loop(a, Main);
                if (k == 2) m.Loop(b, Main);
            }
            m.Loop(HoloModel.Ellipse(8, 0, 0, 0.038f, 0.038f, 0.06f), Detail); m.Loop(HoloModel.Ellipse(8, 0, 0, 0.038f, 0.038f, 0.15f), Detail);   // the label
            return m.Done(0.3f);
        }

        private static HoloModel Stool()
        {
            var m = new HoloModel();
            var lo = HoloModel.Ellipse(8, 0, 0, 0.17f, 0.17f, 0.41f); var hi = HoloModel.Ellipse(8, 0, 0, 0.17f, 0.17f, 0.45f);
            m.Loft(lo, hi, Detail); m.Loop(lo, Main); m.Loop(hi, Main); m.Cap(hi);
            var feet = HoloModel.Rect(0, 0, 0.16f, 0.16f, 0);
            var bar = new Vector3[4];
            for (int i = 0; i < 4; i++) { var top = P(feet[i].x * 0.65f, 0.41f, feet[i].z * 0.65f); m.Line(feet[i], top, Main); bar[i] = Vector3.Lerp(feet[i], top, 0.35f); }
            m.Loop(bar, Detail);
            return m.Done(0.45f);
        }

        private static HoloModel Chair()
        {
            var m = new HoloModel();
            m.Block(0, 0, 0.21f, 0.21f, 0.41f, 0.45f);
            foreach (var p in HoloModel.Rect(0, 0, 0.2f, 0.2f, 0)) m.Line(p, P(p.x, 0.41f, p.z), Main);
            var back = new[] { P(-0.2f, 0.45f, 0.2f), P(0.2f, 0.45f, 0.2f), P(0.2f, 0.9f, 0.25f), P(-0.2f, 0.9f, 0.25f) };
            m.Face(back[0], back[1], back[2], back[3]); m.Loop(back, Main);
            return m.Done(0.9f);
        }

        private static HoloModel Giraffe()
        {
            var m = new HoloModel();   // seen from the side, looking right
            m.Tube(P(-0.85f, 2.25f, 0), P(0.75f, 2.65f, 0), 0.45f, 0.58f, 6, Main);
            foreach (float z in new[] { -0.28f, 0.28f })
            {
                m.Tube(P(-0.75f, 2f, z), P(-0.8f, 0, z), 0.15f, 0.08f, 4, Detail); m.Tube(P(0.6f, 2.3f, z), P(0.62f, 0, z), 0.15f, 0.08f, 4, Detail);
                m.Line(P(-0.75f, 2f, z), P(-0.8f, 0, z), Main); m.Line(P(0.6f, 2.3f, z), P(0.62f, 0, z), Main);
                m.Line(P(1.42f, 5.12f, z * 0.3f), P(1.36f, 5.5f, z * 0.4f), Main);   // horns
            }
            m.Tube(P(0.7f, 2.8f, 0), P(1.4f, 4.95f, 0), 0.36f, 0.15f, 5, Main);
            m.Tube(P(1.3f, 5.03f, 0), P(1.95f, 4.75f, 0), 0.18f, 0.09f, 5, Main);
            m.Line(P(-0.9f, 2.5f, 0), P(-1.1f, 1.4f, 0), Detail);   // tail
            return m.Done(5.5f);
        }

        // a 70 m plane at its cruising height, true to scale: hardly more than a dot, but with its trail behind it
        private static HoloModel Plane()
        {
            var m = new HoloModel(); const float y = 11000f;
            m.Line(P(0, 0, 0), P(0, y - 60f, 0), Detail);
            m.Line(P(-35f, y, 0), P(35f, y, 0), Main);
            m.Line(P(-33f, y, 0), P(-38f, y + 14f, 0), Detail);
            foreach (int s in new[] { -1, 1 })
            {
                m.Line(P(8f, y, 0), P(-12f, y + 3f, s * 32f), Main); m.Line(P(-30f, y, 0), P(-37f, y + 2f, s * 11f), Detail);
                // two trails that start a little behind the engines, spread and fade
                m.Line(P(-110f, y, s * 10f), P(-1100f, y, s * 22f), Main);
                m.Line(P(-1100f, y, s * 22f), P(-2200f, y, s * 45f), Detail);
                m.Line(P(-2200f, y, s * 45f), P(-3300f, y, s * 80f), Fine);
            }
            return m.Done(y);
        }

        /// <summary>
        /// A block cut out of the real land around a summit, down to sea level, with true proportions: 15 x 9 heights,
        /// two digits each (99 = the summit), front row first. Elevations: NASA SRTM / ASTER and USGS 3DEP.
        /// </summary>
        private static HoloModel Block3D(float wide, float z0, float dz, string land)
        {
            const int nx = 15, nz = 9;
            var m = new HoloModel(); var g = new Vector3[nx, nz];
            int peak = 0;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int at = (j * nx + i) * 2, y = (land[at] - '0') * 10 + land[at + 1] - '0';
                    g[i, j] = P((i / (nx - 1f) - 0.5f) * wide, y / 99f, z0 + j * dz);
                    if (y == 99) peak = j;
                }
            Vector3 Foot(Vector3 p) => P(p.x, 0, p.z);
            void Wall(Vector3 a, Vector3 b) { m.Face(Foot(a), Foot(b), b, a); m.Line(a, b, Main); }
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    bool edgeZ = j == 0 || j == nz - 1, edgeX = i == 0 || i == nx - 1;
                    if (i + 1 < nx && edgeZ) Wall(g[i, j], g[i + 1, j]);
                    else if (i + 1 < nx) m.Line(g[i, j], g[i + 1, j], j == peak ? Main : j % 2 == 0 ? Detail : Fine);   // the skyline through the summit stands out
                    if (j + 1 < nz && edgeX) Wall(g[i, j], g[i, j + 1]);
                    else if (j + 1 < nz) m.Line(g[i, j], g[i, j + 1], i % 2 == 1 ? Detail : Fine);
                    if (i + 1 < nx && j + 1 < nz) m.Face(g[i, j], g[i + 1, j], g[i + 1, j + 1], g[i, j + 1]);
                    if (edgeX && edgeZ) m.Line(g[i, j], Foot(g[i, j]), Main);
                }
            m.Loop(new[] { Foot(g[0, 0]), Foot(g[nx - 1, 0]), Foot(g[nx - 1, nz - 1]), Foot(g[0, nz - 1]) }, Main);
            return m.Done(1f);
        }

        private static HoloModel Lighthouse()
        {
            var m = new HoloModel(); const int n = 8;
            Vector3[] Ring(float y, float rr) => HoloModel.Ellipse(n, 0, 0, rr, rr, y);
            m.Loft(Ring(0, 3f), Ring(15f, 1.9f), Main, 2); m.Loop(Ring(0, 3f), Main);
            for (int k = 1; k < 5; k++) m.Loop(Ring(3f * k, 3f - 0.22f * k), Detail);   // painted bands
            m.Loop(Ring(15f, 2.7f), Main); m.Loop(Ring(16f, 2.7f), Detail); m.Loft(Ring(15f, 2.7f), Ring(16f, 2.7f), Detail);   // the gallery
            m.Loft(Ring(15f, 1.4f), Ring(17.8f, 1.4f), Detail);   // the lamp room
            m.Loop(Ring(17.8f, 1.7f), Main); m.Tip(Ring(17.8f, 1.7f), P(0, 20f, 0), Main, 2);
            foreach (int s in new[] { -1, 1 })   // its beam
            {
                m.Line(P(s * 1.4f, 16.7f, 0), P(s * 5f, 17.5f, 0), Fine); m.Line(P(s * 1.4f, 16.5f, 0), P(s * 5f, 15.7f, 0), Fine);
            }
            return m.Done(20f);
        }

        // a fair-weather cloud, flat below and heaped above: the outline of four overlapping circles
        private static HoloModel LowCloud()
        {
            var m = new HoloModel(); const int seg = 28;
            float[][] puff = { new[] { -1.05f, 0.08f, 0.35f }, new[] { -0.5f, 0.2f, 0.5f }, new[] { 0.25f, 0.35f, 0.65f }, new[] { 0.95f, 0.1f, 0.42f } };   // x, y, radius
            Vector3 last = P(-1.4f, 0, 0);
            for (int i = 1; i <= seg; i++)
            {
                float x = Mathf.Lerp(-1.4f, 1.37f, i / (float)seg), y = 0;
                foreach (var q in puff) { float d = q[2] * q[2] - (x - q[0]) * (x - q[0]); if (d > 0) y = Mathf.Max(y, q[1] + Mathf.Sqrt(d)); }
                Vector3 p = P(x, i == seg ? 0 : y, 0);
                m.Line(last, p, Main); m.Face(P(last.x, 0, 0), P(p.x, 0, 0), p, last);
                last = p;
            }
            m.Line(P(-1.4f, 0, 0), last, Main);
            return m.Done(1f);
        }

        // ice clouds: long combed streaks, each with a hook at its head
        private static HoloModel HighCloud()
        {
            var m = new HoloModel();
            for (int k = 0; k < 6; k++)
            {
                float x0 = -1.1f + 0.36f * k, y0 = 0.12f + 0.27f * (k * 2 % 4) * 0.8f + 0.05f * k, len = 0.9f + 0.18f * (k % 3);
                Vector3 last = P(x0, y0 + 0.13f, 0);
                for (int i = 1; i <= 8; i++)
                {
                    float t = i / 8f; Vector3 p = P(x0 + len * (t * t * 0.9f + 0.1f * t) - 0.08f * Mathf.Sin(t * Mathf.PI), y0 + 0.13f * (1 - t) * (1 - t) + 0.12f * t * t, 0);
                    m.Line(last, p, i < 5 ? Main : Detail); last = p;
                }
            }
            return m.Done(1f);
        }

        private static HoloModel House()
        {
            var m = new HoloModel();
            var w = m.Block(0, 0, 2.7f, 2.2f, 0, 2.3f);
            const float ex = 2.95f, ez = 2.55f, ey = 2.15f, ry = 3.85f;   // the ridge runs left to right, the eaves stand out a little
            Vector3 a = P(-ex, ey, -ez), b = P(ex, ey, -ez), c = P(ex, ey, ez), d = P(-ex, ey, ez), r1 = P(-ex, ry, 0), r2 = P(ex, ry, 0);
            m.Face(a, b, r2, r1); m.Face(d, c, r2, r1);
            m.Loop(new[] { a, b, r2, r1 }, Main); m.Loop(new[] { d, c, r2, r1 }, Main);
            m.Block(1.6f, 0.5f, 0.25f, 0.25f, 3.3f, 4f, Detail);
            m.Pane(w, 0, 0.42f, 0.58f, 0, 0.87f, Detail);   // a two-metre door
            m.Pane(w, 0, 0.1f, 0.32f, 0.4f, 0.85f, Detail); m.Pane(w, 0, 0.68f, 0.9f, 0.4f, 0.85f, Detail);
            for (int i = 1; i < 5; i++)   // rows of tiles
            {
                m.Line(Vector3.Lerp(a, r1, i / 5f), Vector3.Lerp(b, r2, i / 5f), Fine); m.Line(Vector3.Lerp(d, r1, i / 5f), Vector3.Lerp(c, r2, i / 5f), Fine);
            }
            m.Pane(w, 0, 0.1f, 0.21f, 0.4f, 0.85f, Fine); m.Pane(w, 0, 0.68f, 0.79f, 0.4f, 0.85f, Fine);   // window bars
            m.Pane(w, 1, 0.35f, 0.65f, 0.4f, 0.85f, Fine); m.Pane(w, 3, 0.35f, 0.65f, 0.4f, 0.85f, Fine);
            return m.Done(4f);
        }

        private static HoloModel Townhouse()
        {
            var m = new HoloModel();
            const float hx = 2.7f, hz = 3f, wall = 7.8f;
            var w = m.Block(0, 0, hx, hz, 0, wall);
            Vector3 r1 = P(0, 10f, -hz), r2 = P(0, 10f, hz);   // the gable faces you
            m.Line(r1, r2, Main);
            for (int i = 0; i < 2; i++) { m.Line(w[1][i], r1, Main); m.Line(w[1][i + 2], r2, Main); }
            m.Face(w[1][0], w[1][3], r2, r1); m.Face(w[1][1], w[1][2], r2, r1);
            m.Panes(w, 0, 2, 3, 0.45f, 0.55f, Detail, 1);
            m.Pane(w, 0, 0.12f, 0.36f, 0, 0.27f, Detail); m.Pane(w, 0, 0.52f, 0.9f, 0.08f, 0.27f, Detail);
            m.Floors(w, 3, Fine);
            m.Panes(w, 2, 2, 3, 0.45f, 0.55f, Fine);
            m.Loop(new[] { P(-0.4f, 8.2f, -hz), P(0.4f, 8.2f, -hz), P(0.4f, 9f, -hz), P(-0.4f, 9f, -hz) }, Fine);
            m.Block(1.4f, 1.2f, 0.3f, 0.3f, 8.9f, 9.9f, Fine);
            return m.Done(10f);
        }

        private static HoloModel TowerBlock()
        {
            var m = new HoloModel();
            const float hx = 7f, hz = 5f, top = 27.5f; const int floors = 10;
            var w = m.Block(0, 0, hx, hz, 0, top);
            m.Panes(w, 0, 4, floors, 0.5f, 0.45f, Detail, 1);
            m.Pane(w, 0, 0.42f, 0.58f, 0, 0.09f, Detail);
            m.Block(1.5f, 0.5f, 2.4f, 2f, top, 30f, Detail);   // lift housing
            m.Floors(w, floors, Fine);
            m.Panes(w, 1, 2, floors, 0.35f, 0.45f, Fine, 1); m.Panes(w, 3, 2, floors, 0.35f, 0.45f, Fine, 1);
            for (int k = 1; k < floors; k++) m.Block(0, -hz - 0.5f, 1f, 0.5f, top * k / floors, top * k / floors + 1f, Fine);   // balconies
            return m.Done(30f);
        }

        private static HoloModel HighRise()
        {
            var m = new HoloModel();
            m.Block(0, 0, 11f, 9.5f, 0, 5f);
            var a = m.Block(0, 0, 9f, 8f, 5f, 44f); m.Ribs(a, 4, Detail);
            var b = m.Block(0, 0, 6.5f, 5.8f, 44f, 54f); m.Ribs(b, 3, Detail);
            m.Line(P(0, 54f, 0), P(0, 60f, 0), Main);
            m.Floors(a, 13, Fine); m.Floors(b, 3, Fine);
            return m.Done(60f);
        }

        private static HoloModel BigBen()
        {
            var m = new HoloModel();
            var shaft = m.Block(0, 0, 6f, 6f, 0, 50f); m.Ribs(shaft, 3, Detail);
            m.Block(0, 0, 7f, 7f, 50f, 64f);   // the clock stage
            for (int s = 0; s < 4; s++)
            {
                Vector3 n = s == 0 ? Vector3.back : s == 1 ? Vector3.right : s == 2 ? Vector3.forward : Vector3.left;
                Vector3 u = Vector3.Cross(Vector3.up, -n), c = n * 7f + Vector3.up * 57f;
                Vector3 At(float a, float r) => c + (u * Mathf.Sin(a) + Vector3.up * Mathf.Cos(a)) * r;
                for (int i = 0; i < 12; i++) m.Line(At(i * Mathf.PI / 6, 4.8f), At((i + 1) * Mathf.PI / 6, 4.8f), Main);
                for (int i = 0; i < 12; i++) { m.Line(At(i * Mathf.PI / 6, 3.9f), At(i * Mathf.PI / 6, 4.8f), Fine); m.Line(At(i * Mathf.PI / 6, 5.6f), At((i + 1) * Mathf.PI / 6, 5.6f), Fine); }
                m.Line(c, At(-Mathf.PI / 3, 2.4f), Main); m.Line(c, At(Mathf.PI / 3, 3.8f), Main);   // ten past ten
            }
            var belfry = m.Block(0, 0, 6.2f, 6.2f, 64f, 69f, Detail); m.Ribs(belfry, 6, Fine);
            var roof = m.Block(0, 0, 6.5f, 6.5f, 69f, 79f, Main, 3.1f, 3.1f); m.Ribs(roof, 3, Fine); m.Floors(roof, 3, Fine);
            m.Floors(shaft, 6, Fine);
            m.Block(0, 0, 3.1f, 3.1f, 79f, 83f, Detail);
            m.Tip(HoloModel.Rect(0, 0, 3.5f, 3.5f, 83f), P(0, 96f, 0), Main);
            return m.Done(96f);
        }

        private static HoloModel Washington()
        {
            var m = new HoloModel();
            const float b = 8.4f, t = 5.25f, sh = 152.4f;
            var w = m.Block(0, 0, b, b, 0, sh, Main, t, t);
            float at = Mathf.Lerp(b, t, 46f / sh);
            m.Loop(HoloModel.Rect(0, 0, at, at, 46f), Detail);   // where the marble changes colour
            m.Tip(w[1], P(0, 169f, 0), Main);
            m.Floors(w, 16, Fine);
            for (int s = 0; s < 4; s++) { m.Pane(w, s, 0.25f, 0.37f, 0.975f, 0.99f, Fine); m.Pane(w, s, 0.63f, 0.75f, 0.975f, 0.99f, Fine); }
            return m.Done(169f);
        }

        private static HoloModel Eiffel()
        {
            var m = new HoloModel();
            // outer half width of the tower and the width of one leg, by height
            float[] y = { 0, 28, 57, 86, 115, 176 };
            float[] o = { 62.5f, 47.3f, 35.4f, 26.3f, 20.3f, 12f };
            float[] g = { 25f, 21f, 17f, 14f, 11.8f, 12f };
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    for (int i = 0; i + 1 < y.Length; i++)
                    {
                        Vector3[] Leg(int k) => HoloModel.Rect(sx * (o[k] - g[k] / 2), sz * (o[k] - g[k] / 2), g[k] / 2, g[k] / 2, y[k]);
                        var a = Leg(i); var b = Leg(i + 1);
                        m.Loft(a, b, HoloModel.None);
                        if (i == 0) m.Loop(a, Main);
                        for (int s = 0; s < 4; s++)
                        {
                            int j = (s + 1) % 4;
                            bool outX = a[s].x * sx > o[i] - 0.1f, outZ = a[s].z * sz > o[i] - 0.1f;
                            if (outX && outZ) m.Line(a[s], b[s], Main);
                            else if (outX || outZ) m.Line(a[s], b[s], Detail);
                            // cross braces on the two outer faces
                            bool face = (outX && a[j].x * sx > o[i] - 0.1f) || (outZ && a[j].z * sz > o[i] - 0.1f);
                            if (face) { m.Line(a[s], b[j], Detail); m.Line(a[j], b[s], Detail); }
                            else m.Line(a[s], b[j], Fine);
                            m.Line(Vector3.Lerp(a[s], b[s], 0.5f), Vector3.Lerp(a[j], b[j], 0.5f), Fine); m.Line(b[s], b[j], Fine);
                        }
                    }
            // the single shaft above
            float[] yy = { 176, 208, 240, 276 }, oo = { 12f, 9f, 6.8f, 5f };
            for (int i = 0; i + 1 < yy.Length; i++)
            {
                var a = HoloModel.Rect(0, 0, oo[i], oo[i], yy[i]); var b = HoloModel.Rect(0, 0, oo[i + 1], oo[i + 1], yy[i + 1]);
                m.Loft(a, b, Main);
                for (int s = 0; s < 4; s++) { int j = (s + 1) % 4; m.Line(a[s], b[j], Detail); m.Line(a[j], b[s], Detail); }
                m.Floors(new[] { a, b }, 4, Fine);
            }
            m.Block(0, 0, 37.5f, 37.5f, 55f, 61f); m.Block(0, 0, 22f, 22f, 113f, 118f); m.Block(0, 0, 8f, 8f, 274f, 281f);   // platforms
            m.Tip(HoloModel.Rect(0, 0, 4f, 4f, 281f), P(0, 300f, 0), Detail);
            m.Line(P(0, 281f, 0), P(0, 330f, 0), Main);
            // the great arches between the legs, leaning with them
            for (int s = 0; s < 4; s++)
            {
                Vector3 Arch(float t)
                {
                    float a = Mathf.PI * t, x = -Mathf.Cos(a) * 37f, h = 12f + Mathf.Sin(a) * 36f;
                    float d = Mathf.Lerp(62.5f, 35.4f, Mathf.Pow(h / 57f, 0.85f));
                    return s == 0 ? P(x, h, -d) : s == 1 ? P(d, h, x) : s == 2 ? P(-x, h, d) : P(-d, h, -x);
                }
                for (int i = 0; i < 8; i++) m.Line(Arch(i / 8f), Arch((i + 1) / 8f), Main);
                for (int i = 3; i < 14; i++)
                {
                    var q = Arch(i / 16f);
                    m.Line(q, s % 2 == 0 ? P(q.x, 55f, s == 0 ? -36f : 36f) : P(s == 1 ? 36f : -36f, 55f, q.z), Fine);
                }   // hangers up to the first platform
            }
            return m.Done(330f);
        }

        private static HoloModel EmpireState()
        {
            var m = new HoloModel();
            var foot = m.Block(0, 0, 64.5f, 28.5f, 0, 25f); m.Ribs(foot, 8, Fine);
            var low = m.Block(0, 0, 45f, 23.5f, 25f, 90f); m.Ribs(low, 6, Fine); m.Floors(low, 5, Fine);
            var shaft = m.Block(0, 0, 33f, 20.5f, 90f, 275f); m.Ribs(shaft, 4, Detail);
            var high = m.Block(0, 0, 25f, 15.5f, 275f, 320f); m.Ribs(high, 4, Fine); m.Floors(high, 3, Fine);
            m.Floors(shaft, 14, Fine);
            m.Block(0, 0, 10f, 9f, 320f, 332f, Detail);
            var mast = m.Block(0, 0, 6.5f, 6.5f, 332f, 368f, Main, 4.8f, 4.8f);   // the mooring mast
            m.Tip(mast[1], P(0, 385f, 0), Main);
            m.Line(P(0, 385f, 0), P(0, 443f, 0), Main);
            return m.Done(443f);
        }

        private static HoloModel Skytree()
        {
            var m = new HoloModel(); const int n = 6;
            // a triangle on the ground that turns round towards the top
            Vector3[] Ring(float y)
            {
                float t = y / 340f; var r = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float a = i * 2 * Mathf.PI / n, rr = Mathf.Lerp(i % 2 == 0 ? 39f : 19.5f, 13.5f, t);
                    r[i] = P(Mathf.Sin(a) * rr, y, -Mathf.Cos(a) * rr);
                }
                return r;
            }
            const int levels = 5; var lo = Ring(0); m.Loop(lo, Main);
            for (int k = 1; k <= levels; k++)
            {
                var hi = Ring(340f * k / levels);
                m.Loft(lo, hi, Main, 2);
                for (int i = 0; i < n; i++) m.Line(lo[i], hi[(i + (k % 2 == 0 ? 1 : n - 1)) % n], Detail);   // the lattice
                for (int i = 0; i < n; i++) m.Line(lo[i], hi[(i + (k % 2 == 0 ? n - 1 : 1)) % n], Fine);
                m.Floors(new[] { lo, hi }, 2, Fine); m.Loop(hi, Fine);
                lo = hi;
            }
            void Drum(float y0, float r0, float y1, float r1, int sides, int level)
            {
                var a = HoloModel.Ellipse(sides, 0, 0, r0, r0, y0); var b = HoloModel.Ellipse(sides, 0, 0, r1, r1, y1);
                m.Loft(a, b, Detail); m.Loop(a, level); m.Loop(b, level);
            }
            Drum(338f, 15f, 355f, 27f, 10, Main); Drum(355f, 27f, 375f, 22f, 10, Main);   // the two decks
            Drum(375f, 10f, 440f, 9.5f, 6, Detail);
            Drum(438f, 11f, 448f, 18f, 10, Main); Drum(448f, 18f, 463f, 13f, 10, Main);
            Drum(463f, 6.5f, 500f, 5f, 6, Detail);
            m.Tip(HoloModel.Ellipse(4, 0, 0, 4f, 4f, 500f), P(0, 634f, 0), Main);
            return m.Done(634f);
        }

        private static HoloModel Burj()
        {
            var m = new HoloModel();
            // three wings around a core; one wing after the other steps back, winding up the tower
            Vector3[] Plan(float[] len, float hw, float y)
            {
                var r = new Vector3[9];
                for (int k = 0; k < 3; k++)
                {
                    float a = k * 2 * Mathf.PI / 3 + 0.5f, b = a - Mathf.PI / 3;
                    Vector3 d = P(Mathf.Sin(a), 0, -Mathf.Cos(a)), p = P(Mathf.Cos(a), 0, Mathf.Sin(a)) * hw, up = Vector3.up * y;
                    r[k * 3] = P(Mathf.Sin(b), 0, -Mathf.Cos(b)) * hw * 1.155f + up;
                    r[k * 3 + 1] = d * len[k] - p + up; r[k * 3 + 2] = d * len[k] + p + up;
                }
                return r;
            }
            var l = new[] { 52f, 52f, 52f }; float y0 = 0; const int tiers = 9;
            for (int i = 0; i < tiers; i++)
            {
                float y1 = 110f + 475f * i / (tiers - 1), hw = Mathf.Lerp(11f, 7f, i / (float)(tiers - 1));
                var lo = Plan(l, hw, y0); var hi = Plan(l, hw, y1);
                m.Loft(lo, hi, HoloModel.None); m.Cap(hi);
                for (int s = 0; s < 9; s++) m.Line(lo[s], hi[s], s % 3 == 0 ? Detail : Main);
                m.Loop(hi, Detail); if (i == 0) m.Loop(lo, Main);
                m.Floors(new[] { lo, hi }, i == 0 ? 6 : 3, Fine);
                l[i % 3] -= 14f; y0 = y1;
            }
            m.Tip(HoloModel.Ellipse(6, 0, 0, 7f, 7f, 585f), P(0, 740f, 0), Detail);
            m.Line(P(0, 585f, 0), P(0, 828f, 0), Main);
            return m.Done(828f);
        }

        private static HoloModel Liberty()
        {
            var m = new HoloModel(); const int n = 8;
            // the figure itself, heel to torch: 46 m (the pedestal is not counted)
            float[][] robe =   // height, half width, half depth
            {
                new[] { 0f, 5.3f, 4.6f }, new[] { 18f, 4.2f, 3.6f }, new[] { 25.5f, 4.1f, 2.9f }, new[] { 28f, 1.5f, 1.4f }, new[] { 29.2f, 1.3f, 1.3f },
            };
            for (int k = 0; k + 1 < robe.Length; k++)
            {
                var a = HoloModel.Ellipse(n, 0, 0, robe[k][1], robe[k][2], robe[k][0]); var b = HoloModel.Ellipse(n, 0, 0, robe[k + 1][1], robe[k + 1][2], robe[k + 1][0]);
                m.Loft(a, b, Detail);
                m.Line(a[2], b[2], Main); m.Line(a[6], b[6], Main);
                if (k < 3) m.Loop(a, k == 0 ? Main : Detail);
                if (k < 2) for (int i = 0; i < n; i++)   // folds of the robe
                    for (int q = 1; q < 3; q++) m.Line(Vector3.Lerp(a[i], a[(i + 1) % n], q / 3f), Vector3.Lerp(b[i], b[(i + 1) % n], q / 3f), Fine);
            }
            m.Line(P(3.6f, 26f, -1.7f), P(0, 20.5f, -3.7f), Main); m.Line(P(0, 20.5f, -3.7f), P(-4.4f, 14f, -1.6f), Main);   // the cloak across the body
            // head and crown
            var h0 = HoloModel.Ellipse(6, 0, 0, 1.2f, 1.3f, 29.2f); var h1 = HoloModel.Ellipse(6, 0, 0, 1.8f, 1.9f, 31.4f); var h2 = HoloModel.Ellipse(6, 0, 0, 2.1f, 2.2f, 33f);
            m.Loft(h0, h1, Main); m.Loft(h1, h2, Main); m.Loop(h2, Main); m.Loop(h1, Detail); m.Cap(h2);
            for (int i = -3; i <= 3; i++)   // seven rays
            {
                float a = i * 0.42f; Vector3 d = P(Mathf.Sin(a), Mathf.Cos(a), -0.2f), o = P(0, 32.6f, 0);
                m.Line(o + d * 1.8f, o + d * 4.7f, Main);
            }
            // the raised right arm and the torch (on the viewer's left)
            Vector3 hand = P(-5.5f, 38.5f, -0.5f), elbow = P(-4.8f, 31.5f, -0.3f);
            m.Tube(P(-3f, 25.4f, 0), elbow, 1.6f, 1.2f, 4, Main); m.Tube(elbow, hand, 1.2f, 0.7f, 4, Main);
            var g0 = HoloModel.Ellipse(6, -5.5f, -0.5f, 0.6f, 0.6f, 38.5f); var g1 = HoloModel.Ellipse(6, -5.5f, -0.5f, 1.8f, 1.8f, 41.5f);
            m.Loft(g0, g1, Detail); m.Loop(g1, Main);
            var f0 = HoloModel.Ellipse(4, -5.5f, -0.5f, 1.2f, 1.2f, 43f);
            m.Tip(f0, P(-5.5f, 41.5f, -0.5f), Main); m.Tip(f0, P(-5.5f, 46f, -0.5f), Main); m.Loop(f0, Detail);
            // the left arm holding the tablet
            m.Tube(P(3.3f, 25.4f, 0), P(5.2f, 20.5f, -1f), 1.5f, 1.3f, 4, Detail); m.Tube(P(5.2f, 20.5f, -1f), P(4.6f, 18.8f, -3.7f), 1.2f, 0.8f, 4, Detail);
            Vector3 tu = P(1.95f, 0.45f, 0.4f), tv = P(-0.8f, 3.4f, 0.5f), tn = Vector3.Cross(tu, tv).normalized * 0.35f, tc = P(4.6f, 21.4f, -4f);
            var s0 = new[] { tc - tu - tv - tn, tc + tu - tv - tn, tc + tu + tv - tn, tc - tu + tv - tn };
            var s1 = new[] { s0[0] + tn * 2, s0[1] + tn * 2, s0[2] + tn * 2, s0[3] + tn * 2 };
            m.Loft(s0, s1, Detail); m.Loop(s0, Main); m.Loop(s1, Detail); m.Cap(s0);
            for (int i = 0; i < 3; i++) m.Line(tc - tn * 1.05f - tu * 0.6f + tv * (0.4f - 0.35f * i), tc - tn * 1.05f + tu * 0.6f + tv * (0.4f - 0.35f * i), Fine);   // writing on the tablet
            m.Line(P(0, 31.4f, -1.9f), P(0, 30.7f, -2.2f), Fine); m.Line(P(0, 30.7f, -2.2f), P(0, 30.5f, -1.6f), Fine);   // nose
            return m.Done(46f);
        }
    }
}
