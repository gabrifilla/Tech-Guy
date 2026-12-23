using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Areas of the new Nexus that are always there (Etapa 2, 23/12/2026): Ico's workshop, Dante's bedroom and the training
/// ring, plus the stations of every area. Each area is batched on its own, so it is culled whole and keeps its few lights.
/// Names under "Estações" are a contract with the run logic: do not rename them.
/// </summary>
public static partial class NexusPlazaBuilder
{
    private static readonly Rect Workshop = new Rect(-31, -6, 16, 12), WorkshopBridge = new Rect(-15, -1.5f, 3, 3),
        Bedroom = new Rect(-33, 8, 8, 8), BedroomBridge = new Rect(-29.5f, 6, 3, 2),
        Training = new Rect(-23, -18.5f, 10, 9), TrainingBridge = new Rect(-20.5f, -9.5f, 3, 3.5f);
    private static Rect[] Annexes => new[] { Workshop, WorkshopBridge, Bedroom, BedroomBridge, Training, TrainingBridge };
    /// <summary>Everything that never moves: the plaza, the crossing and the areas.</summary>
    private static Rect[] Fixed => Deck.Concat(Annexes).ToArray();

    private const string TrainingSource = "Assets/_Project/Scenes/NexusBlockout.unity", PaintedFolder = "Assets/_Project/Art/Nexus/Painted/";
    private static readonly Vector3 ArchiveAt = new Vector3(8.3f, 0, 5.6f), TerminalAt = new Vector3(25.9f, 0, -.2f);

    private static Material _amber, _amberDim, _gold, _workFloor, _workFloorLight, _wood, _roomFloor, _roomFloorDark, _roomWall, _cloth, _sheet, _rose, _mat, _matLight, _rope, _artifact;

    private static void CreateAreaMaterials()
    {
        _amber = Toon("Âmbar da oficina", new Color(.6f, .28f, .07f), new Color(1.05f, .34f, .04f)); _amberDim = Toon("Âmbar apagado", new Color(.4f, .24f, .09f), new Color(.42f, .19f, .04f));
        _gold = Toon("Ouro equipado", new Color(.85f, .62f, .2f), new Color(1.9f, 1.4f, .5f));
        _workFloor = Toon("Piso da oficina", new Color(.285f, .285f, .31f)); _workFloorLight = Toon("Piso claro da oficina", new Color(.35f, .335f, .345f)); _wood = Toon("Bancada", new Color(.47f, .33f, .24f));
        _roomFloor = Toon("Piso do quarto", new Color(.37f, .27f, .3f)); _roomFloorDark = Toon("Piso escuro do quarto", new Color(.31f, .225f, .26f)); _roomWall = Toon("Parede do quarto", new Color(.4f, .27f, .335f));
        _cloth = Toon("Tecido do quarto", new Color(.5f, .27f, .34f)); _sheet = Toon("Lençol", new Color(.74f, .69f, .7f)); _rose = Toon("Luz do quarto", new Color(.6f, .26f, .36f), new Color(1.15f, .42f, .56f));
        _mat = Toon("Tatame", new Color(.2f, .33f, .36f)); _matLight = Toon("Tatame claro", new Color(.27f, .41f, .43f)); _rope = Toon("Corda do ringue", new Color(.58f, .54f, .52f));
        _artifact = Toon("Artefato", Color.white);
    }

    // ---------------------------------------------------------------- shared pieces
    /// <summary>Draws an area with a kit of its own, in world space, flushed under one object.</summary>
    private static void Area(Transform room, string name, int seed, Action<Transform> draw)
    {
        var outer = _kit; _kit = new ServerCoreKit(_m, new System.Random(seed), true, SaveMesh) { Layer = 2 };
        var root = Child(room, name); draw(root); _kit.Flush(Child(root, "Cenário")); _kit = outer;
    }

    /// <summary>A separate object (it moves, or is switched) drawn in its own space, one submesh per material.</summary>
    private static Transform Prop(string name, Transform parent, Vector3 local, Quaternion turn, Action draw)
    {
        var outer = _kit; _kit = new ServerCoreKit(_m, new System.Random(name.Length * 31 + 7), true, SaveMesh);
        draw(); var (mesh, materials) = Combine(_kit, name); _kit = outer;
        var prop = Child(parent, name); prop.gameObject.layer = 2; prop.localPosition = local; prop.localRotation = turn;
        prop.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; prop.gameObject.AddComponent<MeshRenderer>().sharedMaterials = materials;
        return prop;
    }

    private static void Floats(Transform prop, float degrees, float height)
    {
        var motion = new SerializedObject(prop.gameObject.AddComponent<LobbyCoreMotion>());
        motion.FindProperty("_degreesPerSecond").floatValue = degrees; motion.FindProperty("_floatAmplitude").floatValue = height; motion.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Obstacle(string name, Vector3 at, Vector3 size, Quaternion? turn = null) => Solids.Add((name, at + Vector3.up * size.y * .5f, size, turn ?? Quaternion.identity));

    private static void AreaFloor(Rect r, int nx, int nz, Func<bool, Material> tile, Material edge)
    {
        float w = r.width / nx, d = r.height / nz;
        for (int ix = 0; ix < nx; ix++)
            for (int iz = 0; iz < nz; iz++)
            {
                var at = new Vector3(r.xMin + (ix + .5f) * w, 0, r.yMin + (iz + .5f) * d); bool border = ix == 0 || iz == 0 || ix == nx - 1 || iz == nz - 1; float skirt = border ? .3f : 0;
                Box(tile(border), at + Vector3.down * .2f, new Vector3(w - .06f, .4f, d - .06f), .05f); Box(_m.Slab, at + Vector3.down * .85f, new Vector3(w - skirt, 1f, d - skirt), .05f);
                if (border && Chance(.65f)) Box(_m.Slab, at + new Vector3(Range(-.3f, .3f), Range(-2.3f, -1.6f), Range(-.3f, .3f)), Vector3.one * Range(.5f, 1.1f), .05f);
            }
        foreach (var (a, b) in Edges(new[] { r }, Fixed)) EdgeLight(_kit, edge, a, b);
    }

    /// <summary>Same planks as the bridge of a dock, but laid for good; two lit posts stand where one steps onto it.</summary>
    private static void FixedBridge(Rect r, bool eastWest, Vector3 from, Material light)
    {
        Vector3 along = eastWest ? Vector3.right : Vector3.forward, middle = Flat(r.center); var turn = Quaternion.LookRotation(along);
        float length = eastWest ? r.width : r.height, across = eastWest ? r.height : r.width; int planks = Mathf.RoundToInt(length); float step = length / planks;
        for (int i = 0; i < planks; i++)
        {
            Vector3 at = middle + along * ((i + .5f) * step - length * .5f);
            Box(_m.FloorC, at + Vector3.down * .15f, new Vector3(across, .3f, step - .06f), .04f, turn); Box(_m.Slab, at + Vector3.down * .5f, new Vector3(across - .6f, .4f, step - .1f), .05f, turn);
            foreach (float side in new[] { -1f, 1f })
            { Box(_m.Trim, at + turn * new Vector3(side * (across * .5f - .1f), .03f, 0), new Vector3(.14f, .1f, step - .06f), .02f, turn); Box(light, at + turn * new Vector3(side * (across * .5f - .32f), .012f, 0), new Vector3(.07f, .03f, step - .1f), .008f, turn); }
        }
        foreach (float side in new[] { -1f, 1f })
        {
            var at = from + turn * new Vector3(side * (across * .5f + .45f), 0, 0);
            Box(_m.Rack, at + Vector3.up * .55f, new Vector3(.5f, 1.1f, .5f), .07f); Box(_m.Trim, at + Vector3.up * 1.12f, new Vector3(.58f, .08f, .58f), .02f); Box(light, at + Vector3.up * 1.24f, new Vector3(.3f, .16f, .3f), .04f);
            Box(light, at + new Vector3(0, .6f, -.26f), new Vector3(.1f, .6f, .03f), .01f);
            Obstacle("Poste da passagem", at, new Vector3(.5f, 1.2f, .5f));
        }
    }

    private static void LooseBlocks(Rect r)
    {
        for (float x = r.xMin - 4; x <= r.xMax + 4; x += 1.8f)
            for (float z = r.yMin - 4; z <= r.yMax + 4; z += 1.8f)
            {
                float distance = Distance(r, x, z);
                if (distance <= .1f || distance > 4.5f || !Chance(.85f - distance * .17f) || Fixed.Min(f => Distance(f, x, z)) < 1.1f || Docks.Any(d => Distance(d.Floor, x, z) < 1.4f)) continue;
                float size = Mathf.Lerp(1.2f, .4f, distance / 4.5f) * Range(.7f, 1.1f); var point = new Vector3(x + Range(-.4f, .4f), -.9f - distance * Range(.2f, .7f), z + Range(-.4f, .4f));
                var turn = Quaternion.Euler(Range(-9, 9) * distance, Range(-8, 8) * distance, Range(-9, 9) * distance);
                Box(Chance(.5f) ? _m.FloorB : _m.Slab, point, new Vector3(size, size * .6f, size), .05f, turn);
                if (Chance(.16f)) Box(_m.CyanDim, point + turn * Vector3.up * size * .31f, new Vector3(size * .55f, .03f, .06f), .01f, turn);
            }
    }

    private static void Crate(Vector3 at, float yaw, float size, Material mark)
    {
        var turn = Quaternion.Euler(0, yaw, 0); Box(_m.Blade, at + Vector3.up * size * .4f, new Vector3(size, size * .8f, size * .85f), .06f, turn);
        Box(_m.Rack, at + Vector3.up * size * .82f, new Vector3(size * 1.05f, .08f, size * .9f), .02f, turn); Box(mark, at + turn * new Vector3(0, size * .42f, -size * .43f), new Vector3(size * .5f, .06f, .03f), .01f, turn);
        Obstacle("Caixa", at, new Vector3(size, size, size * .85f), turn);
    }

    // ---------------------------------------------------------------- Ico's workshop
    private static void BuildWorkshop(Transform room, Transform stations, Transform player)
    {
        Vector3 o = Flat(Workshop.center); Vector3 P(float x, float y, float z) => o + new Vector3(x, y, z);
        Area(room, "Oficina da Ico", 4101, root =>
        {
            var m = _m;
            AreaFloor(Workshop, 8, 6, border => Chance(border ? .3f : .12f) ? _workFloorLight : _workFloor, _amberDim); LooseBlocks(Workshop);
            FixedBridge(WorkshopBridge, true, new Vector3(Plaza.xMin + .35f, 0, 0), _amber);
            // Traces: from the bridge to the Gauntlet, which is what this place is about.
            foreach (float side in new[] { -.55f, .55f }) Box(_amberDim, P(5.3f, .012f, side), new Vector3(5.2f, .025f, .06f), .008f);

            // Back wall: tool panels over the workbench. The door to the bedroom stays open at its left.
            for (int i = 0; i < 6; i++)
            {
                float x = -2.55f + i * 1.9f; float height = i % 2 == 0 ? 2.5f : 2.3f;
                Box(m.Rack, P(x, height * .5f, 5.72f), new Vector3(1.84f, height, .3f), .05f); Box(m.Trim, P(x, height + .02f, 5.7f), new Vector3(1.86f, .09f, .38f), .02f);
                Box(_amberDim, P(x, height - .2f, 5.55f), new Vector3(1.5f, .05f, .03f), .01f);
            }
            Obstacle("Parede da oficina", P(2.2f, 0, 5.72f), new Vector3(11.4f, 2.5f, .3f));
            // Workbench with what Ico is taking apart.
            Box(_wood, P(.2f, .94f, 4.75f), new Vector3(5.2f, .14f, 1.25f), .04f);
            foreach (float x in new[] { -2.1f, .2f, 2.5f }) Box(m.Blade, P(x, .44f, 4.8f), new Vector3(.5f, .88f, 1f), .05f);
            Box(_amber, P(.2f, .84f, 4.12f), new Vector3(4.9f, .04f, .03f), .01f);
            Obstacle("Bancada", P(.2f, 0, 4.75f), new Vector3(5.3f, 1.1f, 1.3f));
            for (int i = 0; i < 7; i++) // tools hung on the panel
            {
                float x = -2.2f + i * .62f, tall = i % 3 == 0 ? .62f : i % 3 == 1 ? .45f : .54f;
                Box(i % 2 == 0 ? m.Trim : m.Blade, P(x, 1.72f, 5.5f), new Vector3(.09f, tall, .06f), .02f); Box(i % 3 == 1 ? _wood : m.Trim, P(x, 1.72f + tall * .5f, 5.48f), new Vector3(i % 3 == 0 ? .3f : .2f, .14f, .09f), .03f);
            }
            Box(m.Trim, P(-.5f, 1.1f, 4.6f), new Vector3(.9f, .08f, .6f), .02f, Quaternion.Euler(0, 12, 0)); Box(m.Slab, P(-.5f, 1.2f, 4.6f), new Vector3(.6f, .14f, .4f), .03f, Quaternion.Euler(0, 12, 0)); Box(m.Cyan, P(-.5f, 1.29f, 4.6f), new Vector3(.24f, .05f, .24f), .01f, Quaternion.Euler(0, 12, 0));
            for (int i = 0; i < 4; i++) Box(i % 2 == 0 ? _amber : m.Trim, P(.75f + i * .24f, 1.08f, 4.5f + i % 2 * .2f), new Vector3(.13f, .13f, .13f), .02f, Quaternion.Euler(0, i * 25, 0));
            Box(m.Rack, P(2.1f, 1.32f, 4.95f), new Vector3(1.1f, .7f, .08f), .03f, Quaternion.Euler(-8, 12, 0)); Box(_amberDim, P(2.1f, 1.32f, 4.95f) + Quaternion.Euler(-8, 12, 0) * Vector3.back * .05f, new Vector3(.98f, .58f, .02f), .008f, Quaternion.Euler(-8, 12, 0));
            for (int i = 0; i < 4; i++) Box(_amber, P(2.1f, 1.32f, 4.95f) + Quaternion.Euler(-8, 12, 0) * new Vector3(-.12f + i % 2 * .1f, .18f - i * .12f, -.07f), new Vector3(.6f - i % 2 * .2f, .035f, .015f), .005f, Quaternion.Euler(-8, 12, 0));
            // Articulated arm over the bench: the tallest shape in the workshop.
            Vector3 foot = P(-2f, 1f, 4.9f), elbow = P(-2.35f, 2.75f, 4.6f), wrist = P(-1.15f, 2.45f, 4.35f), tip = P(-.62f, 1.62f, 4.5f);
            _kit.Prism(m.Trim, foot + Vector3.up * .1f, .36f, .28f, .22f, 8);
            foreach (var (a, b, thick) in new[] { (foot, elbow, .24f), (elbow, wrist, .2f), (wrist, tip, .13f) }) Box(m.Blade, (a + b) * .5f, new Vector3(thick, thick, Vector3.Distance(a, b)), .04f, Quaternion.LookRotation(b - a));
            foreach (var joint in new[] { elbow, wrist }) { Box(_wood, joint, Vector3.one * .36f, .08f); Box(_amber, joint + Vector3.back * .19f, new Vector3(.16f, .16f, .02f), .01f); }
            Box(m.CoreInner, tip, Vector3.one * .1f, .02f);

            // West side: parts waiting, cable and power cells. Low at the front, so nothing hides whoever walks behind.
            foreach (var (x, z) in new[] { (-7.1f, 3.9f), (-7.2f, 2.7f), (-6.9f, 1.5f) })
            {
                _kit.Prism(m.Rack, P(x, .1f, z), .46f, .46f, .2f, 10); _kit.Prism(m.Blade, P(x, .7f, z), .36f, .36f, 1f, 10); _kit.Prism(_amber, P(x, .72f, z), .38f, .38f, .14f, 10); _kit.Prism(m.Trim, P(x, 1.26f, z), .42f, .34f, .14f, 10);
                Obstacle("Célula de energia", P(x, 0, z), new Vector3(.8f, 1.3f, .8f));
            }
            _kit.Tube(m.Cable, .08f, P(-7.1f, .15f, 1.1f), P(-7.4f, .08f, -.4f), P(-6f, .08f, -.9f), P(-6.9f, .1f, -2.3f));
            Crate(P(-6.9f, 0, -2.9f), 12, 1.15f, _amberDim); Crate(P(-6.9f, .98f, -2.85f), -14, .7f, _amberDim); Crate(P(-6.2f, 0, -4.7f), -20, .95f, m.CyanDim);
            _kit.Prism(m.Cable, P(6.9f, .32f, -4.7f), .42f, .42f, .5f, 12); _kit.Prism(_m.Cable, P(6.9f, .67f, -4.7f), .2f, .18f, .08f, 10); foreach (float y in new[] { .05f, .6f }) _kit.Prism(_wood, P(6.9f, y, -4.7f), .56f, .56f, .09f, 12); Obstacle("Carretel", P(6.9f, 0, -4.7f), new Vector3(1f, .8f, 1f));
            Lantern(_kit, P(7.3f, 0, -2.6f)); Lantern(_kit, P(-3f, 0, -5.2f));

            Pedestal(stations, "Pedestal Manopla", P(.6f, 0, 2.2f), true, true, DrawGauntlet);
            Pedestal(stations, "Pedestal Arco", P(-2.9f, 0, 1.3f), false, false, DrawBow);
            Pedestal(stations, "Pedestal Lança", P(3.9f, 0, 1.2f), false, false, DrawSpear);
            BuildCabinet(stations, P(6.25f, 0, 5f), player);

            ServerCoreKit.PointLight(root, "Luz da bancada", P(-.6f, 3.1f, 3.6f), new Color(1f, .7f, .36f), 24f, 8.5f);
            ServerCoreKit.PointLight(root, "Luz da Manopla", P(.6f, 4f, .4f), new Color(1f, .9f, .76f), 24f, 7f);
        });
    }

    private static void Pedestal(Transform stations, string name, Vector3 at, bool hero, bool equipped, Action weapon)
    {
        float r = hero ? .95f : .72f, top = hero ? 1.02f : .84f; var m = _m;
        _kit.Prism(m.Slab, at + Vector3.up * .07f, r + .1f, r + .02f, .14f, 8); _kit.Prism(m.Rack, at + Vector3.up * (.14f + top * .4f), r * .62f, r * .5f, top * .8f, 8);
        _kit.Prism(m.Blade, at + Vector3.up * (top - .06f), r * .62f, r * .84f, .2f, 8); _kit.Prism(m.Trim, at + Vector3.up * (top + .07f), r * .88f, r * .86f, .07f, 8);
        _kit.Prism(hero ? _amber : _amberDim, at + Vector3.up * (top + .115f), r * .52f, r * .5f, .03f, 8);
        foreach (float side in new[] { -1f, 1f }) Box(_amberDim, at + new Vector3(side * .16f, top * .52f, -r * .56f), new Vector3(.07f, top * .5f, .05f), .01f);
        if (hero)
        {
            // Wide plate and two arms that cradle the Gauntlet: seen first from the door.
            _kit.Prism(_workFloorLight, at + Vector3.up * .012f, 2.05f, 2.03f, .024f, 16); _kit.Ring(_amber, at + Vector3.up * .02f, 1.9f, 40, .06f, .5f);
            foreach (float side in new[] { -1f, 1f })
            {
                Box(m.Rack, at + new Vector3(side * 1.12f, .9f, .25f), new Vector3(.26f, 1.8f, .4f), .06f, Quaternion.Euler(0, 0, side * -8)); Box(m.Trim, at + new Vector3(side * .98f, 1.95f, .25f), new Vector3(.34f, .5f, .46f), .06f, Quaternion.Euler(0, 0, side * 24));
                Box(_amber, at + new Vector3(side * 1.1f, .95f, .03f), new Vector3(.08f, 1.1f, .04f), .01f, Quaternion.Euler(0, 0, side * -8));
            }
        }
        Obstacle(name, at, hero ? new Vector3(2.4f, 1.6f, 1.6f) : new Vector3(1.4f, 1.6f, 1.4f));

        var station = Child(stations, name); station.position = at;
        Child(station, "Interaction point").localPosition = new Vector3(0, .06f, hero ? -1.9f : -1.75f);
        Floats(Prop("Weapon display", station, new Vector3(0, top + .32f, 0), Quaternion.identity, weapon), hero ? 16f : 0f, .05f);
        // Gold is only ever "this one is with you": a ring on the floor and a mark over the weapon.
        var indicator = Prop("Equipped indicator", station, Vector3.zero, Quaternion.identity, () =>
        {
            _kit.Ring(_gold, Vector3.up * .05f, r + .32f, 28, .12f, 1f); _kit.Prism(_gold, Vector3.up * (top + .07f), r * .92f, r * .92f, .05f, 8);
            var mark = Vector3.up * (hero ? 2.95f : 2.95f); foreach (float side in new[] { -1f, 1f }) Box(_gold, mark + new Vector3(side * .12f, 0, 0), new Vector3(.34f, .1f, .1f), .02f, Quaternion.Euler(0, 0, side * 40));
        });
        indicator.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; indicator.gameObject.SetActive(equipped);
    }

    private static void DrawGauntlet()
    {
        var m = _m;
        _kit.Prism(m.Blade, new Vector3(0, .22f, 0), .4f, .3f, .5f, 8); _kit.Prism(m.Trim, new Vector3(0, .02f, 0), .44f, .44f, .1f, 8); _kit.Prism(_amber, new Vector3(0, .5f, 0), .32f, .32f, .07f, 8);
        Box(m.Blade, new Vector3(0, .82f, 0), new Vector3(.8f, .56f, .62f), .1f); Box(m.Trim, new Vector3(0, 1.1f, .02f), new Vector3(.84f, .12f, .6f), .04f);
        for (int i = 0; i < 4; i++)
        {
            float x = -.3f + i * .2f; Box(m.Trim, new Vector3(x, 1f, -.36f), new Vector3(.18f, .24f, .24f), .05f); Box(m.Blade, new Vector3(x, .76f, -.4f), new Vector3(.17f, .26f, .2f), .05f); Box(_amber, new Vector3(x, 1.17f, -.16f), new Vector3(.1f, .05f, .22f), .01f);
        }
        Box(m.Trim, new Vector3(-.44f, .72f, -.24f), new Vector3(.2f, .22f, .46f), .06f, Quaternion.Euler(0, -20, 0));
        foreach (float side in new[] { -1f, 1f }) { Box(m.CoreInner, new Vector3(0, .82f, side * .32f), new Vector3(.2f, .2f, .04f), .03f); Box(m.Cyan, new Vector3(0, .82f, side * .315f), new Vector3(.3f, .3f, .03f), .01f, Quaternion.Euler(0, 0, 45)); }
    }

    private static void DrawBow()
    {
        var m = _m; var lean = Quaternion.Euler(0, 0, -14); Vector3 L(float x, float y) => new Vector3(0, .95f, 0) + lean * new Vector3(x, y, 0);
        foreach (float side in new[] { -1f, 1f })
        {
            _kit.Tube(m.Trim, .075f, L(.34f, side * .12f), L(.42f, side * .5f), L(.12f, side * .75f), L(-.22f, side * .98f)); Box(_amber, L(-.22f, side * .96f), new Vector3(.14f, .14f, .14f), .03f, lean);
            Box(m.Blade, L(.33f, side * .36f), new Vector3(.12f, .34f, .16f), .03f, lean * Quaternion.Euler(0, 0, side * 14));
        }
        Box(m.Blade, L(.34f, 0), new Vector3(.17f, .34f, .2f), .04f, lean); Box(m.Cyan, L(-.22f, 0), new Vector3(.025f, 1.9f, .025f), .005f, lean);
        Box(m.Cyan, L(.2f, 0), new Vector3(1.05f, .05f, .05f), .01f, lean); Box(m.CoreInner, L(.78f, 0), new Vector3(.18f, .13f, .1f), .03f, lean * Quaternion.Euler(0, 0, 45));
    }

    private static void DrawSpear()
    {
        var m = _m; var lean = Quaternion.Euler(0, 0, 24); Vector3 L(float y) => new Vector3(0, .95f, 0) + lean * Vector3.up * y;
        Box(m.Blade, L(-.15f), new Vector3(.1f, 1.9f, .1f), .03f, lean); foreach (float y in new[] { -.95f, -.35f, .1f, .68f }) Box(m.Trim, L(y), new Vector3(.17f, .12f, .17f), .03f, lean);
        _kit.Batch(m.Trim).Loft(L(1.08f), lean, 4, (-.36f, .05f), (-.2f, .2f), (.42f, .01f)); Box(m.Cyan, L(1f), new Vector3(.05f, .5f, .2f), .01f, lean);
        foreach (float side in new[] { -1f, 1f }) Box(_amber, L(.74f) + lean * new Vector3(side * .19f, .05f, 0), new Vector3(.24f, .07f, .07f), .02f, lean * Quaternion.Euler(0, 0, side * 35));
    }

    private static void BuildCabinet(Transform stations, Vector3 at, Transform player)
    {
        var m = _m; int count = Artifacts.All.Count; const float pitch = .76f; float width = count * pitch + .2f;
        Box(m.Rack, at + new Vector3(0, .35f, 0), new Vector3(width, .7f, .72f), .06f); Box(m.Rack, at + new Vector3(0, 1.35f, .28f), new Vector3(width, 1.4f, .14f), .04f);
        Box(m.Trim, at + new Vector3(0, .73f, -.02f), new Vector3(width + .08f, .08f, .8f), .02f); Box(m.Blade, at + new Vector3(0, 2.1f, 0), new Vector3(width + .12f, .22f, .78f), .05f); Box(m.Trim, at + new Vector3(0, 2.24f, 0), new Vector3(width + .2f, .07f, .86f), .02f);
        for (int i = 0; i <= count; i++) Box(m.Trim, at + new Vector3((i - count * .5f) * pitch, 1.38f, 0), new Vector3(.08f, 1.26f, .6f), .02f);
        for (int i = 0; i < count; i++) { float x = (i - (count - 1) * .5f) * pitch; Box(m.Blade, at + new Vector3(x, .36f, -.37f), new Vector3(pitch - .14f, .46f, .05f), .02f); Box(_amberDim, at + new Vector3(x, .46f, -.405f), new Vector3(.3f, .05f, .02f), .008f); }
        Obstacle("Armário de Artefatos", at, new Vector3(width + .1f, 2.2f, .76f));

        var root = Child(stations, "Armário de Artefatos"); root.position = at; var niches = new ArtifactCabinet.Niche[count];
        var shapes = new Action<ServerCoreGeometry>[] { WrapShape, MouthguardShape, BellShape, HookShape };
        for (int i = 0; i < count; i++)
        {
            float x = (i - (count - 1) * .5f) * pitch; string name = "Nicho " + (i + 1);
            var back = _kit.Part(name + " - fundo", root, _artifact, g => g.Block(Vector3.zero, new Vector3(pitch - .1f, 1.2f, .03f), Quaternion.identity), new Vector3(x, 1.38f, .19f), Quaternion.identity);
            var item = _kit.Part(name + " - artefato", root, _artifact, shapes[i % shapes.Length], new Vector3(x, 1.32f, -.06f), Quaternion.identity);
            var frame = Prop(name + " - equipado", root, new Vector3(x, 1.38f, -.31f), Quaternion.identity, () =>
            {
                foreach (float side in new[] { -1f, 1f }) { Box(_gold, new Vector3(side * pitch * .5f, 0, 0), new Vector3(.09f, 1.3f, .06f), .01f); Box(_gold, new Vector3(0, side * .62f, 0), new Vector3(pitch, .09f, .06f), .01f); }
            });
            frame.gameObject.SetActive(false); back.shadowCastingMode = ShadowCastingMode.Off;
            niches[i] = new ArtifactCabinet.Niche { back = back, item = item, equippedMark = frame.gameObject };
        }
        var glow = ServerCoreKit.PointLight(root, "Luz do armário", new Vector3(0, 1.9f, -1.3f), new Color(.3f, .92f, 1f), 5f, 4f);
        var cabinet = root.gameObject.AddComponent<ArtifactCabinet>(); cabinet.Configure(player); cabinet.ConfigureVisuals(niches, glow);
    }

    // Each artifact has its own silhouette, in the order of Artifacts.All.
    private static void WrapShape(ServerCoreGeometry g)
    {
        var side = Quaternion.Euler(90, 0, 0); g.Loft(new Vector3(0, .02f, 0), side, 12, (-.13f, .2f), (.13f, .2f)); g.Loft(new Vector3(0, .02f, -.15f), side, 8, (-.02f, .09f), (.02f, .09f));
        g.Box(new Vector3(.16f, -.2f, 0), new Vector3(.34f, .05f, .24f), .01f, Quaternion.Euler(0, 0, -14));
    }
    private static void MouthguardShape(ServerCoreGeometry g)
    { for (int i = 0; i < 7; i++) { float a = -90 + i * 30; var turn = Quaternion.Euler(0, 0, -a); g.Box(turn * Vector3.up * .22f + Vector3.down * .06f, new Vector3(.13f, .11f, .24f), .02f, turn); } }
    private static void BellShape(ServerCoreGeometry g)
    {
        g.Loft(new Vector3(0, .02f, 0), Quaternion.identity, 10, (-.16f, .25f), (-.08f, .2f), (.12f, .14f), (.19f, .04f)); g.Box(new Vector3(0, .24f, 0), new Vector3(.09f, .1f, .09f), .02f, Quaternion.identity); g.Box(new Vector3(0, -.24f, 0), new Vector3(.56f, .09f, .34f), .02f, Quaternion.identity);
    }
    private static void HookShape(ServerCoreGeometry g)
    {
        var points = new List<Vector3> { new Vector3(.12f, .34f, 0), new Vector3(.12f, .1f, 0), new Vector3(.12f, -.08f, 0) };
        for (int i = 1; i <= 6; i++) { float a = i * 30 * Mathf.Deg2Rad; points.Add(new Vector3(-.03f + Mathf.Cos(a) * .15f, -.08f - Mathf.Sin(a) * .17f, 0)); }
        points.Add(new Vector3(-.18f, .06f, 0)); g.Tube(points, .04f, 6); g.Box(new Vector3(.12f, .36f, 0), new Vector3(.15f, .1f, .08f), .02f, Quaternion.identity); g.Box(new Vector3(-.14f, .05f, 0), new Vector3(.05f, .13f, .05f), .01f, Quaternion.Euler(0, 0, -35));
    }

    // ---------------------------------------------------------------- Dante's bedroom
    private static void BuildBedroom(Transform room)
    {
        Vector3 o = Flat(Bedroom.center); Vector3 P(float x, float y, float z) => o + new Vector3(x, y, z);
        Area(room, "Quarto do Dante", 4102, root =>
        {
            var m = _m;
            AreaFloor(Bedroom, 8, 3, border => Chance(.4f) ? _roomFloorDark : _roomFloor, _rose); LooseBlocks(Bedroom);
            FixedBridge(BedroomBridge, false, new Vector3(BedroomBridge.center.x, 0, Workshop.yMax - .35f), _rose);
            // One real wall, where the pictures hang; the other sides stay open to the void.
            Box(_roomWall, P(0, 1.8f, 3.82f), new Vector3(8f, 3.6f, .3f), .05f); Box(_wood, P(0, .16f, 3.64f), new Vector3(8f, .3f, .08f), .02f); Box(_wood, P(0, 3.65f, 3.78f), new Vector3(8.15f, .14f, .46f), .03f);
            foreach (float side in new[] { -1f, 1f }) { Box(_roomWall, P(side * 3.86f, .55f, 1.9f), new Vector3(.26f, 1.1f, 3.9f), .04f); Box(_wood, P(side * 3.86f, 1.13f, 1.9f), new Vector3(.36f, .1f, 3.95f), .02f); Obstacle("Mureta do quarto", P(side * 3.86f, 0, 1.9f), new Vector3(.26f, 1.2f, 3.9f)); }
            Obstacle("Parede do quarto", P(0, 0, 3.82f), new Vector3(8f, 3.6f, .3f));

            var paintings = Child(root, "Pinturas");
            Painting(paintings, "quarto-dante", P(.25f, 2.72f, 3.6f), 2.5f); Painting(paintings, "oficina-ico", P(-2.5f, 2.8f, 3.6f), 1.95f); Painting(paintings, "laboratorio-desconhecido", P(2.88f, 2.85f, 3.6f), 1.8f);
            Painting(paintings, "patio-travessia", P(-2.05f, 1.66f, 3.6f), 1.3f); Painting(paintings, "saguao-reconexao", P(3.05f, 1.72f, 3.6f), 1.2f);

            // Bed along the west wall, left as he woke up from it.
            Box(_wood, P(-2.65f, .24f, 1.75f), new Vector3(1.95f, .34f, 3.3f), .05f); Box(_sheet, P(-2.65f, .5f, 1.75f), new Vector3(1.8f, .24f, 3.15f), .08f); Box(_wood, P(-2.65f, .6f, 3.45f), new Vector3(2.05f, 1.1f, .16f), .05f);
            Box(_cloth, P(-2.6f, .62f, 1.05f), new Vector3(1.94f, .16f, 1.85f), .07f, Quaternion.Euler(0, 3, 0)); Box(_cloth, P(-2.15f, .7f, 1.9f), new Vector3(1.1f, .16f, .5f), .07f, Quaternion.Euler(0, 24, 5));
            Box(_sheet, P(-2.75f, .7f, 2.95f), new Vector3(1.15f, .2f, .55f), .09f, Quaternion.Euler(0, -8, 0)); Obstacle("Cama", P(-2.65f, 0, 1.75f), new Vector3(2f, .9f, 3.4f));
            Box(_wood, P(-1.25f, .3f, 3.15f), new Vector3(.6f, .6f, .6f), .04f); _kit.Prism(m.Rack, P(-1.25f, .72f, 3.15f), .1f, .06f, .24f, 8); _kit.Prism(_warm, P(-1.25f, .96f, 3.15f), .22f, .14f, .26f, 8); Obstacle("Criado-mudo", P(-1.25f, 0, 3.15f), new Vector3(.6f, 1f, .6f));

            // The desk where everything started: the only cold light of the room.
            Box(_wood, P(1.75f, .82f, 2.95f), new Vector3(3f, .12f, 1.2f), .03f); foreach (float x in new[] { .4f, 3.1f }) Box(m.Rack, P(x, .4f, 2.95f), new Vector3(.12f, .78f, 1f), .03f); Obstacle("Mesa", P(1.75f, 0, 2.95f), new Vector3(3.05f, 1f, 1.25f));
            Box(m.Rack, P(1.6f, .92f, 3.2f), new Vector3(.6f, .06f, .3f), .02f); Box(m.Rack, P(1.6f, 1.1f, 3.25f), new Vector3(.1f, .4f, .08f), .02f);
            Box(m.Slab, P(1.6f, 1.52f, 3.2f), new Vector3(1.55f, .92f, .08f), .03f); Box(m.CyanDim, P(1.6f, 1.52f, 3.15f), new Vector3(1.43f, .8f, .02f), .008f);
            for (int i = 0; i < 6; i++) Box(i == 3 ? _amber : m.Cyan, P(1.12f + (i % 3) * .1f + (i % 2 == 0 ? .16f : .24f), 1.8f - i * .11f, 3.13f), new Vector3(i % 2 == 0 ? .5f : .7f, .04f, .015f), .005f);
            Box(m.Slab, P(1.55f, .9f, 2.62f), new Vector3(.9f, .05f, .3f), .015f); for (int i = 0; i < 3; i++) Box(m.CyanDim, P(1.55f, .93f, 2.53f + i * .09f), new Vector3(.8f, .015f, .04f), .004f); Box(m.Trim, P(2.25f, .91f, 2.62f), new Vector3(.13f, .06f, .19f), .02f);
            _kit.Prism(_sheet, P(.62f, .97f, 2.75f), .08f, .09f, .18f, 8); foreach (float x in new[] { 2.7f, 2.92f }) _kit.Prism(x < 2.8f ? _cloth : m.Cyan, P(x, 1f, 3.05f), .07f, .07f, .24f, 8);
            Box(m.Rack, P(2.75f, .32f, 2.75f), new Vector3(.36f, .62f, .75f), .04f); Box(m.Cyan, P(2.75f, .34f, 2.36f), new Vector3(.06f, .44f, .02f), .008f);
            // Chair pushed back, turned as if he had just stood up.
            Vector3 seat = P(1.35f, 0, 1.6f); var turned = Quaternion.Euler(0, 28, 0);
            for (int i = 0; i < 5; i++) { var leg = Quaternion.Euler(0, i * 72, 0); Box(m.Rack, seat + leg * Vector3.forward * .2f + Vector3.up * .07f, new Vector3(.08f, .07f, .42f), .02f, leg); }
            Box(m.Trim, seat + Vector3.up * .28f, new Vector3(.08f, .4f, .08f), .02f); Box(_cloth, seat + Vector3.up * .52f, new Vector3(.62f, .14f, .6f), .05f, turned); Box(_cloth, seat + turned * new Vector3(0, .95f, -.3f), new Vector3(.58f, .7f, .12f), .05f, turned * Quaternion.Euler(-8, 0, 0));
            Obstacle("Cadeira", seat, new Vector3(.65f, 1.2f, .65f), turned);

            _kit.Prism(_cloth, P(-.1f, .014f, -1.3f), 1.75f, 1.73f, .028f, 16); _kit.Ring(_sheet, P(-.1f, .03f, -1.3f), 1.45f, 32, .07f, 1f);
            // Shelf of finished and unfinished games, low because the camera looks over it.
            Box(_wood, P(3.45f, .45f, -1.6f), new Vector3(.7f, .9f, 2.3f), .04f); Obstacle("Estante", P(3.45f, 0, -1.6f), new Vector3(.75f, 1.1f, 2.35f));
            for (int i = 0; i < 9; i++) Box(i % 4 == 0 ? _cloth : i % 4 == 1 ? m.Trim : i % 4 == 2 ? m.CyanDim : _sheet, P(3.42f, 1.07f, -2.6f + i * .15f), new Vector3(.36f, .34f + i % 3 * .05f, .1f), .015f, Quaternion.Euler(i == 8 ? 16 : 0, 0, 0));
            Box(m.Rack, P(3.42f, .99f, -.85f), new Vector3(.42f, .16f, .5f), .03f); Box(m.Cyan, P(3.42f, 1.08f, -.72f), new Vector3(.06f, .02f, .06f), .005f);
            Box(m.Blade, P(-3.2f, .3f, -2.9f), new Vector3(.95f, .6f, .75f), .05f, Quaternion.Euler(0, 14, 0)); Box(_sheet, P(-3.2f, .63f, -2.9f), new Vector3(.6f, .06f, .5f), .02f, Quaternion.Euler(0, 30, 0)); Obstacle("Caixa de mudança", P(-3.2f, 0, -2.9f), new Vector3(1f, .7f, .8f), Quaternion.Euler(0, 14, 0));

            ServerCoreKit.PointLight(root, "Luz do quarto", P(-1.1f, 3f, 1.1f), new Color(1f, .62f, .62f), 26f, 8f); ServerCoreKit.PointLight(root, "Luz do monitor", P(1.6f, 1.6f, 2.1f), new Color(.4f, .9f, 1f), 7f, 3.6f);
        });
    }

    /// <summary>One of November's paintings in a frame. The image is used as it is: no edit, no new import setting.</summary>
    private static void Painting(Transform parent, string file, Vector3 centre, float width)
    {
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(PaintedFolder + file + "-hd.png"); if (!texture) throw new InvalidOperationException("Painting is missing: " + file);
        float height = width * texture.height / texture.width; const float rim = .09f;
        Box(_wood, centre, new Vector3(width + rim * 2, height + rim * 2, .08f), .025f); Box(_sheet, centre + Vector3.back * .035f, new Vector3(width + .06f, height + .06f, .03f), .01f);
        string path = Art + "/Pintura - " + file + ".mat"; var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material) { material = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(material, path); }
        material.SetTexture("_BaseMap", texture); material.SetColor("_BaseColor", Color.white * 1.3f); EditorUtility.SetDirty(material);
        float x = width * .5f, y = height * .5f;
        var mesh = new Mesh { name = "Pintura " + file, vertices = new[] { new Vector3(-x, -y, 0), new Vector3(-x, y, 0), new Vector3(x, y, 0), new Vector3(x, -y, 0) }, uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var picture = Child(parent, file); picture.gameObject.layer = 2; picture.position = centre + Vector3.back * .056f; picture.gameObject.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh);
        var renderer = picture.gameObject.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material; renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    // ---------------------------------------------------------------- training
    private static void BuildTraining(Transform room, Transform stations, GameObject dummy)
    {
        Vector3 o = Flat(Training.center); Vector3 P(float x, float y, float z) => o + new Vector3(x, y, z); var target = P(-.6f, 0, -.7f); var console = P(3.5f, 0, 1.8f);
        var station = Child(stations, "Treino"); station.position = o; Child(station, "Interaction point").position = P(3.5f, .06f, .55f);
        Area(room, "Treino", 4103, root =>
        {
            var m = _m;
            AreaFloor(Training, 5, 4, border => border ? _mat : _matLight, _m.CyanDim); LooseBlocks(Training);
            FixedBridge(TrainingBridge, false, new Vector3(TrainingBridge.center.x, 0, Workshop.yMin + .35f), _warm);
            _kit.Ring(_rope, target + Vector3.up * .012f, 2.35f, 40, .09f, 1f); _kit.Ring(_rope, target + Vector3.up * .012f, 1.2f, 28, .05f, .5f);

            // A boxing ring: ropes stand exactly where the invisible rail stops the player.
            const float x0 = 4.72f, z0 = 4.22f; var posts = new[] { (-x0, -z0), (x0, -z0), (-x0, z0), (x0, z0), (-2.9f, z0), (.9f, z0) };
            foreach (var (x, z) in posts)
            { Box(m.Rack, P(x, .8f, z), new Vector3(.3f, 1.6f, .3f), .05f); Box(m.Trim, P(x, 1.63f, z), new Vector3(.38f, .1f, .38f), .02f); Box(_warm, P(x, 1.72f, z), new Vector3(.2f, .08f, .2f), .02f); }
            void Rope(float xa, float za, float xb, float zb, params float[] heights)
            { foreach (float y in heights) { Vector3 a = P(xa, y, za), b = P(xb, y, zb), sag = Vector3.down * .07f; _kit.Tube(_rope, .045f, a, Vector3.Lerp(a, b, .33f) + sag, Vector3.Lerp(a, b, .66f) + sag, b); } }
            Rope(-x0, -z0, -x0, z0, .5f, .95f, 1.4f); Rope(x0, -z0, x0, z0, .5f, .95f, 1.4f); Rope(-x0, z0, -2.9f, z0, .5f, .95f, 1.4f); Rope(.9f, z0, x0, z0, .5f, .95f, 1.4f);
            Rope(-x0, -z0, x0, -z0, .5f); // low in front, or it would cross the fight

            // Switch of the strip, at its side, wired to it.
            Box(m.Rack, console + Vector3.up * .45f, new Vector3(1f, .9f, .6f), .07f); Box(m.Trim, console + new Vector3(0, .95f, -.02f), new Vector3(1.1f, .1f, .72f), .03f, Quaternion.Euler(-12, 0, 0));
            _kit.Prism(m.Blade, console + new Vector3(0, 1.04f, -.04f), .27f, .25f, .1f, 12); Box(m.Blade, console + new Vector3(0, 1.45f, .24f), new Vector3(1f, .7f, .1f), .03f);
            _kit.Tube(m.Cable, .07f, console + new Vector3(-.4f, .1f, -.1f), console + new Vector3(-1.1f, .06f, .2f), P(2.9f, .06f, -.7f), P(1.95f, .06f, -.7f));
            Obstacle("Botão da faixa", console, new Vector3(1.1f, 1.7f, .75f));
            Bench(P(3.55f, 0, -3.2f), 90);

            var strip = _kit.ElectricStrip(station, target, 90, 5f, 0f); var power = new SerializedObject(strip);
            power.FindProperty("_powered").boolValue = false; power.FindProperty("_hurtsPlayer").boolValue = false; power.ApplyModifiedPropertiesWithoutUndo();
            ServerCoreKit.PointLight(root, "Luz do ringue", P(-.3f, 4.6f, -.6f), new Color(1f, .93f, .86f), 34f, 7.4f);
        });
        // Two looks of the same switch; the logic shows one or the other.
        foreach (bool on in new[] { false, true })
        {
            var look = Prop(on ? "Botão ligado" : "Botão desligado", station, console - o, Quaternion.identity, () =>
            {
                var light = on ? _amber : _m.CyanDim; _kit.Prism(light, new Vector3(0, on ? 1.09f : 1.13f, -.04f), .2f, .15f, on ? .06f : .14f, 12); Box(light, new Vector3(0, 1.45f, .18f), new Vector3(.86f, .56f, .02f), .008f);
                // A lightning bolt says what the button does.
                var ink = on ? _m.CoreInner : _m.Cyan; Box(ink, new Vector3(.01f, 1.57f, .16f), new Vector3(.09f, .3f, .02f), .005f, Quaternion.Euler(0, 0, -36)); Box(ink, new Vector3(0, 1.45f, .16f), new Vector3(.32f, .08f, .02f), .005f); Box(ink, new Vector3(-.01f, 1.33f, .16f), new Vector3(.09f, .3f, .02f), .005f, Quaternion.Euler(0, 0, -36));
            });
            look.gameObject.SetActive(!on);
        }
        // The old dummy as it is (Actor, health, capsule off the Ground layer); only what is seen changes.
        dummy.name = "Boneco"; dummy.transform.SetParent(station, false); dummy.transform.position = target;
        foreach (var renderer in dummy.GetComponentsInChildren<MeshRenderer>(true)) Object.DestroyImmediate(renderer);
        Prop("Corpo do boneco", dummy.transform, Vector3.zero, Quaternion.identity, () =>
        {
            var m = _m; _kit.Prism(m.Rack, new Vector3(0, .1f, 0), .48f, .4f, .2f, 10); _kit.Prism(m.Trim, new Vector3(0, .22f, 0), .3f, .24f, .08f, 10);
            for (int i = 0; i < 4; i++) _kit.Prism(m.Trim, new Vector3(0, .34f + i * .12f, 0), .15f, .15f, .06f, 8); _kit.Prism(m.Blade, new Vector3(0, .5f, 0), .09f, .09f, .5f, 8);
            _kit.Batch(_seat).Loft(new Vector3(0, 1.2f, 0), Quaternion.identity, 10, (-.42f, .3f), (-.3f, .38f), (.22f, .43f), (.38f, .3f)); foreach (float y in new[] { 1f, 1.36f }) _kit.Prism(m.Rack, new Vector3(0, y, 0), .425f, .435f, .07f, 10);
            foreach (float side in new[] { -1f, 1f }) { Box(m.Blade, new Vector3(side * .5f, 1.3f, -.06f), new Vector3(.24f, .22f, .24f), .06f); Box(_seat, new Vector3(side * .56f, 1.22f, -.26f), new Vector3(.22f, .22f, .34f), .06f, Quaternion.Euler(18, 0, 0)); }
            Box(_seat, new Vector3(0, 1.86f, 0), new Vector3(.46f, .44f, .44f), .1f); Box(m.Rack, new Vector3(0, 1.88f, -.2f), new Vector3(.38f, .16f, .08f), .03f); foreach (float side in new[] { -1f, 1f }) Box(m.Cyan, new Vector3(side * .09f, 1.88f, -.245f), new Vector3(.09f, .07f, .02f), .008f);
            foreach (float turn in new[] { 45f, -45f }) Box(_warm, new Vector3(0, 1.18f, -.42f), new Vector3(.26f, .05f, .04f), .01f, Quaternion.Euler(0, 0, turn));
        }).gameObject.layer = 0;
    }

    /// <summary>The training target of the old Nexus, copied into <paramref name="scene"/>. The old scene is closed untouched.</summary>
    private static GameObject CopyDummy(Scene scene)
    {
        Scene old = EditorSceneManager.OpenScene(TrainingSource, OpenSceneMode.Additive);
        var source = old.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<TrainingDummy>(true)).Single(); SceneManager.SetActiveScene(scene);
        var copy = Object.Instantiate(source.gameObject); copy.transform.localScale = Vector3.one * .95f; if (copy.scene != scene) SceneManager.MoveGameObjectToScene(copy, scene);
        EditorSceneManager.CloseScene(old, true); return copy;
    }

    // ---------------------------------------------------------------- plaza stations, terminal, areas
    /// <summary>Archive of the last run: a reading desk before three slabs of record. Off the axis from the arrival to the portal.</summary>
    private static void BuildArchive(Transform room, Transform stations)
    {
        Vector3 at = ArchiveAt; var m = _m;
        Area(room, "Arquivo", 4104, root =>
        {
            Box(m.Slab, at + new Vector3(0, .07f, .1f), new Vector3(3.3f, .14f, 1.5f), .04f); Box(_warm, at + new Vector3(0, .1f, -.66f), new Vector3(2.9f, .04f, .03f), .01f);
            foreach (var (x, height, yaw) in new[] { (-1.08f, 1.95f, -16f), (0f, 2.55f, 0f), (1.08f, 1.95f, 16f) })
            {
                var turn = Quaternion.Euler(0, yaw, 0); var foot = at + new Vector3(x, .1f, x == 0 ? .45f : .3f); Box(m.Rack, foot + Vector3.up * height * .5f, new Vector3(.98f, height, .3f), .06f, turn); Box(m.Trim, foot + Vector3.up * height, new Vector3(1.04f, .09f, .38f), .02f, turn);
                Box(m.Slab, foot + turn * new Vector3(0, height * .56f, -.155f), new Vector3(.8f, height * .72f, .02f), .008f, turn);
                // Lines of record of uneven length, like a run written down.
                for (int i = 0; i * .19f < height * .62f; i++) { float length = .22f + (i * 7 + (x == 0 ? 3 : 1)) % 5 * .1f; Box(i % 4 == 1 ? m.Cyan : _warm, foot + turn * new Vector3(-.33f + length * .5f, height * .86f - i * .19f, -.17f), new Vector3(length, .055f, .02f), .008f, turn); }
            }
            Box(m.Blade, at + new Vector3(0, .5f, -.3f), new Vector3(.5f, .8f, .34f), .05f); Box(m.Trim, at + new Vector3(0, .96f, -.36f), new Vector3(1.05f, .08f, .6f), .03f, Quaternion.Euler(-20, 0, 0)); Box(_warm, at + new Vector3(0, 1.01f, -.375f), new Vector3(.86f, .03f, .42f), .01f, Quaternion.Euler(-20, 0, 0));
            ServerCoreKit.PointLight(root, "Luz do arquivo", at + new Vector3(0, 2f, -1.3f), new Color(1f, .94f, .86f), 6f, 4f);
        });
        Obstacle("Arquivo", at + Vector3.forward * .05f, new Vector3(3.3f, 2.6f, 1.6f));
        var station = Child(stations, "Arquivo"); station.position = at; Child(station, "Interaction point").localPosition = new Vector3(0, .06f, -1.6f);
        var portal = Child(stations, "Portal"); portal.position = PortalPoint; Child(portal, "Interaction point").localPosition = new Vector3(0, .06f, -1.8f);
    }

    /// <summary>Terminal of the dock: its body is the console, its owner the plate where the Desconhecido arrives.</summary>
    private static void BuildTerminal(Transform stations, NexusDock dock, Transform player)
    {
        var root = Child(stations, "Terminal de Melhorias"); root.position = TerminalAt; Child(root, "Interaction point").localPosition = Vector3.up * .06f;
        root.gameObject.AddComponent<NexusUpgradeTerminal>().ConfigureScene(player, dock.transform.Find("Lugar do Desconhecido"), dock.transform.Find("Projeção do terminal/Terminal ligado").gameObject);
    }

    private static void BuildRooms()
    {
        var root = new GameObject("Áreas").transform;
        void Room(string name, string title, string subtitle, Rect floor, Color accent)
        { var area = Child(root, name); area.position = Flat(floor.center); area.gameObject.AddComponent<NexusRoom>().Configure(title, subtitle, floor.size, accent); }
        Room("Praça", "Praça da Reconexão", "onde toda tentativa recomeça", Plaza, new Color(.55f, .8f, 1f));
        Room("Travessia", "Travessia", "a única saída", new Rect(Crossing.xMin, Plaza.yMax, Crossing.width, Crossing.yMax - Plaza.yMax), new Color(.3f, .95f, 1f));
        Room("Oficina", "Oficina da Ico", "armas, artefatos e opiniões demais", Workshop, new Color(1f, .7f, .3f));
        Room("Quarto", "Quarto do Dante", "a mesa onde tudo começou", Bedroom, new Color(1f, .45f, .7f));
        Room("Treino", "Treino", "experimentar o kit", Training, new Color(.95f, .92f, .86f));
        Room("Doca", "Laboratório do Desconhecido", "um NPC que você nunca terminou", Docks[0].Floor, new Color(.6f, .55f, 1f));
    }
}
