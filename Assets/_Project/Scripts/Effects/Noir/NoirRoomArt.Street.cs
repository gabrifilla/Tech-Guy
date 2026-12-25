using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Pieces of the street around the drawn rooms: kerb, parked cars, rails, shops and the landmarks of each family. All of it stands off
/// the floor of the fight and in greys darker than the outlines that matter there. <see cref="NoirRunArt"/> decides what stands where.
/// </summary>
public sealed partial class NoirRoomArt
{
    internal const float StreetLevel = -.08f, KerbWidth = .34f;

    /// <summary>What gives a place its trade. Names are taken in order, one per shop.</summary>
    internal sealed class Trade
    {
        public string[] Names = System.Array.Empty<string>();
        /// <summary>Share of the kerb with parked cars and of the shops with the shutter down.</summary>
        public float Cars = .4f, Closed = .12f;
        /// <summary>The widest front is a cinema, or carries a clock over the door.</summary>
        public bool Cinema, Clock;
        /// <summary>No shops: back doors and blinds.</summary>
        public bool Back;
    }

    private sealed partial class Batch
    {
        private const float Pale = .66f, Mid = .42f, Dim = .26f, Ink = .025f;
        private readonly NoirTones _tones = new NoirTones();
        private readonly Flat _shopLight = new Flat();
        private readonly List<CombineInstance> _cars = new List<CombineInstance>();
        private Trade _trade = new Trade(); private int _named, _firstName;
        public NoirTones Tones => _tones;

        public void Follow(Trade trade) { _trade = trade; _firstName = _random.Next(0, 97); }
        private string NextName() => _trade.Names.Length == 0 ? null : _trade.Names[(_firstName + _named++) % _trade.Names.Length];

        private static Quaternion Facing(Vector2 way) => Quaternion.LookRotation(V3(way));

        // ------------------------------------------------------------------ kerb

        /// <summary>Blocks of stone along the edge of the floor, on the outside, with a dark line that parts them from the street.</summary>
        public void Kerb(in Stretch s)
        {
            int blocks = Mathf.Max(1, Mathf.RoundToInt(s.Length / 1.25f)); Vector2 a = s.A, b = s.B, outA = s.OutA, outB = s.OutB;
            Vector3 P(float t, float away, float y) => V3(Vector2.Lerp(a + outA * away, b + outB * away, t), y);
            for (int i = 0; i < blocks; i++)
            {
                float from = (i + (i == 0 ? 0f : .02f)) / blocks, to = (i + (i == blocks - 1 ? 1f : .98f)) / blocks;
                _tones.Quad(P(from, 0f, .02f), P(from, KerbWidth, .02f), P(to, KerbWidth, .02f), P(to, 0f, .02f), Range(.36f, .48f));
            }
            _tones.Quad(P(0f, -.01f, .012f), P(0f, KerbWidth + .14f, .012f), P(1f, KerbWidth + .14f, .012f), P(1f, -.01f, .012f), .01f);
        }

        /// <summary>Rail of iron over these points.</summary>
        public void Rail(IReadOnlyList<Vector2> line, float height = .8f)
        {
            float walked = 0f; int post = 0;
            for (int i = 0; i + 1 < line.Count; i++)
            {
                Vector2 a = line[i], b = line[i + 1]; float length = (b - a).magnitude; if (length < .01f) continue;
                _tones.Bar(V3(a, height), V3(b, height), .055f, Pale); _tones.Bar(V3(a, .18f), V3(b, .18f), .035f, Mid);
                for (; walked <= length; walked += .28f, post++) { var at = Vector2.Lerp(a, b, walked / length); bool thick = post % 6 == 0; _tones.Bar(V3(at, .02f), V3(at, thick ? height + .12f : height), thick ? .075f : .026f, thick ? Pale * .75f : Mid); }
                walked -= length;
            }
            var end = line[line.Count - 1]; _tones.Bar(V3(end, .02f), V3(end, height + .12f), .075f, Pale * .75f);
        }

        /// <summary>Bollards at these points, with a chain between neighbours.</summary>
        public void Chain(IReadOnlyList<Vector2> posts)
        {
            for (int i = 0; i < posts.Count; i++)
            {
                Vector3 at = V3(posts[i]); _iron.Loft(at, Quaternion.identity, 8, (0f, .12f), (.1f, .1f), (.62f, .085f), (.72f, .04f)); _tones.Ring(at + Vector3.up * .56f, .095f, .05f, .8f, 8);
                if (i + 1 == posts.Count) continue;
                Vector3 next = V3(posts[i + 1]), before = at + Vector3.up * .56f;
                for (int k = 1; k <= 6; k++) { Vector3 link = Vector3.Lerp(at, next, k / 6f) + Vector3.up * (.56f - .22f * Mathf.Sin(Mathf.PI * k / 6f)); _tones.Bar(before, link, .04f, Mid); before = link; }
            }
        }

        // ------------------------------------------------------------------ street furniture

        public void Car(Vector2 at, Vector2 way, bool lights)
        {
            var g = _style.meshes; if (!g.car) return;
            var pose = Matrix4x4.TRS(V3(at, StreetLevel), Facing(way), Vector3.one); _cars.Add(new CombineInstance { transform = pose });
            if (!lights) return;
            foreach (float side in new[] { -.62f, .62f }) _tones.Disc(pose.MultiplyPoint3x4(new Vector3(side, .8f, 2.345f)), pose.MultiplyVector(Vector3.right), Vector3.up, .15f, 1f, .5f);
            Beam(V3(at + way * 2.4f, StreetLevel + .02f), way, 1.1f, 2.6f, 5.5f);
        }

        /// <summary>Light lying on the floor, fading away from its source.</summary>
        private void Beam(Vector3 from, Vector2 way, float near, float far, float length)
        {
            Vector3 across = V3(new Vector2(way.y, -way.x)), end = from + V3(way) * length;
            _shopLight.Quad(from - across * near * .5f, end - across * far * .5f, end + across * far * .5f, from + across * near * .5f, 0f);
        }

        private void Crate(Vector3 foot, Quaternion turn, Vector3 size, float tone)
        {
            _walls.Block(foot + Vector3.up * size.y * .5f, size, turn); _tones.Edges(foot, size + new Vector3(.02f, .01f, .02f), turn, .045f, tone); Vector3 h = size * .5f + Vector3.one * .015f;
            for (int s = -1; s <= 1; s += 2)
            {
                _tones.Bar(foot + turn * new Vector3(-h.x, .06f, s * h.z), foot + turn * new Vector3(h.x, size.y - .06f, s * h.z), .035f, tone * .62f);
                _tones.Bar(foot + turn * new Vector3(s * h.x, .06f, -h.z), foot + turn * new Vector3(s * h.x, size.y - .06f, h.z), .035f, tone * .62f);
            }
            for (int i = 1; i < 4; i++) _tones.Bar(foot + turn * new Vector3((i / 4f - .5f) * size.x, size.y + .012f, -h.z), foot + turn * new Vector3((i / 4f - .5f) * size.x, size.y + .012f, h.z), .025f, tone * .5f);
        }
        public void Crate(Vector2 at, float yaw, float size) => Crate(V3(at, StreetLevel), Quaternion.Euler(0f, yaw, 0f), new Vector3(size, size * .95f, size), Pale);

        /// <summary>Cover of the fight as a pile of crates or a closed stall. Exactly the size of its collider, with the bright outline of what matters.</summary>
        public void CoverCrate(Vector3 size, bool stall)
        {
            Vector3 foot = Vector3.down * size.y * .5f; var turn = Quaternion.identity; Solid(Vector3.zero, size);
            if (!stall)
            {
                // Two crates side by side: a line where they meet and a brace on each.
                bool wide = size.x >= size.z; float length = wide ? size.x : size.z, cut = Mathf.Max(size.x, size.z) > Mathf.Min(size.x, size.z) * 1.35f ? .12f : 0f; int count = cut > 0f ? 2 : 1; Vector3 half = size * .5f + Vector3.one * .012f;
                for (int face = -1; face <= 1; face += 2)
                {
                    Vector3 P(float t, float y) => wide ? new Vector3((t - .5f) * length, y * size.y - size.y * .5f, face * half.z) : new Vector3(face * half.x, y * size.y - size.y * .5f, (t - .5f) * length);
                    for (int i = 0; i < count; i++) { float a = i / (float)count, b = (i + 1f) / count; if (i > 0) _tones.Bar(P(a, 0f), P(a, 1f), .055f, .85f); _tones.Bar(P(a + .02f, .04f), P(b - .02f, .96f), .045f, .55f); }
                    Vector3 Q(float t, float y) => wide ? new Vector3(face * half.x, y * size.y - size.y * .5f, (t - .5f) * size.z) : new Vector3((t - .5f) * size.x, y * size.y - size.y * .5f, face * half.z);
                    _tones.Bar(Q(.03f, .04f), Q(.97f, .96f), .045f, .55f);
                }
                for (int i = 1; i < 5; i++) { float t = i / 5f - .5f; bool middle = false; _tones.Bar(new Vector3(wide ? t * size.x : -half.x, half.y, wide ? -half.z : t * size.z), new Vector3(wide ? t * size.x : half.x, half.y, wide ? half.z : t * size.z), middle ? .05f : .025f, .4f); }
                if (count == 2) _tones.Bar(new Vector3(wide ? 0f : -half.x, half.y + .01f, wide ? -half.z : 0f), new Vector3(wide ? 0f : half.x, half.y + .01f, wide ? half.z : 0f), .055f, .85f);
                return;
            }
            Awning(foot + Vector3.up * (size.y + .012f), turn, size.x, size.z);
            for (int s = -1; s <= 1; s += 2) for (int i = 1; i < 5; i++) _tones.Bar(foot + new Vector3(-size.x * .48f, size.y * i / 5.4f, s * (size.z * .5f + .012f)), foot + new Vector3(size.x * .48f, size.y * i / 5.4f, s * (size.z * .5f + .012f)), .03f, .34f);

            // Flat striped cloth over the closed stall.
            void Awning(Vector3 centre, Quaternion q, float width, float depth)
            {
                int stripes = Mathf.Max(4, Mathf.RoundToInt(width / .4f));
                for (int i = 0; i < stripes; i++)
                {
                    float a = (i / (float)stripes - .5f) * width, b = ((i + 1f) / stripes - .5f) * width; float tone = i % 2 == 0 ? .82f : .04f;
                    _tones.Quad(centre + q * new Vector3(a, 0f, -depth * .5f), centre + q * new Vector3(a, 0f, depth * .5f), centre + q * new Vector3(b, 0f, depth * .5f), centre + q * new Vector3(b, 0f, -depth * .5f), tone);
                    for (int s = -1; s <= 1; s += 2) _tones.Quad(centre + q * new Vector3(a, 0f, s * (depth * .5f + .015f)), centre + q * new Vector3(b, 0f, s * (depth * .5f + .015f)), centre + q * new Vector3(b, -.24f, s * (depth * .5f + .015f)), centre + q * new Vector3(a, -.24f, s * (depth * .5f + .015f)), tone);
                }
            }
        }

        public void Bin(Vector2 at)
        {
            Vector3 foot = V3(at, StreetLevel); _iron.Loft(foot, Quaternion.identity, 10, (0f, .27f), (.72f, .33f)); _iron.Loft(foot, Quaternion.identity, 10, (.72f, .35f), (.82f, .12f));
            _tones.Ring(foot + Vector3.up * .73f, .34f, .045f, .8f); _tones.Ring(foot + Vector3.up * .3f, .305f, .03f, Mid);
        }

        public void Hydrant(Vector2 at)
        {
            Vector3 foot = V3(at, StreetLevel); _iron.Loft(foot, Quaternion.identity, 10, (0f, .24f), (.1f, .24f)); _iron.Loft(foot, Quaternion.identity, 10, (.1f, .16f), (.62f, .16f)); _iron.Loft(foot, Quaternion.identity, 10, (.62f, .21f), (.72f, .2f), (.86f, .1f), (.95f, .04f));
            for (int s = -1; s <= 1; s += 2) _iron.Loft(foot + new Vector3(s * .16f, .5f, 0f), Quaternion.Euler(0f, 0f, -s * 90f), 8, (0f, .09f), (.12f, .09f));
            _tones.Ring(foot + Vector3.up * .67f, .22f, .035f, Pale, 10); _tones.Ring(foot + Vector3.up * .1f, .25f, .035f, Mid, 10);
        }

        /// <summary>Bench with its back to the street; local x is its length.</summary>
        public void Bench(Vector2 at, Vector2 outward)
        {
            var turn = Facing(outward); Vector3 P(float x, float y, float z) => V3(at) + turn * new Vector3(x, y, z);
            for (int i = 0; i < 3; i++) _tones.Bar(P(-.85f, .45f, -.18f + i * .16f), P(.85f, .45f, -.18f + i * .16f), .1f, .5f - i * .05f);
            for (int i = 0; i < 2; i++) _tones.Bar(P(-.85f, .65f + i * .18f, .26f + i * .04f), P(.85f, .65f + i * .18f, .26f + i * .04f), .09f, .6f);
            for (int s = -1; s <= 1; s += 2) { _tones.Bar(P(s * .7f, StreetLevel, -.18f), P(s * .7f, .45f, -.18f), .05f, Dim); _tones.Bar(P(s * .7f, StreetLevel, .2f), P(s * .7f, .86f, .3f), .05f, Dim); }
        }

        /// <summary>Closed market stall: goods under a striped roof on four posts.</summary>
        public void Stall(Vector2 at, Vector2 outward, float width)
        {
            var turn = Facing(outward); Vector3 P(float x, float y, float z) => V3(at, StreetLevel) + turn * new Vector3(x, y, z); const float deep = .65f;
            Crate(V3(at, StreetLevel), turn, new Vector3(width - .3f, .85f, .9f), Mid); int stripes = Mathf.Max(4, Mathf.RoundToInt(width / .36f));
            for (int s = -1; s <= 1; s += 2) for (int z = -1; z <= 1; z += 2) _tones.Bar(P(s * width * .47f, 0f, z * deep), P(s * width * .47f, 1.75f, z * deep), .05f, Mid);
            for (int i = 0; i < stripes; i++)
            {
                float a = (i / (float)stripes - .5f) * width, b = ((i + 1f) / stripes - .5f) * width, tone = i % 2 == 0 ? .7f : .05f;
                for (int z = -1; z <= 1; z += 2)
                { _tones.Quad(P(a, 1.75f, z * deep), P(a, 2.1f, 0f), P(b, 2.1f, 0f), P(b, 1.75f, z * deep), tone); _tones.Quad(P(a, 1.55f, z * deep), P(a, 1.75f, z * deep), P(b, 1.75f, z * deep), P(b, 1.55f, z * deep), tone); }
            }
        }

        /// <summary>Small round shop with a pointed roof, its name towards the camera.</summary>
        public void Kiosk(Vector2 at, string name)
        {
            Vector3 foot = V3(at, StreetLevel); var turn = Quaternion.Euler(0f, 22.5f, 0f); const float r = 1.05f; float face = r * Mathf.Cos(Mathf.PI / 8f);
            _walls.Loft(foot, turn, 8, (0f, r), (2.1f, r)); _iron.Loft(foot, turn, 8, (2.1f, 1.45f), (2.2f, 1.4f)); _iron.Loft(foot, turn, 8, (2.2f, 1.4f), (2.75f, .12f)); _tones.Ring(foot + Vector3.up * 2.12f, 1.44f, .05f, Pale, 8);
            for (int i = -1; i <= 1; i++)
            {
                var side = Quaternion.Euler(0f, i * 45f, 0f); Vector3 P(float x, float y) => foot + side * new Vector3(x, y, -face - .02f);
                _tones.Quad(P(-.32f, .95f), P(-.32f, 1.7f), P(.32f, 1.7f), P(.32f, .95f), .62f, NoirTones.Light); Frame(P, -.32f, .32f, .95f, 1.7f, .8f);
            }
            _tones.Quad(foot + new Vector3(-.95f, 1.74f, -1.52f), foot + new Vector3(-.95f, 2.16f, -1.52f), foot + new Vector3(.95f, 2.16f, -1.52f), foot + new Vector3(.95f, 1.74f, -1.52f), .03f);
            _tones.Text(name, foot + new Vector3(0f, 1.95f, -1.54f), Vector3.right, Vector3.up, .29f, .9f, .3f);
        }

        /// <summary>Tram stop: a roof on two posts, a bench and a glass back.</summary>
        public void Shelter(Vector2 at, Vector2 outward)
        {
            var turn = Facing(outward); Vector3 P(float x, float y, float z) => V3(at, StreetLevel) + turn * new Vector3(x, y, z); const float half = 1.7f;
            for (int s = -1; s <= 1; s += 2) { _tones.Bar(P(s * half, 0f, .5f), P(s * half, 2.05f, .5f), .08f, Mid); _tones.Bar(P(s * half, 0f, -.5f), P(s * half, 2.05f, -.5f), .05f, Mid); }
            _iron.Block(P(0f, 2.12f, 0f), new Vector3(half * 2f + .4f, .1f, 1.4f), turn); _tones.Edges(P(0f, 2.06f, 0f), new Vector3(half * 2f + .42f, .12f, 1.42f), turn, .05f, Pale);
            for (int i = 0; i < 3; i++) { float a = -half + i * half * 2f / 3f + .06f; _tones.Quad(P(a, .5f, .5f), P(a, 1.8f, .5f), P(a + 1.02f, 1.8f, .5f), P(a + 1.02f, .5f, .5f), .17f); Frame((x, y) => P(x, y, .5f), a, a + 1.02f, .5f, 1.8f, Mid); }
            for (int i = 0; i < 2; i++) _tones.Bar(P(-1.2f, .45f, .1f + i * .16f), P(1.2f, .45f, .1f + i * .16f), .1f, .5f);
            Text("BONDE", P(0f, 2.36f, 0f), outward, .3f); _tones.Bar(P(-1f, 2.17f, 0f), P(-1f, 2.5f, 0f), .04f, Mid); _tones.Bar(P(1f, 2.17f, 0f), P(1f, 2.5f, 0f), .04f, Mid);
        }

        // Word on a board across the street line, turned to whichever side the camera is.
        private void Text(string word, Vector3 centre, Vector2 outward, float height, float tone = .9f)
        { Vector3 right = V3(new Vector2(outward.y, -outward.x)); if (right.x < 0f) right = -right; _tones.Text(word, centre, right, Vector3.up, height, tone, .3f); }

        /// <summary>Street clock on a post, no light on the floor: it must not pass for a lamp.</summary>
        public void Clock(Vector2 at, float height)
        {
            Vector3 foot = V3(at, StreetLevel); _iron.Loft(foot, Quaternion.identity, 8, (0f, .2f), (.3f, .15f)); _iron.Loft(foot, Quaternion.identity, 8, (.3f, .07f), (height - .42f, .06f));
            Dial(foot + new Vector3(0f, height, 0f), Vector3.right, new Vector3(0f, .94f, .34f), .42f);
        }

        private void Dial(Vector3 centre, Vector3 right, Vector3 up, float radius)
        {
            Vector3 back = Vector3.Cross(up, right).normalized; if (back.z > 0f) back = -back; // towards the camera
            _tones.Disc(centre, right, up, radius * 1.16f, .02f); _tones.Disc(centre + back * .015f, right, up, radius * 1.16f, .8f, NoirTones.Paint, radius * 1.05f); _tones.Disc(centre + back * .015f, right, up, radius, .8f, NoirTones.Light);
            for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; Vector3 way = right * Mathf.Sin(a) + up * Mathf.Cos(a); _tones.Bar(centre + back * .03f + way * radius * .78f, centre + back * .03f + way * radius * .9f, radius * (i % 3 == 0 ? .1f : .05f), .03f); }
            // Ten to two, as in every shop window.
            foreach (var (turn, length) in new[] { (-60f, .5f), (62f, .72f) }) { float a = turn * Mathf.Deg2Rad; _tones.Bar(centre + back * .035f, centre + back * .035f + (right * Mathf.Sin(a) + up * Mathf.Cos(a)) * radius * length, radius * .09f, .03f); }
        }

        public void TrafficLight(Vector2 at)
        {
            Vector3 foot = V3(at, StreetLevel); _iron.Loft(foot, Quaternion.identity, 8, (0f, .17f), (.2f, .13f)); _iron.Loft(foot, Quaternion.identity, 8, (.2f, .06f), (1.9f, .05f));
            _walls.Block(foot + Vector3.up * 2.35f, new Vector3(.42f, 1f, .34f), Quaternion.identity); _tones.Edges(foot + Vector3.up * 1.85f, new Vector3(.44f, 1f, .36f), Quaternion.identity, .04f, Pale);
            for (int i = 0; i < 3; i++) _tones.Disc(foot + new Vector3(0f, 2.05f + i * .3f, -.19f), Vector3.right, Vector3.up, .11f, i == 0 ? .95f : .2f, i == 0 ? .5f : NoirTones.Paint, 0f, 12);
        }

        /// <summary>Stairs of the underground, open away from the room, with rails on the other sides.</summary>
        public void Metro(Vector2 at, Vector2 outward)
        {
            var turn = Facing(outward); Vector3 P(float x, float y, float z) => V3(at) + turn * new Vector3(x, y, z); const float half = 1.05f, deep = 1.5f;
            _tones.Quad(P(-half, -.05f, -deep), P(-half, -.05f, deep), P(half, -.05f, deep), P(half, -.05f, -deep), .005f);
            for (int i = 0; i < 7; i++) { float z = deep - .15f - i * .38f; _tones.Bar(P(-half + .06f, -.04f, z), P(half - .06f, -.04f, z), .09f, .5f * (1f - i / 7f)); }
            for (int s = -1; s <= 1; s += 2) RailLine(P(s * half, 0f, deep), P(s * half, 0f, -deep));
            RailLine(P(-half, 0f, -deep), P(half, 0f, -deep));
            for (int s = -1; s <= 1; s += 2) _tones.Bar(P(s * half, -.05f, 0f), P(s * half, 2.1f, 0f), .09f, Mid);
            _walls.Block(P(0f, 2.05f, 0f), new Vector3(half * 2f + .3f, .5f, .12f), turn); _tones.Edges(P(0f, 1.8f, 0f), new Vector3(half * 2f + .32f, .5f, .14f), turn, .045f, .85f);
            float towards = outward.y > 0f ? -.085f : .085f; Text("METRÔ", P(0f, 2.02f, towards), outward, .27f, .95f);

            void RailLine(Vector3 a, Vector3 b)
            {
                Vector3 up = Vector3.up * .85f; _tones.Bar(a + up, b + up, .06f, Pale); int posts = Mathf.CeilToInt((b - a).magnitude / .3f);
                for (int i = 0; i <= posts; i++) { Vector3 p = Vector3.Lerp(a, b, i / (float)posts); _tones.Bar(p + Vector3.down * .05f, p + up, i % 4 == 0 ? .06f : .026f, Mid); }
            }
        }

        /// <summary>Round table with an umbrella and two chairs: the café is open.</summary>
        public void Table(Vector2 at)
        {
            Vector3 foot = V3(at, StreetLevel); _iron.Loft(foot, Quaternion.identity, 8, (0f, .05f), (1.75f, .04f)); _iron.Loft(foot, Quaternion.identity, 12, (.68f, .5f), (.74f, .5f)); _tones.Ring(foot + Vector3.up * .74f, .5f, .04f, Pale, 14);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * .25f, b = a + Mathf.PI * .25f; Vector3 P(float t, float r, float y) => foot + new Vector3(Mathf.Sin(t) * r, y, Mathf.Cos(t) * r); Vector3 top = foot + Vector3.up * 1.9f;
                _tones.Quad(top, P(a, .95f, 1.55f), P(b, .95f, 1.55f), top, i % 2 == 0 ? .74f : .05f);
            }
            for (int s = -1; s <= 1; s += 2) _iron.Block(foot + new Vector3(s * .85f, .24f, .1f), new Vector3(.4f, .48f, .4f), Quaternion.Euler(0f, 12f * s, 0f));
        }

        // ------------------------------------------------------------------ alley

        /// <summary>Low brick wall just outside the floor.</summary>
        public void LowWall(Vector2 a, Vector2 b, Vector2 outward, float height)
        {
            const float thick = .3f; Vector2 middle = (a + b) * .5f + outward * thick * .5f; float length = (b - a).magnitude; var turn = Facing(outward);
            _walls.Block(V3(middle, height * .5f), new Vector3(length, height, thick), turn);
            _tones.Quad(V3(a, height + .005f), V3(b, height + .005f), V3(b + outward * thick, height + .005f), V3(a + outward * thick, height + .005f), .36f);
            for (int i = 0; i <= 1; i++) { Vector2 off = outward * thick * i; _tones.Bar(V3(a + off, height + .01f), V3(b + off, height + .01f), .045f, .8f); _tones.Bar(V3(a + off, i * StreetLevel + .02f), V3(b + off, i * StreetLevel + .02f), .035f, Mid); }
        }

        public void Pillar(Vector2 at, Vector2 way)
        {
            var turn = Facing(way); Vector3 foot = V3(at); _walls.Block(foot + Vector3.up * .82f, new Vector3(.42f, 1.7f, .42f), turn); _tones.Edges(foot, new Vector3(.44f, 1.68f, .44f), turn, .05f, .85f);
            _iron.Loft(foot, turn, 8, (1.68f, .1f), (1.78f, .17f), (1.95f, .13f), (2.02f, .02f));
        }

        // ------------------------------------------------------------------ floor of the passages and paint

        public void Zebra(Vector2 from, Vector2 way, Vector2 across, float length, float width, float y, float tone)
        {
            int bars = Mathf.Max(2, Mathf.RoundToInt(length / .78f)); float gap = length / bars;
            for (int i = 0; i < bars; i++)
            {
                Vector2 near = from + way * gap * (i + .22f), far = from + way * gap * (i + .78f), half = across * width * .5f;
                _tones.Quad(V3(near - half, y), V3(far - half, y), V3(far + half, y), V3(near + half, y), tone * Range(.94f, 1.04f));
            }
        }
        public void Paint(Vector2 a, Vector2 b, float width, float y, float tone)
        { Vector2 side = (b - a).normalized; side = new Vector2(side.y, -side.x) * width * .5f; _tones.Quad(V3(a - side, y), V3(b - side, y), V3(b + side, y), V3(a + side, y), tone); }

        // ------------------------------------------------------------------ shops

        private void Frame(System.Func<float, float, Vector3> at, float x0, float x1, float y0, float y1, float tone)
        { _tones.Bar(at(x0, y0), at(x1, y0), .05f, tone); _tones.Bar(at(x0, y1), at(x1, y1), .05f, tone); _tones.Bar(at(x0, y0), at(x0, y1), .05f, tone); _tones.Bar(at(x1, y0), at(x1, y1), .05f, tone); }

        private void Front(System.Func<float, float, float, Vector3> at, float x0, float x1, float y0, float y1, float z, float tone, float left = NoirTones.Paint)
            => _tones.Quad(at(x0, y0, z), at(x0, y1, z), at(x1, y1, z), at(x1, y0, z), tone, left);

        /// <summary>Ground floor of a front that faces the camera: window, awning, door and a name. Nothing hangs over floor the camera would lose.</summary>
        private void Shop(System.Func<float, float, float, Vector3> at, Quaternion turn, float width, float facing, float height, bool widest, bool board)
        {
            float reach = Mathf.Min(.6f, 2.1f * facing);
            if (widest && _trade.Cinema && width >= 4.6f) { _trade.Cinema = false; Cinema(at, turn, width, reach); return; } // one to a room
            if (width < 3.5f)
            {
                // One stretch of a curve: a window or a door.
                if (width >= 1.9f && _random.NextDouble() < .68) { Glass(at, -width * .5f + .25f, width * .5f - .25f); Awning(at, -width * .5f + .12f, width * .5f - .12f, reach); }
                else Door(at, 0f);
                if (board) Name(at, width + .2f, 3.12f, height);
                return;
            }
            bool closed = _random.NextDouble() < _trade.Closed; float glass = closed ? 2.7f : Mathf.Min(Range(2.2f, 2.8f), width - 1.9f), used = glass + .4f + 1.1f; bool second = !closed && width - used > glass * .8f + .8f; float other = second ? Mathf.Min(glass, width - used - .8f) : 0f;
            if (second) used += other + .4f;
            float x = -used * .5f; bool doorFirst = !second && _random.NextDouble() < .5;
            if (doorFirst) { Door(at, x + .55f); x += 1.5f; }
            if (closed) Shutter(at, x, x + glass); else { Glass(at, x, x + glass); Awning(at, x - .15f, x + glass + .15f, reach); }
            x += glass + .4f; if (!doorFirst) { Door(at, x + .55f); x += 1.5f; }
            if (second) { Glass(at, x, x + other); Awning(at, x - .15f, x + other + .15f, reach); }
            if (widest && _trade.Clock && height > 4.4f) { Vector3 right = at(1f, 0f, 0f) - at(0f, 0f, 0f); _trade.Clock = false; Dial(at(0f, 3.75f, -.12f), right, Vector3.up, .78f); return; }
            Name(at, width, 3.14f, height);
        }

        private void Name(System.Func<float, float, float, Vector3> at, float width, float y, float height)
        {
            // The next name that fits this front.
            string name = null; float size = 0f; for (int i = 0; i < _trade.Names.Length && size < .3f; i++) { name = NextName(); size = Mathf.Min(.46f, (width - .5f) / NoirTones.WidthOf(name)); }
            if (size < .3f) return;
            Vector3 right = (at(1f, 0f, 0f) - at(0f, 0f, 0f)).normalized; _tones.Text(name, at(0f, Mathf.Min(y, height - .3f), -.06f), right, Vector3.up, size, .92f, .22f);
        }

        private void Glass(System.Func<float, float, float, Vector3> at, float x0, float x1)
        {
            const float low = .55f, high = 2.2f; Front(at, x0, x1, low, high, -.03f, .66f, NoirTones.Light); Frame((x, y) => at(x, y, -.05f), x0, x1, low, high, .88f);
            int panes = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 1.1f)); for (int i = 1; i < panes; i++) { float x = Mathf.Lerp(x0, x1, i / (float)panes); _tones.Bar(at(x, low, -.05f), at(x, high, -.05f), .05f, .03f); }
            for (float x = x0 + .2f; x < x1 - .25f; x += .42f) Front(at, x, x + .22f, low + .02f, low + Range(.25f, .6f), -.042f, .05f);
            Vector3 Ground(float x, float z) => at(x, .012f, z); float grow = (x1 - x0) * .22f;
            _shopLight.Quad(Ground(x0, -.08f), Ground(x0 - grow, -3.2f), Ground(x1 + grow, -3.2f), Ground(x1, -.08f), Range(0f, .85f));
        }

        private void Door(System.Func<float, float, float, Vector3> at, float x)
        {
            Front(at, x - .5f, x + .5f, .02f, 2.25f, -.03f, .16f); Frame((u, y) => at(u, y, -.05f), x - .5f, x + .5f, .02f, 2.25f, .88f);
            Front(at, x - .32f, x + .32f, 1.05f, 2.02f, -.04f, _random.NextDouble() < .6 ? .62f : .02f, NoirTones.Light); _tones.Bar(at(x + .38f, 1f, -.05f), at(x + .38f, 1.15f, -.05f), .06f, .9f);
        }

        private void Shutter(System.Func<float, float, float, Vector3> at, float x0, float x1)
        { for (int i = 0; i < 11; i++) Front(at, x0, x1, .06f + i * .2f, .18f + i * .2f, -.03f, .25f); Frame((x, y) => at(x, y, -.05f), x0, x1, .02f, 2.3f, .7f); }

        private void Awning(System.Func<float, float, float, Vector3> at, float x0, float x1, float reach)
        {
            const float low = 2.4f, high = 2.8f; int stripes = Mathf.Max(3, Mathf.RoundToInt((x1 - x0) / .42f)); if (stripes % 2 == 0) stripes++;
            for (int i = 0; i < stripes; i++)
            {
                float a = Mathf.Lerp(x0, x1, i / (float)stripes), b = Mathf.Lerp(x0, x1, (i + 1f) / stripes), tone = i % 2 == 0 ? .8f : .03f;
                _tones.Quad(at(a, low, -reach), at(a, high, -.04f), at(b, high, -.04f), at(b, low, -reach), tone); _tones.Quad(at(a, low - .18f, -reach), at(a, low, -reach), at(b, low, -reach), at(b, low - .18f, -reach), tone);
            }
            _tones.Bar(at(x0, low, -reach), at(x1, low, -reach), .04f, .85f); _tones.Bar(at(x0, low, -reach), at(x0, high, -.05f), .04f, .85f); _tones.Bar(at(x1, low, -reach), at(x1, high, -.05f), .04f, .85f);
        }

        private void Cinema(System.Func<float, float, float, Vector3> at, Quaternion turn, float width, float reach)
        {
            float half = Mathf.Min(width * .5f - .25f, 3f); Vector3 right = turn * Vector3.right;
            for (int i = 0; i < 3; i++) { float a = -1.5f + i * 1.02f; Front(at, a, a + .94f, .05f, 2.15f, -.03f, .72f, NoirTones.Light); Frame((x, y) => at(x, y, -.05f), a, a + .94f, .05f, 2.15f, .05f); }
            for (int s = -1; s <= 1; s += 2) if (half > 2.3f) { float x = s * (half - .35f); Front(at, x - .32f, x + .32f, .8f, 1.95f, -.03f, .5f, NoirTones.Light); _tones.Disc(at(x, 1.5f, -.045f), right, Vector3.up, .2f, .05f, NoirTones.Paint, 0f, 12); Front(at, x - .22f, x + .22f, .92f, 1.2f, -.045f, .05f); Frame((u, y) => at(u, y, -.05f), x - .32f, x + .32f, .8f, 1.95f, .85f); }
            // The lit box over the doors, letters in black on it and a row of bulbs under them.
            float front = -Mathf.Max(reach, .12f); _iron.Block(at(0f, 2.82f, front * .5f), new Vector3(half * 2f, .8f, -front), turn);
            Front(at, -half, half, 2.42f, 3.22f, front - .02f, .86f, NoirTones.Light); Frame((x, y) => at(x, y, front - .03f), -half, half, 2.42f, 3.22f, .95f);
            _tones.Text("CINEMA", at(0f, 2.84f, front - .05f), right, Vector3.up, Mathf.Min(.52f, (half * 2f - .5f) / NoirTones.WidthOf("CINEMA")), .02f, 1f);
            for (float x = -half + .15f; x < half; x += .3f) for (int row = 0; row < 2; row++) _tones.Disc(at(x, row == 0 ? 2.34f : 3.3f, front - .03f), right, Vector3.up, .055f, 1f, NoirTones.Light, 0f, 6);
            Vector3 Ground(float x, float z) => at(x, .012f, z); _shopLight.Quad(Ground(-half + .4f, -.08f), Ground(-half - .5f, -3.6f), Ground(half + .5f, -3.6f), Ground(half - .4f, -.08f), 0f);
        }

        // ------------------------------------------------------------------ roofs

        /// <summary>Block across the street, seen from above. <paramref name="way"/> points away from the room.</summary>
        public void Roof(Vector2 foot, Vector2 way, float width, float depth, float height)
        {
            var turn = Facing(way); Vector3 centre = V3(foot + way * depth * .5f); var size = new Vector3(width, height, depth); Vector3 P(float x, float y, float z) => centre + turn * new Vector3(x, y, z);
            _walls.Block(centre + Vector3.up * (height * .5f - .05f), new Vector3(width, height + .1f, depth), turn); _tones.Edges(centre + Vector3.up * StreetLevel, size - Vector3.up * StreetLevel, turn, .06f, Pale);
            float x = width * .5f, z = depth * .5f; _tones.Quad(P(-x, height + .01f, -z), P(-x, height + .01f, z), P(x, height + .01f, z), P(x, height + .01f, -z), .14f);
            x -= .4f; z -= .4f; Vector3[] rim = { P(-x, height + .03f, -z), P(-x, height + .03f, z), P(x, height + .03f, z), P(x, height + .03f, -z) }; for (int i = 0; i < 4; i++) _tones.Bar(rim[i], rim[(i + 1) % 4], .035f, .34f);
            // Blinds on the wall that the camera sees.
            float best = 0f; int seen = 0; for (int i = 0; i < 4; i++) { float south = -(turn * Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward).z; if (south > best) { best = south; seen = i; } }
            var side = turn * Quaternion.Euler(0f, seen * 90f + 180f, 0f); float along = seen % 2 == 0 ? width : depth, off = (seen % 2 == 0 ? depth : width) * .5f;
            if (height > 3f) Windows((u, y, w) => centre + side * new Vector3(u, y, w - off), side, along, Mathf.Max(1, Mathf.FloorToInt((height - .7f) / Storey)), 0, false, true);
            if (width < 3.5f || depth < 3f) return;
            int count = width * depth > 34f ? 2 : 1; double roll = _random.NextDouble();
            for (int i = 0; i < count; i++) RoofThing(P((count == 1 ? 0f : i == 0 ? -.24f : .24f) * width + Range(-.3f, .3f), height, Range(-.2f, .1f) * depth), turn, (roll + i * .37) % 1.0);
        }

        private void RoofThing(Vector3 foot, Quaternion turn, double kind)
        {
            Vector3 P(float x, float y, float z) => foot + turn * new Vector3(x, y, z);
            if (kind < .42)
            {
                var size = new Vector3(1.7f, .32f, 1.1f); _walls.Block(foot + Vector3.up * .16f, size, turn); _tones.Edges(foot, size, turn, .05f, Pale); bool lit = _random.NextDouble() < .6;
                for (int i = 0; i < 4; i++) { float x = i % 2 == 0 ? -.8f : .05f, z = i < 2 ? -.5f : .05f; _tones.Quad(P(x, .34f, z), P(x, .34f, z + .45f), P(x + .75f, .34f, z + .45f), P(x + .75f, .34f, z), lit ? .58f : .2f, NoirTones.Light); }
            }
            else if (kind < .72)
            {
                _walls.Block(foot + Vector3.up * .5f, new Vector3(.8f, 1f, .6f), turn); _tones.Edges(foot, new Vector3(.82f, 1f, .62f), turn, .05f, Pale);
                for (int s = -1; s <= 1; s += 2) _iron.Loft(P(s * .2f, 0f, 0f), turn, 8, (1f, .12f), (1.3f, .1f));
            }
            else
            {
                for (int i = 0; i < 4; i++) _tones.Bar(P(i % 2 == 0 ? -.5f : .5f, 0f, i < 2 ? -.5f : .5f), P(i % 2 == 0 ? -.5f : .5f, .6f, i < 2 ? -.5f : .5f), .06f, Mid);
                _walls.Loft(foot, turn, 12, (.55f, .8f), (1.5f, .78f)); _iron.Loft(foot, turn, 12, (1.5f, .86f), (1.85f, .05f)); foreach (float y in new[] { .65f, 1.05f, 1.45f }) _tones.Ring(foot + Vector3.up * y, .81f, .035f, Mid, 14);
            }
        }

        // ------------------------------------------------------------------ meshes

        /// <summary>Like Flush, with the greys of the street: bright outlines stay for what matters in the fight.</summary>
        public void FlushCity(Transform parent)
        {
            var m = _style.materials; var edge = m.greyEdge ? m.greyEdge : m.edge;
            if (_light.Points.Count > 0) Add(parent, "Luz das persianas", _light.ToMesh("Luz das persianas"), m.windowLight, false);
            if (_shopLight.Points.Count > 0 && m.shopLight) Add(parent, "Luz das vitrines", _shopLight.ToMesh("Luz das vitrines"), m.shopLight, false);
            if (_windows.Points.Count > 0) Add(parent, "Janelas", _windows.ToMesh("Janelas"), m.window, false);
            if (_walls.VertexCount > 0) Add(parent, "Paredes", _walls.ToMesh("Paredes noir"), m.wall, false);
            if (_iron.VertexCount > 0) Add(parent, "Ferragens", _iron.ToMesh("Ferragens noir"), m.iron, false);
            if (_edges.VertexCount > 0) Add(parent, "Contorno", _edges.ToMesh("Contorno noir"), edge, false);
            if (!_tones.IsEmpty && m.tone) Add(parent, "Tons", _tones.ToMesh("Tons da rua"), m.tone, false);
            if (_cars.Count == 0) return;
            var g = _style.meshes; Add(parent, "Carros", Cars(g.car), m.wall, true); Add(parent, "Contorno dos carros", Cars(g.carOutline), edge, false); if (m.tone) Add(parent, "Vidros dos carros", Cars(g.carTrim), m.tone, false);

            Mesh Cars(Mesh source)
            {
                var all = _cars.ToArray(); for (int i = 0; i < all.Length; i++) all[i].mesh = source;
                var mesh = new Mesh { name = source.name, indexFormat = IndexFormat.UInt32 }; mesh.CombineMeshes(all, true, true); return mesh;
            }
        }
    }

    /// <summary>The car that closes a crossing, front along local z, with the bright outline of what matters. Returns the part that moves.</summary>
    internal static Transform GateCar(Transform parent, NoirStyle style)
    {
        var car = new GameObject("Carro").transform; car.SetParent(parent, false); var m = style.materials; var g = style.meshes; if (!g.car) return car;
        Vector3 none = Vector3.zero; NoirTramLook.Piece("Lataria", car, g.car, m.wall, none, Quaternion.identity, Vector3.one, true); NoirTramLook.Piece("Contorno", car, g.carOutline, m.edge, none, Quaternion.identity, Vector3.one, false); if (!m.tone) return car;
        NoirTramLook.Piece("Vidros", car, g.carTrim, m.tone, none, Quaternion.identity, Vector3.one, false);
        var lamps = new NoirTones(); for (int s = -1; s <= 1; s += 2) lamps.Disc(new Vector3(s * .62f, .8f, 2.345f), Vector3.right, Vector3.up, .17f, 1f, .5f); NoirTramLook.Piece("Faróis", car, lamps.ToMesh("Faróis"), m.tone, none, Quaternion.identity, Vector3.one, false);
        if (!m.shopLight) return car;
        var beam = new Mesh { name = "Facho no chão", vertices = new[] { new Vector3(-.6f, 0f, 2.45f), new Vector3(-1.5f, 0f, 7.5f), new Vector3(1.5f, 0f, 7.5f), new Vector3(.6f, 0f, 2.45f) }, uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, uv2 = new Vector2[4], normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }, triangles = new[] { 0, 1, 2, 0, 2, 3 } }; beam.RecalculateBounds();
        NoirTramLook.Piece("Facho", car, beam, m.shopLight, Vector3.up * (StreetLevel + .03f), Quaternion.identity, Vector3.one, false); return car;
    }

    /// <summary>Two iron leaves that meet in the middle, each turning on its own side. Local z is the way they open.</summary>
    internal static void GateLeaves(Transform parent, NoirStyle style, float width, out Transform left, out Transform right)
    {
        float leaf = width * .5f - .04f;
        Transform Leaf(string label, int side)
        {
            var shape = new ServerCoreGeometry(); var none = Quaternion.identity; Vector3 P(float x, float y) => new Vector3(-side * x, y, 0f);
            foreach (float y in new[] { .2f, 1.3f }) shape.Block(P(leaf * .5f, y), new Vector3(leaf, .07f, .06f), none);
            int bars = Mathf.RoundToInt(leaf / .23f); for (int i = 0; i <= bars; i++) { bool ends = i == 0 || i == bars; float high = ends ? 1.62f : i % 2 == 0 ? 1.62f : 1.46f; shape.Block(P(leaf * i / bars, high * .5f + .04f), new Vector3(ends ? .06f : .04f, high - .08f, ends ? .06f : .04f), none); }
            var pivot = new GameObject(label).transform; pivot.SetParent(parent, false); pivot.localPosition = new Vector3(side * (width * .5f - .01f), 0f, 0f);
            NoirTramLook.Piece("Grade", pivot, shape.ToMesh("Grade do beco"), style.materials.edge, Vector3.zero, none, Vector3.one, true); return pivot;
        }
        left = Leaf("Folha esquerda", -1); right = Leaf("Folha direita", 1);
    }

    /// <summary>Cover of a drawn room: crates, or a closed stall in the market. In the space of <paramref name="parent"/>, centred, exactly <paramref name="size"/>.</summary>
    internal static void StreetCover(Transform parent, Vector3 size, bool stall)
    {
        var style = NoirStyle.Load(); if (!style) return;
        var art = new GameObject("Arte do bloco"); art.transform.SetParent(parent, false);
        var draw = new Batch(style, new Vector2(size.x, size.z)); draw.CoverCrate(size, stall); draw.Flush(art.transform, true);
        if (style.materials.tone) { var tones = new GameObject("Tons"); tones.transform.SetParent(art.transform, false); tones.AddComponent<MeshFilter>().sharedMesh = draw.Tones.ToMesh("Tons do bloco"); var renderer = tones.AddComponent<MeshRenderer>(); renderer.sharedMaterial = style.materials.tone; renderer.shadowCastingMode = ShadowCastingMode.Off; }
    }
}
