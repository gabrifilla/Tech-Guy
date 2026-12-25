using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>
/// Creates what the noir needs on disk: materials, pieces, volume and the <see cref="NoirStyle"/> that joins them. Materials
/// and volume that already exist are kept as they were tuned; the meshes are always rebuilt in place, with the same GUID.
/// </summary>
public static class NoirArtBuilder
{
    private const string Root = "Assets/_Project/Art/Noir", Materials = Root + "/Materials", Resource = Root + "/Resources/" + NoirStyle.ResourcePath + ".asset";

    [MenuItem("Tech Guy/Noir/Gerar arte")]
    public static void Generate() { EnsureAssets(); Debug.Log("Noir art ready at " + Root); }

    /// <summary>First step of a scene builder: after it, NoirStyle.Load() works.</summary>
    public static NoirStyle EnsureAssets()
    {
        Folder(Materials); Folder(Path.GetDirectoryName(Resource).Replace('\\', '/'));
        var style = AssetDatabase.LoadAssetAtPath<NoirStyle>(Resource);
        if (!style) { style = ScriptableObject.CreateInstance<NoirStyle>(); AssetDatabase.CreateAsset(style, Resource); }

        var m = style.materials;
        m.floor = Make("Piso molhado", "Floor");
        m.wall = Make("Parede", "World", x => { x.SetFloat("_Dark", .012f); x.SetFloat("_Lit", .045f); });
        m.iron = Make("Ferro", "World", x => { x.SetFloat("_Dark", .03f); x.SetFloat("_Lit", .2f); });
        m.edge = Make("Contorno", "World", x => { x.SetFloat("_Dark", .62f); x.SetFloat("_Lit", .92f); x.SetFloat("_BlackoutTone", .42f); });
        m.white = Make("Branco", "World", x => { x.SetFloat("_Dark", 1f); x.SetFloat("_Lit", 1f); x.SetFloat("_BlackoutTone", 1f); });
        m.bulb = Make("Lâmpada", "World", x => { x.SetFloat("_Dark", 1f); x.SetFloat("_Lit", 1f); x.SetFloat("_BlackoutTone", 1f); });
        m.window = Make("Janela", "Blinds");
        m.windowLight = Make("Luz da persiana", "Blinds", x =>
        {
            x.SetFloat("_Floor", 1f); x.SetFloat("_Src", (float)BlendMode.SrcAlpha); x.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
            x.SetFloat("_ZWrite", 0f); x.renderQueue = (int)RenderQueue.Geometry + 30;
        });
        m.rain = Make("Chuva", "Rain");
        m.pool = Make("Poça de luz", "Pool");
        m.cone = Make("Cone de luz", "Glow");
        m.flash = Make("Clarão", "Glow", x => { x.SetFloat("_Shape", 1f); x.SetFloat("_Strength", .85f); });
        m.chance = Make("Oportunidade", "Chance");
        m.coat = Make("Pano preto", "Figure");
        m.pale = Make("Pele e papel", "Figure", x => { x.SetFloat("_Dark", .5f); x.SetFloat("_Lit", .95f); x.SetFloat("_OutlineWidth", .012f); });
        m.drop = Make("Tinta", "Ink", x => { x.SetFloat("_Spikes", 0f); x.SetFloat("_Rim", .26f); });
        m.stain = Make("Mancha de tinta", "Ink", x => { x.SetFloat("_Spikes", .16f); x.SetFloat("_Rim", .13f); });
        m.hazard = Make("Perigo de cenário", "Hazard");
        m.arc = m.white;
        m.warning = Make("Aviso", "Warning");
        m.warningFill = Make("Aviso (preenchimento)", "Warning", x =>
        {
            x.SetFloat("_Lift", .05f); x.SetFloat("_Src", (float)BlendMode.SrcAlpha); x.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha); x.SetFloat("_ZWrite", 0f); x.renderQueue = (int)RenderQueue.Transparent;
        });

        BuildMeshes(style.meshes); NoirStreetBuilder.Fill(style);
        style.atmosphere = Atmosphere();
        EditorUtility.SetDirty(style); AssetDatabase.SaveAssets();
        return style;
    }

    /// <summary>
    /// Moves every mesh built by code under <paramref name="root"/> into one asset, so the scene file stays small. Rebuilding
    /// replaces the meshes of the same asset.
    /// </summary>
    public static void SaveMeshes(GameObject root, string assetPath)
    {
        var found = new List<Mesh>();
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            if (filter.sharedMesh && !EditorUtility.IsPersistent(filter.sharedMesh) && !found.Contains(filter.sharedMesh)) found.Add(filter.sharedMesh);
        if (found.Count == 0) return;
        var holder = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (holder)
        {
            foreach (var old in AssetDatabase.LoadAllAssetsAtPath(assetPath)) if (old is Mesh && old != holder) Object.DestroyImmediate(old, true);
        }
        else { Folder(Path.GetDirectoryName(assetPath).Replace('\\', '/')); holder = new Mesh { name = Path.GetFileNameWithoutExtension(assetPath) }; AssetDatabase.CreateAsset(holder, assetPath); }
        foreach (var mesh in found) AssetDatabase.AddObjectToAsset(mesh, holder);
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ materials and volume

    private static Material Make(string name, string shader, Action<Material> tune = null)
    {
        string path = Materials + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path); if (material) return material;
        var source = Shader.Find("Tech Guy/Noir/" + shader); if (!source) throw new InvalidOperationException("Noir shader not found: " + shader);
        material = new Material(source); tune?.Invoke(material); AssetDatabase.CreateAsset(material, path); return material;
    }

    private static GameObject Atmosphere()
    {
        string prefabPath = Root + "/Atmosfera noir.prefab", profilePath = Root + "/Atmosfera noir.asset";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath); if (prefab) return prefab;
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (!profile)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, profilePath);
            // No colour grading here: it would also change Dante. Black and white is born in the materials.
            var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(.3f); bloom.threshold.Override(1.05f); bloom.scatter.Override(.55f);
            var vignette = profile.Add<Vignette>(true); vignette.color.Override(Color.black); vignette.intensity.Override(.32f); vignette.smoothness.Override(.5f);
            var grain = profile.Add<FilmGrain>(true); grain.type.Override(FilmGrainLookup.Medium1); grain.intensity.Override(.22f); grain.response.Override(.7f);
            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
        }
        var volume = new GameObject("Atmosfera noir").AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 1f; volume.sharedProfile = profile;
        prefab = PrefabUtility.SaveAsPrefabAsset(volume.gameObject, prefabPath); Object.DestroyImmediate(volume.gameObject); return prefab;
    }

    // ------------------------------------------------------------------ pieces

    private static void BuildMeshes(NoirStyle.MeshSet g)
    {
        string path = Root + "/Malhas noir.asset";
        var stored = new Dictionary<string, Mesh>(); Mesh holder = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!holder) { holder = new Mesh { name = "Malhas noir" }; AssetDatabase.CreateAsset(holder, path); }
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path)) if (asset is Mesh mesh) stored[mesh.name] = mesh;

        Mesh Store(Mesh made)
        {
            if (stored.TryGetValue(made.name, out var kept)) { EditorUtility.CopySerialized(made, kept); Object.DestroyImmediate(made); EditorUtility.SetDirty(kept); return kept; }
            AssetDatabase.AddObjectToAsset(made, holder); return made;
        }
        Mesh Solid(string name, Action<ServerCoreGeometry> draw) { var geometry = new ServerCoreGeometry(); draw(geometry); return Store(geometry.ToMesh(name)); }
        Quaternion none = Quaternion.identity, flat = Quaternion.Euler(90f, 0f, 0f);

        g.square = Store(new Mesh
        {
            name = "Quadrado", vertices = new[] { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) },
            normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }, uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, triangles = new[] { 0, 1, 2, 0, 2, 3 }
        });
        g.cone = Store(Cone());

        // Street lamp, in metres; the head pivots on the bulb, 3.7 m above the floor.
        g.post = Solid("Poste", x =>
        {
            x.Loft(Vector3.zero, none, 8, (0f, .2f), (.14f, .19f)); x.Loft(Vector3.zero, none, 8, (.14f, .13f), (.6f, .08f));
            x.Loft(Vector3.zero, none, 8, (.6f, .05f), (3.35f, .04f)); x.Loft(Vector3.zero, none, 8, (3.3f, .1f), (3.38f, .1f));
        });
        g.lampHead = Solid("Lanterna", x =>
        {
            x.Loft(Vector3.zero, none, 8, (.24f, .42f), (.29f, .4f)); x.Loft(Vector3.zero, none, 8, (.29f, .3f), (.52f, .05f)); x.Loft(Vector3.zero, none, 6, (.52f, .05f), (.64f, .015f));
            for (int i = 0; i < 4; i++) { var turn = Quaternion.Euler(0f, 45f + i * 90f, 0f); x.Block(turn * new Vector3(0f, -.03f, .22f), new Vector3(.025f, .56f, .025f), turn); }
        });
        g.lampBulb = Solid("Vidro da lanterna", x => x.Loft(Vector3.zero, none, 8, (-.3f, .13f), (.24f, .24f)));
        g.lampBroken = Solid("Lanterna quebrada", x =>
        {
            var tilt = Quaternion.Euler(24f, 30f, 38f); var at = new Vector3(.12f, -.06f, 0f);
            x.Loft(at, tilt, 8, (.24f, .42f), (.29f, .4f)); x.Loft(at, tilt, 8, (.29f, .3f), (.52f, .05f));
            for (int i = 0; i < 6; i++) { var turn = Quaternion.Euler(0f, i * 60f, 14f + i % 3 * 9f); x.Loft(turn * new Vector3(0f, -.3f, .13f), turn, 3, (0f, .06f), (.16f + i % 2 * .12f, .006f)); }
        });

        // Clothes: one unit across, sized by NoirBody from the skeleton. +z is the front.
        g.hat = Solid("Chapéu", x =>
        {
            x.Loft(Vector3.zero, none, 14, (0f, .98f), (.1f, 1f)); x.Loft(Vector3.zero, none, 14, (.1f, .58f), (.85f, .5f)); x.Loft(Vector3.zero, none, 14, (.85f, .5f), (1f, .32f));
        });
        g.hatBand = Solid("Fita do chapéu", x => x.Loft(Vector3.zero, none, 14, (.1f, .615f), (.34f, .59f)));
        g.skirt = Solid("Sobretudo", x => { x.Loft(Vector3.zero, none, 12, (0f, 1f), (.45f, .82f)); x.Loft(Vector3.zero, none, 12, (.45f, .82f), (1f, .7f)); });
        g.collar = Solid("Gola", x => x.Loft(Vector3.zero, none, 8, (-.2f, .62f), (.85f, .98f)));
        g.shirt = Solid("Camisa", x => x.Loft(Vector3.zero, flat * Quaternion.Euler(0f, 0f, 0f), 3, (-.12f, .8f), (.12f, .8f)));
        g.gun = Solid("Pistola", x =>
        {
            x.Block(new Vector3(0f, .1f, .38f), new Vector3(.14f, .16f, .85f), none); x.Block(new Vector3(0f, -.1f, .02f), new Vector3(.12f, .34f, .18f), Quaternion.Euler(14f, 0f, 0f));
        });
        g.eyes = Solid("Olhos", x => { for (int s = -1; s <= 1; s += 2) x.Loft(new Vector3(s * .42f, 0f, 0f), none, 8, (-.26f, .1f), (-.14f, .23f), (.14f, .23f), (.26f, .1f)); });

        // Rat one unit long, nose at +z.
        g.ratBody = Solid("Rato", x =>
        {
            x.Loft(new Vector3(0f, .17f, 0f), flat, 10, (-.42f, .06f), (-.3f, .145f), (-.12f, .17f), (.1f, .14f), (.2f, .1f));
            x.Loft(new Vector3(0f, .2f, 0f), flat, 8, (.16f, .105f), (.27f, .1f), (.5f, .025f));
            for (int s = -1; s <= 1; s += 2)
            {
                x.Loft(new Vector3(s * .085f, .31f, .22f), Quaternion.Euler(75f, 0f, 0f), 8, (-.012f, .065f), (.012f, .065f));
                x.Block(new Vector3(s * .1f, .05f, .12f), new Vector3(.05f, .1f, .08f), none); x.Block(new Vector3(s * .12f, .05f, -.24f), new Vector3(.06f, .1f, .13f), none);
            }
        });
        g.ratTail = Solid("Rabo do rato", x =>
        {
            var curve = new List<Vector3>(); for (int i = 0; i <= 9; i++) { float t = i / 9f; curve.Add(new Vector3(Mathf.Sin(t * 5f) * .07f * t, .15f - .11f * t + .05f * t * t, -.4f - t * .5f)); }
            x.Tube(curve, .017f, 5);
        });
        Silhouettes(g, Solid);
        Street(g, Solid);
        EditorUtility.SetDirty(holder);
    }

    // What tells one enemy from another. Hats: brim of radius 1, crown up to 1. Weapons point at +z from the hand.
    private static void Silhouettes(NoirStyle.MeshSet g, Func<string, Action<ServerCoreGeometry>, Mesh> solid)
    {
        Quaternion none = Quaternion.identity, flat = Quaternion.Euler(90f, 0f, 0f); Vector3 o = Vector3.zero;
        g.shoulders = solid("Ombros", x => x.Loft(o, none, 12, (-1.6f, .72f), (-.2f, 1f), (.45f, .92f), (.95f, .45f)));
        g.dot = solid("Ponto de luz", x => x.Loft(o, none, 8, (-1f, .15f), (-.6f, .8f), (0f, 1f), (.6f, .8f), (1f, .15f)));
        g.bowler = solid("Chapéu-coco", x => { x.Loft(o, none, 14, (0f, 1f), (.1f, 1f)); x.Loft(o, none, 14, (.1f, .72f), (.55f, .72f), (.85f, .52f), (1f, .2f)); });
        g.bowlerBand = solid("Fita do chapéu-coco", x => x.Loft(o, none, 14, (.1f, .755f), (.32f, .755f)));
        g.beanie = solid("Gorro", x => x.Loft(o, none, 12, (-.5f, 1f), (.1f, 1f), (.55f, .78f), (.8f, .35f)));
        g.beanieBand = solid("Barra do gorro", x => x.Loft(o, none, 12, (-.55f, 1.07f), (-.22f, 1.07f)));
        g.cap = solid("Boné", x =>
        {
            x.Loft(o, none, 12, (0f, .95f), (.35f, 1.12f), (.7f, .8f), (.8f, .2f)); // flat crown, wider than the head
            x.Block(new Vector3(0f, .08f, 1.05f), new Vector3(1.25f, .1f, .8f), Quaternion.Euler(9f, 0f, 0f));
        });
        g.topHat = solid("Cartola", x => { x.Loft(o, none, 14, (0f, 1f), (.05f, 1f)); x.Loft(o, none, 14, (.05f, .62f), (1f, .74f)); });
        g.topHatBand = solid("Fita da cartola", x => x.Loft(o, none, 14, (.05f, .66f), (.22f, .67f)));
        g.scarf = solid("Cachecol", x =>
        {
            x.Loft(o, none, 10, (-.22f, .62f), (.12f, .6f));
            for (int s = -1; s <= 1; s += 2) x.Block(new Vector3(s * .14f, -.12f - .06f * s, -1.05f), new Vector3(.26f, .05f, 1.1f), Quaternion.Euler(-14f - s * 6f, s * 7f, s * 12f));
        });
        g.cigar = solid("Charuto", x => x.Loft(o, flat, 6, (0f, .12f), (.95f, .16f)));
        g.rifle = solid("Rifle", x =>
        {
            x.Loft(new Vector3(0f, .05f, 0f), flat, 6, (.1f, .022f), (1.05f, .018f)); x.Block(new Vector3(0f, .03f, .18f), new Vector3(.055f, .08f, .5f), none);
            x.Block(new Vector3(0f, -.04f, -.22f), new Vector3(.05f, .13f, .36f), Quaternion.Euler(-12f, 0f, 0f)); x.Loft(new Vector3(0f, .13f, 0f), flat, 6, (.0f, .03f), (.28f, .036f));
        });
        g.drumGun = solid("Metralhadora de tambor", x =>
        {
            x.Block(new Vector3(0f, .06f, .2f), new Vector3(.12f, .16f, .7f), none); x.Loft(new Vector3(0f, .08f, 0f), flat, 8, (.5f, .05f), (1.1f, .05f));
            x.Loft(new Vector3(0f, -.14f, .3f), Quaternion.Euler(90f, 0f, 0f), 12, (-.09f, .24f), (.09f, .24f)); x.Block(new Vector3(0f, -.04f, -.35f), new Vector3(.09f, .2f, .42f), Quaternion.Euler(-10f, 0f, 0f));
        });
        // Grip at the origin; canopy of radius 1.
        g.umbrella = solid("Guarda-chuva", x => { x.Loft(o, none, 6, (-.1f, .025f), (1.4f, .025f)); x.Loft(o, none, 12, (.95f, 1f), (1.0f, .98f), (1.2f, .72f), (1.34f, .36f), (1.4f, .04f)); });
        g.umbrellaRibs = solid("Varetas do guarda-chuva", x =>
        {
            for (int i = 0; i < 8; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 45f + 15f, 0f) * Vector3.forward;
                x.Tube(new List<Vector3> { way * 1.02f + Vector3.up * .97f, way * .74f + Vector3.up * 1.215f, way * .37f + Vector3.up * 1.36f, Vector3.up * 1.43f }, .016f, 4);
            }
        });
        g.bomb = solid("Bomba", x => { x.Loft(o, none, 14, (-1f, .2f), (-.7f, .71f), (-.25f, .97f), (.25f, .97f), (.7f, .71f), (1f, .25f)); x.Loft(o, none, 8, (.95f, .3f), (1.2f, .3f)); });
        g.fuse = solid("Pavio", x => x.Tube(new List<Vector3> { new Vector3(0f, 1.15f, 0f), new Vector3(.03f, 1.42f, 0f), new Vector3(.15f, 1.64f, 0f), new Vector3(.32f, 1.78f, 0f) }, .06f, 5));
        // One unit long and one across: the hand holds it at 30% of the length.
        g.pole = solid("Vara", x => { x.Loft(o, flat, 8, (-.3f, .5f), (.7f, .42f)); for (int i = 0; i < 3; i++) x.Loft(o, flat, 8, (.08f + i * .22f, .75f), (.1f + i * .22f, .75f)); });
        g.hook = solid("Gancho", x =>
        {
            var curve = new List<Vector3>(); for (int i = 0; i <= 9; i++) { float a = i / 9f * 235f * Mathf.Deg2Rad; curve.Add(new Vector3(0f, -.34f + Mathf.Cos(a) * .34f, Mathf.Sin(a) * .34f)); }
            x.Tube(curve, .065f, 6); x.Loft(o, flat, 6, (0f, .07f), (.55f, .01f));
        });
    }

    // Tram: one unit wide and long, metres in height, front at +z. Sign: metres at the base, board of 2 x 1.5 units facing +z.
    private static void Street(NoirStyle.MeshSet g, Func<string, Action<ServerCoreGeometry>, Mesh> solid)
    {
        Quaternion none = Quaternion.identity; Vector3 o = Vector3.zero;
        g.rail = solid("Trilho", x => x.Block(new Vector3(0f, .025f, 0f), new Vector3(.07f, .05f, 1f), none));
        // Mouth on the wall, for a track 3 m wide; it stands out of the wall towards the room (-z).
        g.tunnel = solid("Boca do túnel", x => x.Block(new Vector3(0f, 1.6f, 0f), new Vector3(3.3f, 3.2f, .16f), none));
        g.tunnelEdge = solid("Contorno do túnel", x =>
        {
            for (int s = -1; s <= 1; s += 2) x.Block(new Vector3(s * 1.68f, 1.6f, -.04f), new Vector3(.12f, 3.2f, .2f), none);
            x.Block(new Vector3(0f, 3.22f, -.04f), new Vector3(3.48f, .12f, .2f), none);
            for (int i = -2; i <= 2; i++) x.Block(new Vector3(i * .6f, 3.5f, -.02f), new Vector3(.3f, .34f, .12f), none); // teeth over the arch: a mouth, not a door
        });
        g.tram = solid("Bonde", x =>
        {
            x.Block(new Vector3(0f, 1.3f, 0f), new Vector3(1f, 2.1f, .97f), none); x.Block(new Vector3(0f, 2.45f, 0f), new Vector3(.72f, .24f, .9f), none);
            x.Block(new Vector3(0f, .22f, 0f), new Vector3(.7f, .3f, .8f), none); x.Block(new Vector3(0f, .42f, .485f), new Vector3(1.02f, .3f, .03f), none);
        });
        g.tramEdge = solid("Frisos do bonde", x =>
        {
            for (int a = -1; a <= 1; a += 2)
            {
                x.Block(new Vector3(a * .5f, 2.35f, 0f), new Vector3(.025f, .07f, .98f), none); x.Block(new Vector3(0f, 2.35f, a * .486f), new Vector3(1.02f, .07f, .008f), none);
                x.Block(new Vector3(a * .5f, 1.05f, 0f), new Vector3(.022f, .05f, .98f), none);
                for (int b = -1; b <= 1; b += 2) x.Block(new Vector3(a * .5f, 1.3f, b * .486f), new Vector3(.025f, 2.1f, .008f), none);
            }
            for (int i = -2; i <= 2; i++) x.Block(new Vector3(i * .2f, .42f, .502f), new Vector3(.09f, .28f, .006f), Quaternion.Euler(0f, 0f, 28f)); // striped bumper
        });
        g.tramWindows = solid("Janelas do bonde", x =>
        {
            for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 6; i++) x.Block(new Vector3(s * .502f, 1.65f, -.4f + i * .16f), new Vector3(.01f, .8f, .115f), none);
            for (int s = -1; s <= 1; s += 2) x.Block(new Vector3(s * .22f, 1.72f, .487f), new Vector3(.36f, .75f, .006f), none);
        });
        g.signBase = solid("Base do letreiro", x => { x.Loft(o, none, 10, (0f, .42f), (.16f, .4f)); x.Loft(o, none, 10, (.16f, .24f), (.95f, .2f)); });
        g.signBaseEdge = solid("Listras da base", x => { for (int i = 0; i < 3; i++) x.Loft(o, none, 10, (.24f + i * .24f, .262f), (.36f + i * .24f, .255f)); });
        g.signPost = solid("Haste do letreiro", x => x.Loft(o, none, 8, (0f, .11f), (1f, .09f)));
        g.signBoard = solid("Placa do letreiro", x => x.Block(o, new Vector3(2f, 1.5f, .16f), none));
        g.signFrame = solid("Moldura do letreiro", x =>
        {
            for (int s = -1; s <= 1; s += 2) { x.Block(new Vector3(s, 0f, 0f), new Vector3(.05f, 1.55f, .2f), none); x.Block(new Vector3(0f, s * .75f, 0f), new Vector3(2.05f, .05f, .2f), none); }
        });
        g.signLetters = solid("Letras do letreiro", x =>
        {
            // BAR on both faces, five rows by three columns; read from the outside of each face.
            string[] rows = { "110010110", "101101101", "110111110", "101101101", "110101101" };
            for (int face = -1; face <= 1; face += 2)
                for (int row = 0; row < rows.Length; row++)
                    for (int i = 0; i < 9; i++)
                        if (rows[row][i] == '1') x.Block(new Vector3(-face * ((i + i / 3 * .6f) * .17f - .782f), .42f - row * .21f, face * .09f), new Vector3(.15f, .185f, .03f), none);
        });
    }

    /// <summary>Open cone of light: radius 1 at the floor, almost a point at height 1, smooth to the sides.</summary>
    private static Mesh Cone()
    {
        const int sides = 40; var points = new List<Vector3>(); var normals = new List<Vector3>(); var triangles = new List<int>();
        for (int ring = 0; ring <= 4; ring++)
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, y = ring / 4f, r = Mathf.Lerp(1f, .06f, y); var out_ = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                points.Add(out_ * r + Vector3.up * y); normals.Add((out_ + Vector3.up * .94f).normalized);
            }
        for (int ring = 0; ring < 4; ring++)
            for (int i = 0; i < sides; i++)
            {
                int a = ring * (sides + 1) + i, b = a + sides + 1;
                triangles.Add(a); triangles.Add(a + 1); triangles.Add(b); triangles.Add(a + 1); triangles.Add(b + 1); triangles.Add(b);
            }
        var mesh = new Mesh { name = "Cone de luz" }; mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds(); return mesh;
    }

    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/'); Folder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
