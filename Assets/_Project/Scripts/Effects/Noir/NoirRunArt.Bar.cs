using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The room that is a house: a bar with a wooden floor, tall walls only where the camera looks at their inside, the counter, the stage and
/// the door on the street. No colliders. The chandelier, the winch and the tables move, so they live with their looks.
/// </summary>
public static partial class NoirRunArt
{
    private const float TallWall = 4.3f, LowWall = .62f, WallThick = .34f, Wainscot = 1.15f, DoorTall = 2.7f, DoorLow = 2.05f;
    private static readonly int WetId = Shader.PropertyToID("_Wet"), RippleId = Shader.PropertyToID("_Ripple"), ToneId = Shader.PropertyToID("_Tone"), JointId = Shader.PropertyToID("_Joint"), TilesId = Shader.PropertyToID("_Tiles"), LevelId = Shader.PropertyToID("_Level");

    /// <summary>Shapes of light on the floor, for the House Light shader.</summary>
    internal sealed class Lights
    {
        private readonly List<Vector3> _points = new List<Vector3>(); private readonly List<Vector2> _uv = new List<Vector2>(), _how = new List<Vector2>(); private readonly List<int> _triangles = new List<int>();

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, float strength, float shape)
        {
            int first = _points.Count; _points.Add(a); _points.Add(b); _points.Add(c); _points.Add(d); _uv.Add(ua); _uv.Add(ub); _uv.Add(uc); _uv.Add(ud); for (int i = 0; i < 4; i++) _how.Add(new Vector2(strength, shape));
            _triangles.Add(first); _triangles.Add(first + 1); _triangles.Add(first + 2); _triangles.Add(first); _triangles.Add(first + 2); _triangles.Add(first + 3);
        }

        public void Disc(Vector3 at, float radius, float strength)
        {
            Vector3 x = Vector3.right * radius, z = Vector3.forward * radius;
            Quad(at - x - z, at - x + z, at + x + z, at + x - z, new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f), strength, 0f);
        }

        /// <summary>From its source along <paramref name="way"/>, wider at the end. In slices, or the trapezoid would bend its sides.</summary>
        public void Beam(Vector3 from, Vector3 way, float near, float far, float length, float strength)
        {
            var across = Vector3.Cross(Vector3.up, way); const int slices = 6; Vector3 P(float side, float t) => from + way * length * t + across * side * Mathf.Lerp(near, far, t) * .5f;
            for (int i = 0; i < slices; i++) { float a = i / (float)slices, b = (i + 1f) / slices; Quad(P(-1f, a), P(-1f, b), P(1f, b), P(1f, a), new Vector2(-1f, a), new Vector2(-1f, b), new Vector2(1f, b), new Vector2(1f, a), strength, 1f); }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name }; mesh.SetVertices(_points); mesh.SetUVs(0, _uv); mesh.SetUVs(1, _how); var white = new Color32[_points.Count]; for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
            mesh.colors32 = white; mesh.SetTriangles(_triangles, 0); mesh.RecalculateBounds(); return mesh;
        }
    }

    internal static void DressBar(NoirRoomArt art, RoomShape shape, NoirRoomData.Bar bar)
    {
        var style = NoirStyle.Load(); if (!style) return;
        var root = art.transform; Vector2 centre = Flat(root.position); var map = NoirCityMap.Of(root); var contour = new Vector2[shape.Outline.Count]; for (int i = 0; i < contour.Length; i++) contour[i] = centre + shape.Outline[i];
        map.Contours.Add(contour); map.Indoor.Add(contour);

        // Boards and tiles are drawn in the frame of the counter: x along it, y into the room.
        var mesh = shape.FloorMesh(); var points = mesh.vertices; var uv = new Vector2[points.Length]; Vector2 at = Flat(bar.counter.point); for (int i = 0; i < uv.Length; i++) uv[i] = RoomShape.Rotate(Flat(points[i]) - at, -bar.counter.yaw); mesh.uv = uv;
        var block = new MaterialPropertyBlock(); float half = bar.counter.size.x * .5f + .55f, front = bar.counter.size.z * .5f; block.SetVector(TilesId, new Vector4(-half, -front, half, front + 1.65f));
        Add(root, "Piso do bar", mesh, Planks(style), false).SetPropertyBlock(block);

        var walls = new List<RoomWall>(); foreach (var wall in shape.Walls) if (!wall.AroundHole) walls.Add(wall);
        var solid = new ServerCoreGeometry(); var furniture = new ServerCoreGeometry(); var tones = new NoirTones(); var heights = new float[walls.Count];
        for (int i = 0; i < walls.Count; i++) heights[i] = HeightOf(map, walls[i], centre);
        float behind = TallWall; for (int i = 0; i < walls.Count; i++) if (Backs(walls[i], bar.counter)) behind = heights[i];
        for (int i = 0; i < walls.Count; i++)
        {
            var wall = walls[i]; int before = (i + walls.Count - 1) % walls.Count, after = (i + 1) % walls.Count; bool joinsA = Meets(walls[before], wall), joinsB = Meets(wall, walls[after]); Vector2 way = wall.Outward, outA = joinsA ? Mitre(walls[before].Outward, way) : way, outB = joinsB ? Mitre(way, walls[after].Outward) : way;
            float height = heights[i]; Vector3 a = V3(wall.A), b = V3(wall.B), oa = V3(outA) * WallThick, ob = V3(outB) * WallThick, up = Vector3.up * height; map.Take(centre + wall.A, centre + wall.B, centre + wall.B + way * WallThick, centre + wall.A + way * WallThick, true);
            solid.Sweep(a, V3(outA), b, V3(outB), new Vector2(0f, NoirRoomArt.StreetLevel), new Vector2(WallThick, NoirRoomArt.StreetLevel), new Vector2(WallThick, height), new Vector2(0f, height));
            bool tall = height > LowWall + .01f; Vector3 lift = Vector3.up * (height + .006f); tones.Quad(a + lift, a + oa + lift, b + ob + lift, b + lift, tall ? .2f : .42f);
            tones.Bar(a + up, b + up, .06f, .95f); tones.Bar(a + oa + up, b + ob + up, .05f, .85f); tones.Bar(a + Vector3.up * .025f, b + Vector3.up * .025f, .045f, .85f); tones.Bar(a + oa + Vector3.up * (NoirRoomArt.StreetLevel + .02f), b + ob + Vector3.up * (NoirRoomArt.StreetLevel + .02f), .04f, .5f);
            if (!joinsA || Mathf.Abs(heights[before] - height) > .2f || Vector2.Dot(walls[before].Outward, way) < .9f) { tones.Bar(a, a + up, .05f, .9f); tones.Bar(a + oa, a + oa + up, .05f, .8f); }
            if (!joinsB || Mathf.Abs(heights[after] - height) > .2f) { tones.Bar(b, b + up, .05f, .9f); tones.Bar(b + ob, b + ob + up, .05f, .8f); }
            if (tall) Panelling(tones, wall, height, bar.counter, i);
        }
        Counter(solid, furniture, tones, bar.counter, behind); if (bar.HasStage) Stage(furniture, tones, bar.stage);
        // The walls throw no shadow: beside the moon they would leave the fight without its own.
        Add(root, "Paredes do bar", solid.ToMesh("Paredes do bar"), style.materials.wall, false); Add(root, "Móveis do bar", furniture.ToMesh("Móveis do bar"), style.materials.wall, true); Add(root, "Traços do bar", tones.ToMesh("Traços do bar"), style.materials.tone ? style.materials.tone : style.materials.white, false);

        if (style.materials.houseLight)
        {
            var lights = new Lights(); var turn = Quaternion.Euler(0f, bar.counter.yaw, 0f); for (int s = -1; s <= 1; s++) lights.Disc(bar.counter.point + turn * new Vector3(s * bar.counter.size.x * .32f, .01f, front + .95f), 1.5f, .035f);
            for (int i = 0; i < bar.tables.Length; i += 2) lights.Disc(bar.tables[i].point + Vector3.up * .01f, 1.75f, .045f);
            if (bar.HasStage) lights.Disc(bar.stage.point + Quaternion.Euler(0f, bar.stage.yaw, 0f) * new Vector3(bar.stage.size.x * .1f, .01f, bar.stage.size.z * .5f + .8f), 2.1f, .045f);
            var pools = new MaterialPropertyBlock(); art.Cut(pools); Add(root, "Luz das mesas", lights.ToMesh("Luz das mesas"), style.materials.houseLight, false).SetPropertyBlock(pools);
        }
        Outside(root, map, style, walls, centre);
    }

    private static Material Planks(NoirStyle style) => style.materials.planks ? style.materials.planks : style.materials.floor;
    private static Vector3 V3(Vector2 p) => new Vector3(p.x, 0f, p.y);

    /// <summary>Tall when the camera looks at its inside and it hides no floor, of this room or of any other; cut low otherwise.</summary>
    private static float HeightOf(NoirCityMap map, in RoomWall wall, Vector2 centre)
    {
        if (wall.Outward.y < -.1f) return LowWall;
        int parts = Mathf.Max(1, Mathf.CeilToInt(wall.Length / 4f)); var points = new List<Vector2>();
        for (int i = 0; i <= parts; i++) { Vector2 p = centre + Vector2.Lerp(wall.A, wall.B, i / (float)parts); points.Add(p + wall.Outward * .05f); points.Add(p + wall.Outward * WallThick); }
        float height = map.TallestOver(points, TallWall); return height < 2.4f ? LowWall : height;
    }

    private static bool Backs(in RoomWall wall, in NoirRoomData.Piece piece) => Span(wall, piece, out _, out _);

    /// <summary>Where a piece with its back to this wall begins and ends along it.</summary>
    private static bool Span(in RoomWall wall, in NoirRoomData.Piece piece, out float from, out float to)
    {
        Vector2 along = (wall.B - wall.A).normalized, off = Flat(piece.point) - wall.A, into = RoomShape.Rotate(Vector2.up, piece.yaw); float middle = Vector2.Dot(off, along); from = middle - piece.size.x * .5f; to = middle + piece.size.x * .5f;
        return Vector2.Dot(into, wall.Outward) < -.95f && Mathf.Abs(Vector2.Dot(off, wall.Outward) + piece.size.z * .5f) < .4f && to > 0f && from < wall.Length;
    }

    /// <summary>Wainscot, blinds and pictures on the inside of a tall wall.</summary>
    private static void Panelling(NoirTones tones, in RoomWall wall, float height, in NoirRoomData.Piece counter, int seed)
    {
        Vector3 a = V3(wall.A), along = V3((wall.B - wall.A).normalized), into = -V3(wall.Outward); float length = wall.Length; Vector3 P(float x, float y, float off) => a + along * x + Vector3.up * y + into * off;
        tones.Bar(P(0f, Wainscot, .03f), P(length, Wainscot, .03f), .05f, .5f); tones.Bar(P(0f, height - .3f, .02f), P(length, height - .3f, .02f), .035f, .28f);
        int boards = Mathf.Max(1, Mathf.RoundToInt(length / .55f)); for (int i = 1; i < boards; i++) tones.Bar(P(length * i / boards, .05f, .015f), P(length * i / boards, Wainscot, .015f), .025f, .26f);
        if (Span(wall, counter, out float from, out float to)) { Hang(.4f, from - .3f); Hang(to + .3f, length - .4f); } else Hang(.4f, length - .4f);

        void Hang(float start, float end)
        {
            float room = end - start; int count = Mathf.FloorToInt(room / 2.5f); if (count == 0 && room > 1.9f) count = 1;
            for (int i = 0; i < count; i++)
            {
                float x = start + room * (i + .5f) / count;
                if ((i + seed) % 3 == 2) { Picture(x - .6f, .8f); Picture(x + .6f, .8f); } else if (height > 3.6f) Blind(x, 1.5f, 1.85f, 3.55f); else Picture(x, .9f);
            }
        }
        void Frame(float x, float width, float low, float high) { float h = width * .5f; tones.Bar(P(x - h, low, .06f), P(x + h, low, .06f), .05f, .7f); tones.Bar(P(x - h, high, .06f), P(x + h, high, .06f), .05f, .7f); tones.Bar(P(x - h, low, .06f), P(x - h, high, .06f), .05f, .7f); tones.Bar(P(x + h, low, .06f), P(x + h, high, .06f), .05f, .7f); }
        void Fill(float x, float width, float low, float high, float off, float tone, float left = NoirTones.Paint) => tones.Quad(P(x - width * .5f, low, off), P(x - width * .5f, high, off), P(x + width * .5f, high, off), P(x + width * .5f, low, off), tone, left);
        void Picture(float x, float width)
        {
            const float low = 1.75f; float high = Mathf.Min(low + 1.1f, height - .5f); Fill(x, width, low, high, .03f, .3f); Frame(x, width, low, high);
            // Somebody in a hat, long gone.
            tones.Quad(P(x - width * .32f, low + .08f, .045f), P(x - width * .2f, low + .5f, .045f), P(x + width * .2f, low + .5f, .045f), P(x + width * .32f, low + .08f, .045f), .03f); Fill(x, width * .26f, low + .5f, high - .3f, .045f, .5f); Fill(x, width * .5f, high - .34f, high - .28f, .05f, .03f); Fill(x, width * .28f, high - .3f, high - .16f, .05f, .03f);
        }
        void Blind(float x, float width, float low, float high)
        {
            Fill(x, width, low, high, .03f, .14f); int slats = Mathf.RoundToInt((high - low) / .17f); float step = (high - low) / slats; for (int i = 0; i < slats; i++) Fill(x, width - .1f, low + step * (i + .2f), low + step * (i + .8f), .045f, .86f);
            Frame(x, width, low, high); tones.Bar(P(x - width * .5f - .1f, low - .06f, .1f), P(x + width * .5f + .1f, low - .06f, .1f), .07f, .6f);
        }
    }

    private static void Counter(ServerCoreGeometry walls, ServerCoreGeometry solid, NoirTones tones, in NoirRoomData.Piece piece, float wall)
    {
        const float top = 1.12f, bench = .8f, deep = .5f, low = .95f, row = .64f; var turn = Quaternion.Euler(0f, piece.yaw, 0f); Vector3 at = piece.point, size = piece.size; float half = size.z * .5f, wide = size.x, back = -half; Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);
        void Case(float x, float z, float width, float depth) { Vector3 foot = P(x, 0f, z), box = new Vector3(width, top, depth); solid.Block(foot + Vector3.up * top * .5f, box, turn); tones.Edges(foot, box + Vector3.one * .02f, turn, .055f, .95f); Top(x, z, width - .06f, depth - .06f, top + .015f, .13f); }
        void Top(float x, float z, float width, float depth, float y, float tone) => tones.Quad(P(x - width * .5f, y, z - depth * .5f), P(x - width * .5f, y, z + depth * .5f), P(x + width * .5f, y, z + depth * .5f), P(x + width * .5f, y, z - depth * .5f), tone);
        Case(0f, half - bench * .5f, wide, bench); float gate = size.z - bench - .02f; foreach (int s in new[] { -1, 1 }) Case(s * (wide * .5f - .35f), back + gate * .5f, .7f, gate);
        int panels = Mathf.RoundToInt(wide / .95f); for (int i = 0; i < panels; i++) { float a = -wide * .5f + wide * (i + .14f) / panels, b = -wide * .5f + wide * (i + .86f) / panels; tones.Quad(P(a, .16f, half + .012f), P(a, .94f, half + .012f), P(b, .94f, half + .012f), P(b, .16f, half + .012f), .1f); }
        tones.Bar(P(-wide * .5f, .22f, half + .14f), P(wide * .5f, .22f, half + .14f), .05f, .6f);

        // Shelves of light with the bottles in front of it.
        float length = wide - 1.5f, high = Mathf.Min(low + row * 4f - .05f, wall - .3f), face = back + deep; int rows = Mathf.Max(1, Mathf.FloorToInt((high - low + .06f) / row)); high = low + rows * row;
        tones.Quad(P(-length * .5f, low, face - .1f), P(-length * .5f, high, face - .1f), P(length * .5f, high, face - .1f), P(length * .5f, low, face - .1f), .93f, .5f); walls.Block(P(0f, low * .5f, back + deep * .5f), new Vector3(length, low, deep), turn); tones.Bar(P(-length * .5f, low, face), P(length * .5f, low, face), .05f, .8f);
        for (int r = 1; r <= rows; r++) walls.Block(P(0f, low + r * row, back + deep * .5f), new Vector3(length, .05f, deep), turn);
        for (int i = 0; i <= 3; i++) { float x = (i / 3f - .5f) * length; walls.Block(P(x, (high + .12f) * .5f, back + deep * .5f), new Vector3(.12f, high + .12f, deep), turn); foreach (float side in new[] { -.06f, .06f }) tones.Bar(P(x + side, low, face + .02f), P(x + side, high + .12f, face + .02f), .035f, .9f); }
        tones.Bar(P(-length * .5f, high + .03f, face + .01f), P(length * .5f, high + .03f, face + .01f), .04f, .7f);
        var random = new System.Random(17 + Mathf.RoundToInt(wide * 10f)); float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
        for (int r = 0; r < rows; r++)
            for (float x = -length * .5f + .22f; x < length * .5f - .15f; x += Next(.17f, .27f))
            {
                if (random.NextDouble() < .1 || Mathf.Abs(Mathf.Repeat(x + length * .5f + length / 6f, length / 3f) - length / 6f) < .14f) continue;
                float tone = random.NextDouble() < .78 ? .02f : .32f; Bottle(P(x, low + r * row + (r > 0 ? .025f : 0f), face - .05f), Next(.3f, .5f), Next(.055f, .09f), Next(.5f, .68f), tone);
            }
        void Bottle(Vector3 foot, float tall, float radius, float shoulder, float tone)
        {
            Vector3 x = turn * Vector3.right, y = Vector3.up * tall; Vector3 Q(float side, float up) => foot + x * side + y * up; float neck = radius * .38f;
            tones.Quad(Q(-radius, 0f), Q(-radius, shoulder), Q(radius, shoulder), Q(radius, 0f), tone); tones.Quad(Q(-radius, shoulder), Q(-neck, shoulder + .14f), Q(neck, shoulder + .14f), Q(radius, shoulder), tone); tones.Quad(Q(-neck, shoulder + .14f), Q(-neck, 1f), Q(neck, 1f), Q(neck, shoulder + .14f), tone);
        }

        // The barman: a black shape against the light, with his shirt front.
        float man = -wide * .14f, stand = half - bench - .38f; walls.Loft(P(man, 0f, stand), turn, 10, (0f, .17f), (.95f, .19f), (1.34f, .25f), (1.46f, .15f), (1.52f, .06f), (1.6f, .06f)); walls.Loft(P(man, 1.56f, stand), turn, 10, (0f, .07f), (.08f, .115f), (.2f, .12f), (.29f, .06f));
        foreach (int s in new[] { -1, 1 }) { tones.Bar(P(man + s * .27f, 1.36f, stand + .02f), P(man + s * .38f, 1.16f, stand + .28f), .1f, .05f); tones.Bar(P(man + s * .38f, 1.16f, stand + .28f), P(man + s * .2f, 1.17f, stand + .5f), .08f, .75f); tones.Bar(P(man + s * .09f, 1.52f, stand), P(man + s * .27f, 1.4f, stand), .035f, .85f); }
        tones.Quad(P(man - .1f, 1.46f, stand + .2f), P(man - .03f, 1.18f, stand + .235f), P(man + .03f, 1.18f, stand + .235f), P(man + .1f, 1.46f, stand + .2f), .9f); tones.Bar(P(man - .06f, 1.47f, stand + .2f), P(man + .06f, 1.47f, stand + .2f), .05f, .03f);
        tones.Disc(P(man, 1.71f, stand - .02f), turn * Vector3.right, (Vector3.up + turn * Vector3.back).normalized, .165f, .85f, NoirTones.Paint, .13f, 14); foreach (int s in new[] { -1, 1 }) tones.Bar(P(man + s * .26f, 1.38f, stand - .04f), P(man + s * .21f, .95f, stand - .04f), .03f, .7f);
        tones.Disc(P(man, 1.72f, stand + .125f), turn * Vector3.right, Vector3.up, .075f, .55f, NoirTones.Paint, 0f, 10); tones.Bar(P(man - .06f, 1.69f, stand + .14f), P(man + .06f, 1.69f, stand + .14f), .025f, .03f);

        // Till, glasses and stools.
        float till = wide * .3f, z = half - bench * .5f; Vector3 body = new Vector3(.52f, .3f, .4f); solid.Block(P(till, top + .15f, z), body, turn); tones.Edges(P(till, top, z), body, turn, .035f, .85f); solid.Block(P(till, top + .44f, z - .1f), new Vector3(.44f, .28f, .16f), turn); tones.Edges(P(till, top + .3f, z - .1f), new Vector3(.44f, .28f, .16f), turn, .03f, .85f);
        for (int i = 0; i < 6; i++) tones.Bar(P(till - .15f + i % 3 * .15f, top + .33f, z + .02f + i / 3 * .11f), P(till - .13f + i % 3 * .15f, top + .33f, z + .02f + i / 3 * .11f), .05f, .8f);
        foreach (float x in new[] { -.37f, -.02f, .1f, .42f }) { Vector3 g = P(x * wide, top + .02f, half - .22f); tones.Bar(g, g + Vector3.up * .05f, .05f, .9f); tones.Bar(g + Vector3.up * .11f, g + Vector3.up * .2f, .12f, .92f); }
        int stools = Mathf.FloorToInt((wide - .5f) / 1.15f);
        for (int i = 0; i < stools; i++) { Vector3 foot = P((i - (stools - 1) * .5f) * 1.15f, 0f, half + .52f); solid.Loft(foot, turn, 10, (0f, .2f), (.05f, .18f)); solid.Loft(foot, turn, 6, (.05f, .035f), (.68f, .035f)); solid.Loft(foot, turn, 12, (.68f, .2f), (.77f, .2f)); tones.Ring(foot + Vector3.up * .78f, .2f, .045f, .9f, 14); tones.Ring(foot + Vector3.up * .05f, .19f, .025f, .35f, 10); }
    }

    private static void Stage(ServerCoreGeometry solid, NoirTones tones, in NoirRoomData.Piece piece)
    {
        const float high = .34f; var turn = Quaternion.Euler(0f, piece.yaw, 0f); Vector3 at = piece.point, size = piece.size; Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z); float x0 = size.x * .5f, z0 = size.z * .5f, scale = size.x / 6.9f;
        solid.Block(at + Vector3.up * high * .5f, new Vector3(size.x, high, size.z), turn); tones.Quad(P(-x0, high + .004f, -z0), P(-x0, high + .004f, z0), P(x0, high + .004f, z0), P(x0, high + .004f, -z0), .13f); tones.Edges(at, new Vector3(size.x, high, size.z) + Vector3.one * .02f, turn, .06f, .95f);
        int boards = Mathf.RoundToInt(size.z / .36f); for (int i = 1; i < boards; i++) { float z = -z0 + size.z * i / boards; tones.Quad(P(-x0, high + .008f, z - .012f), P(-x0, high + .008f, z + .012f), P(x0, high + .008f, z + .012f), P(x0, high + .008f, z - .012f), .06f); }

        // Grand piano, keys to the left, with its lid up.
        Vector3 Q(float x, float y, float z) => P(-size.x * .17f + x * scale, high + y, -size.z * .06f - z * scale); var plan = new[] { new Vector2(-1.5f, -.85f), new Vector2(.2f, -.95f), new Vector2(1f, -.7f), new Vector2(1.35f, -.1f), new Vector2(1f, .45f), new Vector2(-.5f, .9f), new Vector2(-1.5f, .85f) };
        var contour = System.Array.ConvertAll(plan, p => Flat(Q(p.x, 0f, p.y))); solid.Plate(contour, high + .98f, high + .55f, 0f);
        for (int i = 0; i < plan.Length; i++) { Vector2 a = plan[i], b = plan[(i + 1) % plan.Length]; foreach (float y in new[] { .55f, .98f }) tones.Bar(Q(a.x, y, a.y), Q(b.x, y, b.y), .05f, .95f); tones.Bar(Q(a.x, .55f, a.y), Q(a.x, .98f, a.y), .04f, .8f); }
        foreach (var leg in new[] { new Vector2(-1.2f, -.6f), new Vector2(-1.2f, .6f), new Vector2(.9f, -.1f) }) tones.Bar(Q(leg.x, 0f, leg.y), Q(leg.x, .55f, leg.y), .1f, .6f);
        tones.Quad(Q(-1.78f, .8f, -.8f), Q(-1.5f, .8f, -.8f), Q(-1.5f, .8f, .8f), Q(-1.78f, .8f, .8f), .93f); for (int i = 0; i < 12; i++) tones.Bar(Q(-1.67f, .815f, -.7f + i * .125f), Q(-1.52f, .815f, -.7f + i * .125f), .05f, .02f);
        var lid = new[] { Q(-.5f, 1f, .9f), Q(1f, 1f, .45f), Q(1f, 1.75f, .95f), Q(-.5f, 1.75f, 1.25f) }; tones.Quad(lid[0], lid[1], lid[2], lid[3], .07f); for (int i = 0; i < 4; i++) tones.Bar(lid[i], lid[(i + 1) % 4], .05f, .95f); tones.Bar(Q(.6f, 1f, -.2f), Q(.6f, 1.62f, .85f), .035f, .7f);
        Vector3 seat = Q(-2.25f, 0f, 0f); if (piece.size.x > 6f) { solid.Block(seat + Vector3.up * .25f, new Vector3(.4f, .5f, .8f) * scale, turn); tones.Edges(seat, new Vector3(.4f, .5f, .8f) * scale, turn, .035f, .7f); }

        Vector3 mic = P(size.x * .33f, high, size.z * .2f), head = turn * new Vector3(-.12f, 0f, .22f); solid.Loft(mic, turn, 10, (0f, .2f), (.04f, .2f)); tones.Ring(mic + Vector3.up * .04f, .2f, .03f, .7f); tones.Bar(mic, mic + Vector3.up * 1.4f, .045f, .75f); tones.Bar(mic + Vector3.up * 1.4f, mic + Vector3.up * 1.5f + head, .05f, .75f); tones.Bar(mic + Vector3.up * 1.5f + head, mic + Vector3.up * 1.54f + head * 1.35f, .12f, 1f);
    }

    /// <summary>The pavement around the house: somebody's car at the kerb, planters, bins, and the blocks across the street.</summary>
    private static void Outside(Transform root, NoirCityMap map, NoirStyle style, List<RoomWall> walls, Vector2 centre)
    {
        var city = new NoirRoomArt.City(style, centre, new NoirRoomArt.Trade { Back = true }); var lots = new List<Lot>();
        foreach (var wall in walls)
        {
            Vector2 a = centre + wall.A, b = centre + wall.B, way = wall.Outward, along = (b - a).normalized; float length = wall.Length; if (length < 4f) continue;
            Split(lots, city, a, b, way, way, way, false);
            for (float s = city.Range(3f, 4.5f); s < length - 2.6f; s += city.Range(6.5f, 9.5f)) { Vector2 at = a + along * s + way * (NoirCityMap.HousePavement + CarHalf + .4f); if (city.Range(0f, 1f) < .7f && Room(map, at, along)) city.Car(at, city.Range(0f, 1f) < .5f ? along : -along, false); }
            for (float s = city.Range(1.4f, 2.6f); s < length - 1f; s += city.Range(3.6f, 6f))
            {
                float roll = city.Range(0f, 1f); Vector2 at = a + along * s + way * (WallThick + (roll < .45f ? .45f : 1.5f)), half = along * .8f, deep = way * .35f; if (!map.IsFree(at - half - deep, at + half - deep, at + half + deep, at - half + deep)) continue;
                map.Take(at - half - deep, at + half - deep, at + half + deep, at - half + deep);
                if (roll < .45f) { city.Bin(at - half * .5f); if (roll < .25f) city.Bin(at + half * .45f); } else if (roll < .6f) city.Hydrant(at); else if (roll < .85f) city.Bench(at, way); else city.Crate(at, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg + city.Range(-12f, 12f), .75f);
            }
        }
        Across(city, map, lots); city.Flush(root, "Rua do bar");
    }

    // ------------------------------------------------------------------ door

    /// <summary>
    /// Door of the bar on the barrier <paramref name="barrier"/>, whose switching it follows: a porch, two swinging leaves that open away
    /// from the fight, the light that leaves through them and the name upright on the pavement. Low wherever it stands before the floor.
    /// </summary>
    internal static void BarDoor(Transform barrier, float width, Vector3 inward)
    {
        var style = NoirStyle.Load(); if (!style || !barrier.parent) return;
        var map = NoirCityMap.Of(barrier); var look = new GameObject("Porta do bar").AddComponent<NoirGateLook>(); var root = look.transform; root.SetParent(barrier.parent, false); root.SetPositionAndRotation(barrier.position, Quaternion.LookRotation(inward)); var none = Quaternion.identity; float side = width * .5f;
        Vector2 foot = Flat(root.position), right = Flat(root.right), into = Flat(inward).normalized; const float porch = RunMapGeometry.GateOffset;
        bool tall = into.y < -.3f && map.TallestOver(new[] { foot - right * side, foot, foot + right * side }, DoorTall, true) >= 2.4f; float high = tall ? DoorTall : DoorLow;

        // Local z is the way in. The boards reach the door; past it lies the pavement, with its kerb and the light.
        Mesh Strip(float near, float far, float half) { var mesh = new Mesh { name = "Piso da porta", vertices = new[] { new Vector3(-half, 0f, near), new Vector3(-half, 0f, far), new Vector3(half, 0f, far), new Vector3(half, 0f, near) }, uv = new[] { new Vector2(-half, near), new Vector2(-half, far), new Vector2(half, far), new Vector2(half, near) }, triangles = new[] { 0, 1, 2, 0, 2, 3 }, normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up } }; mesh.RecalculateBounds(); return mesh; }
        Add(root, "Soleira", Strip(-.1f, porch, side), Planks(style), false).transform.localPosition = Vector3.up * .01f; const float walk = NoirCityMap.HousePavement - porch + .1f;
        var stone = Add(root, "Calçada da porta", Strip(-walk, -.1f, side), style.materials.pavement ? style.materials.pavement : style.materials.floor, false); stone.transform.localPosition = Vector3.up * .01f; var dim = new MaterialPropertyBlock(); dim.SetFloat(ToneId, .16f); dim.SetFloat(JointId, .22f); dim.SetFloat(WetId, .2f); dim.SetFloat(RippleId, .2f); stone.SetPropertyBlock(dim);
        var posts = new ServerCoreGeometry(); var lines = new NoirTones(); lines.Quad(new Vector3(-side, .012f, -walk - .17f), new Vector3(-side, .012f, -walk), new Vector3(side, .012f, -walk), new Vector3(side, .012f, -walk - .17f), .42f);

        foreach (int s in new[] { -1, 1 })
        {
            Vector3 post = new Vector3(s * (side + .02f), 0f, 0f), size = new Vector3(.34f, high, .42f); posts.Block(post + Vector3.up * high * .5f, size, none); lines.Edges(post, size + Vector3.one * .02f, none, .055f, .95f);
            // Sides of the porch, between the wall and the door.
            Vector3 jamb = new Vector3(s * (side + WallThick * .5f), 0f, porch * .5f + .1f), box = new Vector3(WallThick, LowWall, porch); posts.Block(jamb + Vector3.up * LowWall * .5f, box, none); lines.Edges(jamb, box + Vector3.one * .02f, none, .045f, .85f);
            lines.Quad(jamb + new Vector3(-WallThick * .5f, LowWall + .015f, -porch * .5f), jamb + new Vector3(-WallThick * .5f, LowWall + .015f, porch * .5f), jamb + new Vector3(WallThick * .5f, LowWall + .015f, porch * .5f), jamb + new Vector3(WallThick * .5f, LowWall + .015f, -porch * .5f), .42f);
        }
        Vector3 lintel = Vector3.up * (high - .24f), beam = new Vector3(width + .4f, .24f, .32f); posts.Block(lintel + Vector3.up * .12f, beam, none); lines.Edges(lintel, beam + Vector3.one * .02f, none, .055f, .95f);
        look.Swings(Leaf(-1), Leaf(1), 82f);
        if (style.materials.houseLight) { var spill = new Lights(); spill.Beam(new Vector3(0f, .018f, -.15f), Vector3.back, width * .84f, width * 1.0f, 5.2f, .2f); look.Spills(Add(root, "Luz da porta", spill.ToMesh("Luz da porta"), style.materials.houseLight, false)); }
        Name();
        Add(root, "Batente", posts.ToMesh("Batente"), style.materials.wall, false); Add(root, "Traços do batente", lines.ToMesh("Traços do batente"), style.materials.tone ? style.materials.tone : style.materials.white, false); look.Watch(barrier.gameObject);

        Transform Leaf(int s)
        {
            float leaf = side - .2f; var pivot = new GameObject(s < 0 ? "Folha esquerda" : "Folha direita").transform; pivot.SetParent(root, false); pivot.localPosition = new Vector3(s * (side - .17f), 0f, 0f); var solid = new ServerCoreGeometry(); var marks = new NoirTones(); Vector3 P(float x, float y, float z) => new Vector3(-s * x, y, z);
            float from = tall ? .05f : .38f, to = tall ? high - .3f : 1.32f; solid.Block(P(leaf * .5f, (from + to) * .5f, 0f), new Vector3(leaf, to - from, .07f), none); marks.Edges(P(leaf * .5f, from, 0f), new Vector3(leaf, to - from, .09f), none, .05f, .95f);
            foreach (int f in new[] { -1, 1 })
            {
                float z = f * .055f;
                if (tall)
                {
                    float a = leaf * .2f, b = leaf * .8f; marks.Quad(P(a, 1.2f, z), P(a, 2.1f, z), P(b, 2.1f, z), P(b, 1.2f, z), .72f, .5f); marks.Bar(P(a, 1.2f, z), P(b, 1.2f, z), .04f, .95f); marks.Bar(P(a, 2.1f, z), P(b, 2.1f, z), .04f, .95f); marks.Bar(P(a, 1.2f, z), P(a, 2.1f, z), .04f, .95f); marks.Bar(P(b, 1.2f, z), P(b, 2.1f, z), .04f, .95f);
                    marks.Bar(P(leaf * .9f, .8f, z * 2f), P(leaf * .9f, 1.15f, z * 2f), .05f, 1f); marks.Quad(P(a, .25f, z), P(a, .75f, z), P(b, .75f, z), P(b, .25f, z), .09f);
                }
                else for (int i = 0; i < 6; i++) { float y = from + .14f + i * (to - from - .24f) / 6f; marks.Quad(P(leaf * .12f, y, z), P(leaf * .12f, y + .075f, z), P(leaf * .88f, y + .075f, z), P(leaf * .88f, y, z), .5f); }
            }
            Add(pivot, "Folha", solid.ToMesh("Folha"), style.materials.wall, true); Add(pivot, "Traços da folha", marks.ToMesh("Traços da folha"), style.materials.tone ? style.materials.tone : style.materials.white, false); return pivot;
        }

        // Upright board beside the door, on the street, facing the camera; as far out as it must be to hide no floor.
        void Name()
        {
            // First where the wall beside it does not hide its foot, then anywhere.
            for (int pass = tall ? 0 : 1; pass < 2; pass++) foreach (float scale in new[] { 1f, .85f, .7f, .55f })
                for (float away = pass == 0 ? 3f : .5f; away <= 3.6f; away += .5f)
                    foreach (int s in new[] { 1, -1 })
                        for (int step = 0; step < 2 + 2 * pass; step++)
                        {
                            Vector2 at = foot - into * away + right * s * (side + .75f + step * .8f), x = Vector2.right * .55f * scale, z = Vector2.up * .2f; float top = 4f * scale;
                            if (!map.IsFree(at - x - z, at + x - z, at + x + z, at - x + z) || map.ToFloor(at) < .25f || map.TallestOver(new[] { at - x, at, at + x }, top) < top - .26f) continue;
                            map.Take(at - x - z, at + x - z, at + x + z, at - x + z); Board(at, scale); return;
                        }
        }
        void Board(Vector2 at, float scale)
        {
            // In the space of the door, but square to the camera.
            Vector3 origin = root.InverseTransformPoint(new Vector3(at.x, NoirRoomArt.StreetLevel, at.y)), x = root.InverseTransformDirection(Vector3.right), back = root.InverseTransformDirection(Vector3.back); var turn = Quaternion.LookRotation(-back); Vector3 P(float a, float b, float c) => origin + (x * a + Vector3.up * b + back * c) * scale; Vector3 size = new Vector3(.95f, 3.15f, .24f) * scale;
            posts.Block(P(0f, 2.42f, 0f), size, turn); lines.Edges(P(0f, .845f, 0f), size + Vector3.one * .02f, turn, .07f * scale, 1f); posts.Block(P(0f, .42f, 0f), new Vector3(.14f, .85f, .14f) * scale, turn); posts.Block(P(0f, .04f, 0f), new Vector3(.6f, .08f, .5f) * scale, turn);
            for (int i = 0; i < 3; i++) lines.Text("BAR".Substring(i, 1), P(0f, 3.42f - i, .15f), x, Vector3.up, .8f * scale, 1f, 1f);
            lines.Edges(P(0f, .0f, 0f), new Vector3(.6f, .08f, .5f) * scale, turn, .03f, .5f);
        }
    }
}
