using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The city around the drawn rooms: what each family of rooms is, what stands on the kerb, the blocks across the street, the two kinds of
/// passage with their gates and the street itself. Decided in the order passages, rooms, street, so nobody builds on anybody.
/// </summary>
public static partial class NoirRunArt
{
    private const float StreetWidth = 6.3f, FarPavement = 1.8f, CarLane = 1.75f, CarHalf = .95f, CarLength = 4.8f;

    /// <summary>What a room is in the city.</summary>
    private enum Place { Arrival, Truce, ClockSquare, Shops, CinemaCorner, Market, Fountain, FourCorners, TramStop, Yard }

    private static Place PlaceOf(RoomShape shape, NoirRoomData data)
    {
        if (data.kind == NoirRoomKind.Boss) return Place.ClockSquare;
        if (data.enemies == null || data.enemies.Length == 0) { foreach (var port in shape.Ports) if (port.Incoming) return Place.Truce; return Place.Arrival; } // only the first room has no way in
        switch (shape.Family)
        {
            case RoomFamily.BentStreet: return Place.Shops;
            case RoomFamily.Corner: return Place.CinemaCorner;
            case RoomFamily.Plaza: return Place.Market;
            case RoomFamily.Roundabout: return Place.Fountain;
            case RoomFamily.Crossing: return Place.FourCorners;
            case RoomFamily.Avenue: return Place.TramStop;
            case RoomFamily.Rectangle: case RoomFamily.LShape: return Place.Yard;
        }
        return Place.Fountain;
    }

    private static NoirRoomArt.Trade TradeOf(Place place)
    {
        NoirRoomArt.Trade T(float cars, float closed, params string[] names) => new NoirRoomArt.Trade { Cars = cars, Closed = closed, Names = names };
        switch (place)
        {
            case Place.Arrival: return T(.3f, .1f, "HOTEL", "JORNAIS", "CAFÉ", "TABACARIA");
            case Place.Truce: return T(.2f, 0f, "CAFÉ", "PADARIA", "CAFÉ", "FLORES");
            case Place.ClockSquare: { var t = T(.25f, .2f, "HOTEL", "BANCO", "TEATRO", "JORNAL", "BILHAR", "CAFÉ"); t.Clock = true; return t; }
            case Place.Shops: return T(.75f, .1f, "TABACARIA", "ALFAIATE", "CAFÉ", "DISCOS", "LIVROS", "FLORES", "BARBEARIA");
            case Place.CinemaCorner: { var t = T(.5f, .1f, "CAFÉ", "TABACARIA", "DISCOS", "HOTEL", "BILHAR"); t.Cinema = true; return t; }
            case Place.Market: return T(.2f, .3f, "PEIXES", "FRUTAS", "PADARIA", "MERCADO", "FLORES", "CARNES");
            case Place.Fountain: return T(.3f, .05f, "BARBEARIA", "CAFÉ", "BANCA", "FLORES", "HOTEL");
            case Place.FourCorners: return T(.35f, .1f, "TABACARIA", "CAFÉ", "HOTEL", "LIVROS", "JORNAL", "BANCO");
            case Place.TramStop: return T(.25f, .15f, "HOTEL", "JORNAL", "CAFÉ", "TABACARIA", "BANCO");
            default: return T(.7f, .6f, "GARAGEM", "OFICINA", "DOCAS", "FRETES", "PNEUS");
        }
    }

    // ------------------------------------------------------------------ kerb

    /// <summary>Neighbouring kerbs as one line, measured from its first point.</summary>
    private sealed class Run
    {
        public readonly List<NoirRoomArt.Stretch> Parts = new List<NoirRoomArt.Stretch>(); public float Length;
        /// <summary>Pieces of the line where something already stands.</summary>
        public readonly List<Vector2> Busy = new List<Vector2>();
        public void Add(in NoirRoomArt.Stretch part) { Parts.Add(part); Length += part.Length; }

        public Vector2 At(float s, out Vector2 normal)
        {
            foreach (var part in Parts) { float length = part.Length; if (s <= length || part.B == Parts[Parts.Count - 1].B) { normal = part.Normal; return Vector2.Lerp(part.A, part.B, s / length); } s -= length; }
            normal = Vector2.up; return Vector2.zero;
        }

        /// <summary>The line between two of its points, moved outwards, with every corner in between.</summary>
        public List<Vector2> Line(float from, float to, float away)
        {
            var line = new List<Vector2> { At(from, out var n) + n * away }; float walked = 0f;
            for (int i = 0; i + 1 < Parts.Count; i++) { walked += Parts[i].Length; if (walked > from + .05f && walked < to - .05f) line.Add(Parts[i].B + Parts[i].OutB * away); }
            line.Add(At(to, out n) + n * away); return line;
        }
        public bool IsFree(float from, float to) { foreach (var b in Busy) if (from < b.y && to > b.x) return false; return from >= 0f && to <= Length; }
    }

    private static void Edge(NoirRoomArt.City city, NoirCityMap map, List<Lot> lots, Place place)
    {
        int n = lots.Count, start = 0; for (int i = 0; i < n; i++) if (lots[i].Height <= 0f && (!lots[i].Follows || lots[(i + n - 1) % n].Height > 0f)) { start = i; break; }
        var runs = new List<Run>(); Run open = null;
        for (int k = 0; k < n; k++)
        {
            var lot = lots[(start + k) % n]; if (lot.Height > 0f) { open = null; continue; }
            if (open == null || !lot.Follows) runs.Add(open = new Run()); open.Add(lot.Front);
        }
        Landmarks(city, map, runs, place); float cars = TradeOf(place).Cars; foreach (var run in runs) Fill(city, map, run, cars, place);
    }

    /// <summary>One or two pieces that name the place, where the camera and the neighbours leave room for them.</summary>
    private static void Landmarks(NoirRoomArt.City city, NoirCityMap map, List<Run> runs, Place place)
    {
        switch (place)
        {
            case Place.Arrival: Put(2.4f, 3f, 2.1f, (at, way) => city.Metro(at, way)); break;
            case Place.Truce: for (int i = 0; i < 3; i++) Put(2.2f, 2.1f, 1.7f, (at, way) => city.Table(at)); break;
            case Place.ClockSquare: Put(.8f, .8f, 2.9f, (at, way) => city.Clock(at, 2.9f)); Put(.8f, .8f, 2.9f, (at, way) => city.Clock(at, 2.9f)); Benches(3); break;
            case Place.CinemaCorner: Benches(1); break;
            case Place.Market: Put(2.9f, 2.9f, 2.6f, (at, way) => city.Kiosk(at, "BANCA")); for (int i = 0; i < 4; i++) { float width = city.Range(2.2f, 2.9f); Put(width + .2f, 1.4f, 2f, (at, way) => city.Stall(at, way, width)); } break;
            case Place.Fountain: Put(2.9f, 2.9f, 2.6f, (at, way) => city.Kiosk(at, "BANCA")); Benches(4); break;
            case Place.FourCorners: for (int i = 0; i < 3; i++) Put(.6f, .6f, 2.6f, (at, way) => city.TrafficLight(at)); break;
            case Place.TramStop: Put(3.9f, 1.5f, 2.3f, (at, way) => city.Shelter(at, way)); Put(.8f, .8f, 2.9f, (at, way) => city.Clock(at, 2.9f)); break;
            case Place.Yard: for (int i = 0; i < 2; i++) Put(2.2f, 1.6f, 1f, Goods); break;
        }

        void Goods(Vector2 at, Vector2 way)
        {
            float yaw = Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg; Vector2 along = new Vector2(way.y, -way.x);
            city.Crate(at - along * .55f, yaw + city.Range(-8f, 8f), 1f); city.Crate(at + along * .5f + way * .1f, yaw + city.Range(-20f, 20f), .8f);
        }
        void Benches(int count) { for (int i = 0; i < count; i++) Put(1.9f, .8f, .9f, (at, way) => city.Bench(at, way)); }

        void Put(float width, float depth, float height, System.Action<Vector2, Vector2> draw)
        {
            float total = 0f; foreach (var run in runs) total += run.Length; if (total <= 0f) return;
            float first = city.Range(0f, total); int tries = Mathf.Min(40, Mathf.CeilToInt(total / 1.7f)); var points = new Vector2[5];
            for (int i = 0; i < tries; i++)
            {
                float s = Mathf.Repeat(first + i * total / tries, total); Run run = null; foreach (var r in runs) { if (s <= r.Length) { run = r; break; } s -= r.Length; }
                if (run == null || !run.IsFree(s - width * .5f - .1f, s + width * .5f + .1f)) continue;
                Vector2 a = run.At(s - width * .5f, out _), b = run.At(s + width * .5f, out _), along = (b - a).normalized, way = new Vector2(along.y, -along.x), kerb = run.At(s, out _);
                // Towards the camera a tall piece stands further out, so the floor in front of it stays in sight.
                float near = Mathf.Max(.45f, height * .95f * -way.y - (width < 1f ? depth * .5f : 0f)) + Mathf.Max(0f, Vector2.Dot(kerb - (a + b) * .5f, way)); if (near > 3.4f) near = 3.4f;
                Vector2 at = (a + b) * .5f + way * (near + depth * .5f), x = along * width * .5f, z = way * depth * .5f; if (!map.IsFree(at - x - z, at + x - z, at + x + z, at - x + z)) continue;
                points[0] = at - x - z; points[1] = at + x - z; points[2] = at + x + z; points[3] = at - x + z; points[4] = at; if (map.TallestOver(points, height) < height - .5f) continue;
                draw(at, way); map.Take(points[0], points[1], points[2], points[3]); if (near < .8f && height < 2.2f && width > 1.5f) run.Busy.Add(new Vector2(s - width * .5f, s + width * .5f)); return;
            }
        }
    }

    /// <summary>Parked cars, rails and chained bollards until no piece of kerb is left bare.</summary>
    private static void Fill(NoirRoomArt.City city, NoirCityMap map, Run run, float cars, Place place)
    {
        run.Busy.Sort((a, b) => a.x.CompareTo(b.x)); float from = 0f;
        foreach (var busy in run.Busy) { Span(from, busy.x); from = busy.y; }
        Span(from, run.Length);

        void Span(float s, float end)
        {
            s += .15f; end -= .15f; bool chained = city.Range(0f, 1f) < .5f;
            while (end - s > .35f)
            {
                float left = end - s;
                if (left >= CarLength && city.Range(0f, 1f) < cars && Park(city, map, run, s)) { s += CarLength + .5f; continue; }
                float length = Mathf.Min(left, city.Range(2.4f, 4.4f)); if (left - length < 1.2f) length = left;
                chained = !chained; if (!chained || length < 1.2f) city.Rail(run.Line(s, s + length, .17f));
                else
                {
                    int links = Mathf.Max(1, Mathf.CeilToInt(length / 2f)); var posts = new List<Vector2>(); for (int i = 0; i <= links; i++) posts.Add(run.At(s + length * i / links, out var n) + n * .17f);
                    city.Chain(posts);
                }
                Litter(s + length * .5f); s += length + .75f;
            }
        }

        void Litter(float s)
        {
            float roll = city.Range(0f, 1f); if (roll > (place == Place.Yard || place == Place.Market ? .6f : .34f)) return;
            Vector2 at = run.At(s, out var way) + way * 1.05f, along = new Vector2(way.y, -way.x) * .6f, deep = way * .5f; if (!map.IsFree(at - along - deep, at + along - deep, at + along + deep, at - along + deep)) return;
            map.Take(at - along - deep, at + along - deep, at + along + deep, at - along + deep);
            if (roll < .1f) city.Hydrant(at); else if (roll < .24f) { city.Bin(at - along * .55f); city.Bin(at + along * .6f + way * .15f); } else city.Crate(at, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg + city.Range(-15f, 15f), city.Range(.75f, .95f));
        }
    }

    private static bool Park(NoirRoomArt.City city, NoirCityMap map, Run run, float s)
    {
        Vector2 a = run.At(s, out _), b = run.At(s + CarLength, out _), along = (b - a).normalized, way = new Vector2(along.y, -along.x), middle = (a + b) * .5f; if ((b - a).magnitude < CarLength * .93f) return false;
        float bulge = 0f; for (int i = 1; i < 6; i++) bulge = Mathf.Max(bulge, Vector2.Dot(run.At(s + CarLength * i / 6f, out _) - middle, way)); if (bulge > .7f) return false;
        // Its roof hides as much floor as it is tall, seen from the south.
        middle += way * (bulge + CarLane + .7f * Mathf.Clamp01(-way.y * 1.6f)); if (!Room(map, middle, along)) return false;
        city.Car(middle, city.Range(0f, 1f) < .5f ? along : -along, false);
        // Now and then somebody drives by on the other lane.
        Vector2 passing = middle + way * 3.1f + along * city.Range(-1.5f, 1.5f); if (city.Range(0f, 1f) < .3f && map.ToFloor(passing + way) > 5.2f && map.ToFloor(passing) < StreetWidth - .7f && Room(map, passing, along)) city.Car(passing, -along, true);
        return true;
    }

    /// <summary>A car fits here and hides no floor; then the place is taken.</summary>
    private static bool Room(NoirCityMap map, Vector2 middle, Vector2 along)
    {
        Vector2 side = new Vector2(along.y, -along.x), x = side * CarHalf, z = along * CarLength * .5f; if (!map.IsFree(middle - x - z, middle - x + z, middle + x + z, middle + x - z)) return false;
        Vector2 roof = side * .5f; if (map.TallestOver(new[] { middle - roof - along, middle - roof + along * .5f, middle + roof - along, middle + roof + along * .5f, middle }, 1.5f) < 1.5f) return false;
        map.Take(middle - x - z, middle - x + z, middle + x + z, middle + x - z); return true;
    }

    /// <summary>The blocks across the street. Towards the camera only their roofs are seen.</summary>
    private static void Across(NoirRoomArt.City city, NoirCityMap map, List<Lot> lots)
    {
        foreach (var lot in lots)
        {
            var s = lot.Front; Vector2 way = s.Normal, along = (s.B - s.A).normalized, foot = s.Middle + way * (StreetWidth + FarPavement + .15f);
            foreach (var size in new[] { new Vector2(8.4f, 7f), new Vector2(6f, 5f), new Vector2(4f, 3.6f) })
            {
                Vector2 half = along * size.x * .5f, deep = way * size.y; Vector2 a = foot - half, b = foot + half, c = b + deep, d = a + deep, middle = (a + c) * .5f;
                if (!map.IsFree(a, b, c, d) || !Far(a) || !Far(b) || !Far(c) || !Far(d) || !Far(foot) || !Far(middle) || !Far((b + c) * .5f) || !Far((d + a) * .5f) || !Far((c + d) * .5f)) continue;
                float wanted = way.y < -.15f ? city.Range(2.2f, 4.2f) : city.Range(3.6f, 6.4f), height = Mathf.Min(wanted, map.TallestOver(new[] { a, b, c, d, middle, foot, (c + d) * .5f }, wanted) - .1f); if (height < 1.8f) continue;
                map.Take(a, b, c, d, true); city.Roof(foot, way, size.x, size.y, height); break;
            }
        }
        bool Far(Vector2 p) => map.ToFloor(p) >= StreetWidth + 1f;
    }

    // ------------------------------------------------------------------ passages

    /// <summary>
    /// One passage, from door to door: a crossing over the street or an alley, always the same for the same place. <paramref name="root"/>
    /// stands in its middle with local z along it.
    /// </summary>
    public static void DressPassage(Transform root, float width, float length)
    {
        var style = NoirStyle.Load(); if (!style) return;
        var map = NoirCityMap.Of(root); Vector2 middle = Flat(root.position), along = Flat(root.forward), right = Flat(root.right); var way = new NoirCityMap.Way { Middle = middle, Along = along, Length = length }; map.Ways.Add(way);
        float x = width * .5f, z = length * .5f;
        var city = new NoirRoomArt.City(style, middle, new NoirRoomArt.Trade { Back = true }); way.Crossing = city.Range(0f, 1f) < .62f && length >= 6.4f && Exit(-1) && Exit(1);
        var floor = new Mesh { name = "Piso da passagem" };
        floor.vertices = new[] { new Vector3(-x, 0f, -z), new Vector3(-x, 0f, z), new Vector3(x, 0f, z), new Vector3(x, 0f, -z) }; floor.uv = new[] { new Vector2(-x, -z), new Vector2(-x, z), new Vector2(x, z), new Vector2(x, -z) }; floor.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        floor.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }; floor.RecalculateBounds(); var own = way.Crossing ? style.materials.asphalt : style.materials.cobble; Add(root, "Piso", floor, own ? own : style.materials.floor, false);
        if (way.Crossing) Crossing(); else Alley();
        city.Flush(root, way.Crossing ? "Travessia" : "Beco");

        // The car of a gate needs somewhere to go.
        bool Exit(int end)
        {
            int first = city.Range(0f, 1f) < .5f ? 1 : -1; var points = new Vector2[5];
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? first : -first; Vector2 at = middle + along * end * (z - GateCar), near = at + right * side * (x + .1f), far = at + right * side * (x + CarLength + .2f), half = along * CarHalf;
                if (!map.IsFree(near - half, near + half, far + half, far - half)) continue;
                points[0] = near - half * .5f; points[1] = near + half * .5f; points[2] = far - half * .5f; points[3] = far + half * .5f; points[4] = (near + far) * .5f; if (map.TallestOver(points, 1.5f) < 1f) continue;
                way.Exits[end < 0 ? 0 : 1] = side; map.Take(near - half, near + half, far + half, far - half); return true;
            }
            return false;
        }

        void Crossing()
        {
            float lane = GateCar + CarHalf + .25f, clear = length - lane * 2f; // between the two cars
            city.Zebra(middle - along * (z - .15f), along, right, length - .3f, width - .3f, .006f, .6f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 edge = middle + right * side * (x + .17f); float from = -z + (way.Exits[0] == side ? lane : .3f), to = z - (way.Exits[1] == side ? lane : .3f); int links = Mathf.Max(1, Mathf.CeilToInt((to - from) / 2f)); var posts = new List<Vector2>();
                for (int i = 0; i <= links; i++) posts.Add(edge + along * Mathf.Lerp(from, to, i / (float)links)); city.Chain(posts);
                // The street goes on to both sides: nobody builds there.
                Vector2 near = middle + right * side * (x + .3f), far = near + right * side * 5.5f, half = along * Mathf.Max(.5f, clear * .5f - .3f); if (!map.IsFree(near - half, near + half, far + half, far - half)) continue;
                map.Take(near - half, near + half, far + half, far - half); for (int i = 0; i < 2; i++) city.Paint(near + right * side * (.5f + i * 2.7f), near + right * side * (2.1f + i * 2.7f), .16f, NoirRoomArt.StreetLevel + .015f, .44f);
                for (int s = -1; s <= 1; s += 2) city.Paint(near + right * side * .1f + along * s * .3f, near + right * side * .1f + half * s, .22f, NoirRoomArt.StreetLevel + .015f, .4f);
            }
        }

        void Alley()
        {
            // The house stands on the side that the camera sees; the other one is a low wall with what an alley keeps outside.
            int house = right.y >= 0f ? 1 : -1;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 outward = right * side, a = middle + outward * x - along * z, b = middle + outward * x + along * z; if (side < 0) (a, b) = (b, a); // as the walls of a room: outward is on the right
                bool built = false;
                if (side == house)
                {
                    var lots = new List<Lot>(); Vector2 inset = (b - a).normalized * .1f; Split(lots, city, a + inset, b - inset, outward, outward, outward, false); Build(city, map, lots);
                    foreach (var lot in lots) built |= lot.Height > 0f; if (built) foreach (var lot in lots) if (lot.Height <= 0f) Wall(lot.Front.A, lot.Front.B, outward);
                }
                if (!built) Wall(a, b, outward);
            }
            foreach (int end in new[] { -1, 1 }) for (int side = -1; side <= 1; side += 2) city.Pillar(middle + along * end * (z - RunMapGeometry.GateOffset) + right * side * (x + .2f), along);
        }

        void Wall(Vector2 a, Vector2 b, Vector2 outward)
        {
            city.LowWall(a, b, outward, .6f); float total = (b - a).magnitude; Vector2 way_ = (b - a) / total;
            for (float s = 1.8f; s < total - 1.6f; s += city.Range(2.2f, 3.4f))
            {
                Vector2 at = a + way_ * s + outward * .85f, half = way_ * .55f, deep = outward * .45f; if (!map.IsFree(at - half - deep, at + half - deep, at + half + deep, at - half + deep)) continue;
                map.Take(at - half - deep, at + half - deep, at + half + deep, at - half + deep);
                if (city.Range(0f, 1f) < .65f) { city.Bin(at - half * .6f); if (city.Range(0f, 1f) < .6f) city.Bin(at + half * .65f + outward * .1f); } else city.Crate(at, city.Range(0f, 90f), .8f);
            }
        }
    }

    private const float GateCar = 1.55f; // from the door to the middle of the car: whoever touches the barrier does not touch the car

    /// <summary>
    /// One gate: a car across the crossing or two iron leaves in the alley. <paramref name="root"/> stands on the floor, local x across the
    /// passage, and is the barrier itself: switching it off makes the look open.
    /// </summary>
    public static void DressGate(Transform root, float width, float thickness)
    {
        var style = NoirStyle.Load(); if (!style || !root.parent) return;
        Vector2 foot = Flat(root.position); NoirCityMap.Way way = null; float best = 1f;
        foreach (var w in NoirCityMap.Of(root).Ways) { float off = Mathf.Abs((w.Middle - foot).magnitude - (w.Length * .5f - RunMapGeometry.GateOffset)) + Mathf.Abs(Vector2.Dot(w.Middle - foot, new Vector2(w.Along.y, -w.Along.x))); if (off < best) { best = off; way = w; } }
        if (way == null) { NoirRoomArt.Gate(root, Vector3.up * .8f, new Vector3(width, 1.6f, thickness * .6f)); return; }
        bool first = Vector2.Dot(way.Middle - foot, way.Along) > 0f; Vector3 inward = root.forward * (first ? 1f : -1f);
        var look = new GameObject(way.Crossing ? "Carro no caminho" : "Grade do beco").AddComponent<NoirGateLook>(); look.transform.SetParent(root.parent, false);
        if (way.Crossing)
        {
            int side = way.Exits[first ? 0 : 1]; Vector3 drive = root.right * side; look.transform.SetPositionAndRotation(root.position + inward * (GateCar - RunMapGeometry.GateOffset) + drive * .3f, Quaternion.LookRotation(drive));
            look.Drives(NoirRoomArt.GateCar(look.transform, style), Vector3.forward * (width * .5f + CarLength * .5f - .1f));
        }
        else
        {
            look.transform.SetPositionAndRotation(root.position, Quaternion.LookRotation(inward));
            NoirRoomArt.GateLeaves(look.transform, style, width, out var left, out var right); look.Swings(left, right, -87f);
        }
        look.Watch(root.gameObject);
    }

    // ------------------------------------------------------------------ street

    /// <summary>One floor under the whole city with its lines, after every room and passage found its place.</summary>
    internal static void DressStreet(NoirCityMap map)
    {
        var style = NoirStyle.Load(); if (!style) return;
        KeepRainOut(map, style); if (!style.materials.outside) return;
        var value = map.Pavement(StreetWidth, 1.15f, out int wide, out int deep); if (value == null) return;
        var plan = new Texture2D(wide, deep, TextureFormat.RHalf, false, true) { name = "Planta da cidade", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; var half = new ushort[value.Length]; for (int i = 0; i < half.Length; i++) half[i] = Mathf.FloatToHalf(value[i]);
        plan.SetPixelData(half, 0); plan.Apply(false, true); var area = map.Area; var root = new GameObject("Rua").transform; root.SetParent(map.transform, false); root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var ground = new Mesh { name = "Rua da cidade", vertices = new[] { P(area.min), P(new Vector2(area.xMin, area.yMax)), P(area.max), P(new Vector2(area.xMax, area.yMin)) }, triangles = new[] { 0, 1, 2, 0, 2, 3 }, normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up } }; ground.RecalculateBounds();
        var renderer = Add(root, "Asfalto e calçadas", ground, style.materials.outside, false); var block = new MaterialPropertyBlock(); block.SetTexture("_NoirCity", plan); block.SetVector("_NoirCityArea", new Vector4(area.xMin, area.yMin, 1f / area.width, 1f / area.height)); renderer.SetPropertyBlock(block);
        root.gameObject.AddComponent<NoirOwnedTexture>().Texture = plan;

        var paint = new NoirTones(); var line = new List<Vector2>(); var painted = new List<Vector2>(); float middle = StreetWidth * .5f; const float step = .25f, on = 1.6f, off = 1.5f, level = NoirRoomArt.StreetLevel + .015f;
        foreach (var contour in map.Contours)
        {
            // The middle of the street is the contour moved outwards, wherever this room is the nearest floor.
            middle = map.Indoor.Contains(contour) ? (StreetWidth + NoirCityMap.HousePavement) * .5f : StreetWidth * .5f;
            for (int i = 0, n = contour.Length; i < n; i++)
            {
                Vector2 a = contour[i], b = contour[(i + 1) % n], c = contour[(i + 2) % n], u = (b - a).normalized, v = (c - b).normalized, out_ = new Vector2(u.y, -u.x), next = new Vector2(v.y, -v.x); float length = (b - a).magnitude; int count = Mathf.Max(1, Mathf.RoundToInt(length / step));
                for (int k = 0; k < count; k++) Walk(Vector2.Lerp(a, b, k / (float)count) + out_ * middle);
                float turn = Vector2.SignedAngle(out_, next); if (turn > 4f) for (int k = 0, arc = Mathf.CeilToInt(turn * Mathf.Deg2Rad * middle / step); k < arc; k++) Walk(b + (Vector2)(Quaternion.Euler(0f, 0f, turn * k / arc) * out_) * middle);
            }
            Dashes();
            void Walk(Vector2 p)
            {
                if (Mathf.Abs(map.ToFloor(p) - middle) > .4f || map.ToBuilding(p) < 1.7f || map.IsTaken(p)) { Dashes(); return; }
                if (line.Count > 0) { float moved = (p - line[line.Count - 1]).magnitude; if (moved < .02f) return; if (moved > step * 2.2f) Dashes(); }
                line.Add(p);
            }
            // Whole dashes only, and never across the ones of the next room.
            void Dashes()
            {
                int own = painted.Count, from = 0; float walked = 0f; bool draw = true;
                for (int i = 1; i < line.Count; i++)
                {
                    walked += (line[i] - line[i - 1]).magnitude; if (walked < (draw ? on : off)) continue;
                    if (draw && !Crowded((line[from] + line[i]) * .5f, own))
                        for (int k = from + 1; k <= i; k++)
                        {
                            Vector2 a = line[k - 1], b = line[k], before = k > from + 1 ? (b - line[k - 2]).normalized : (b - a).normalized, after = k < i ? (line[k + 1] - a).normalized : (b - a).normalized; before = new Vector2(before.y, -before.x) * .08f; after = new Vector2(after.y, -after.x) * .08f;
                            paint.Quad(P(a - before, level), P(b - after, level), P(b + after, level), P(a + before, level), .46f); if (k == from + 1 || k == i) painted.Add(b);
                        }
                    draw = !draw; walked = 0f; from = i;
                }
                line.Clear();
            }
            bool Crowded(Vector2 p, int count) { for (int i = 0; i < count; i++) if ((painted[i] - p).sqrMagnitude < 5.3f) return true; return false; }
        }
        if (!paint.IsEmpty && style.materials.tone) Add(root, "Linhas da rua", paint.ToMesh("Linhas da rua"), style.materials.tone, false);

        Vector3 P(Vector2 p, float y = NoirRoomArt.StreetLevel) => new Vector3(p.x, y, p.y);
    }

    private static void KeepRainOut(NoirCityMap map, NoirStyle style)
    {
        var plan = style.materials.cityRain ? map.HousePlan() : null; if (!plan) return;
        var area = map.Area; var block = new MaterialPropertyBlock(); block.SetTexture("_NoirIndoor", plan); block.SetVector("_NoirIndoorArea", new Vector4(area.xMin, area.yMin, 1f / area.width, 1f / area.height));
        foreach (var rain in map.Rains) if (rain) { rain.sharedMaterial = style.materials.cityRain; rain.SetPropertyBlock(block); }
        map.gameObject.AddComponent<NoirOwnedTexture>().Texture = plan;
    }

    /// <summary>Destroys the texture that this place drew for itself.</summary>
    private sealed class NoirOwnedTexture : MonoBehaviour { public Texture Texture; private void OnDestroy() { if (Texture) Destroy(Texture); } }
}
