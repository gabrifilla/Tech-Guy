using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// What the street around the drawn noir rooms needs on disk: its materials and the parked car. Materials that exist keep their tuning;
/// the meshes are rebuilt in place. Leaves everything of the fixed rooms alone.
/// </summary>
public static class NoirStreetBuilder
{
    private const string Root = "Assets/_Project/Art/Noir", Meshes = Root + "/Malhas da rua.asset";

    [MenuItem("Tech Guy/Noir/Gerar arte da rua")]
    public static void Generate()
    {
        var style = AssetDatabase.LoadAssetAtPath<NoirStyle>(Root + "/Resources/" + NoirStyle.ResourcePath + ".asset"); if (!style) throw new InvalidOperationException("Noir art is missing. Run Tech Guy/Noir/Gerar arte.");
        Fill(style); EditorUtility.SetDirty(style); AssetDatabase.SaveAssetIfDirty(style); Debug.Log("Noir street art ready at " + Root);
    }

    public static void Fill(NoirStyle style)
    {
        var m = style.materials;
        m.outside = Make("Rua além do meio-fio", "Street", x => { });
        m.pavement = Make("Calçada da luta", "Floor", x => { x.SetFloat("_Tone", .225f); x.SetFloat("_Joint", .335f); });
        m.cobble = Make("Piso do beco", "Street", x => { x.SetFloat("_Kind", 1f); x.SetFloat("_Tone", .19f); x.SetFloat("_Joint", .27f); x.SetFloat("_Wet", .3f); });
        m.asphalt = Make("Asfalto da travessia", "Street", x => { x.SetFloat("_Kind", 2f); x.SetFloat("_Tone", .085f); x.SetFloat("_Wet", .22f); });
        m.tone = Make("Tons da rua", "Tone", x => { });
        m.greyEdge = Make("Contorno da cidade", "World", x => { x.SetFloat("_Dark", .5f); x.SetFloat("_Lit", .68f); x.SetFloat("_BlackoutTone", .42f); });
        m.shopLight = Make("Luz da vitrine", "Blinds", x =>
        {
            x.SetFloat("_Floor", 1f); x.SetFloat("_Slats", 0f); x.SetFloat("_LitShare", 1f); x.SetFloat("_Strength", .2f); x.SetFloat("_Src", (float)BlendMode.SrcAlpha); x.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
            x.SetFloat("_ZWrite", 0f); x.renderQueue = (int)RenderQueue.Geometry + 30;
        });
        FillBar(style); BuildCar(style.meshes); AssetDatabase.SaveAssets();
    }

    [MenuItem("Tech Guy/Noir/Gerar materiais do bar")]
    public static void GenerateBar()
    {
        var style = AssetDatabase.LoadAssetAtPath<NoirStyle>(Root + "/Resources/" + NoirStyle.ResourcePath + ".asset"); if (!style) throw new InvalidOperationException("Noir art is missing. Run Tech Guy/Noir/Gerar arte.");
        FillBar(style); EditorUtility.SetDirty(style); AssetDatabase.SaveAssetIfDirty(style); Debug.Log("Noir bar materials ready at " + Root);
    }

    private static void FillBar(NoirStyle style)
    {
        var m = style.materials; m.planks = Make("Tábuas do bar", "Planks", x => { }); m.houseLight = Make("Luz do bar", "House Light", x => { });
        m.dust = Make("Poeira", "House Light", x => { x.SetFloat("_Dust", 1f); x.SetFloat("_Tone", .5f); x.renderQueue = (int)RenderQueue.Transparent - 60; });
        m.cityRain = Make("Chuva da cidade", "City Rain", x => { var rain = m.rain; if (!rain) return; foreach (string p in new[] { "_Height", "_Length", "_Width", "_Slant", "_Opacity" }) x.SetFloat(p, rain.GetFloat(p)); });
    }

    private static Material Make(string name, string shader, Action<Material> tune)
    {
        string path = Root + "/Materials/" + name + ".mat"; var source = Shader.Find("Tech Guy/Noir/" + shader); if (!source) throw new InvalidOperationException("Noir shader not found: " + shader);
        var material = AssetDatabase.LoadAssetAtPath<Material>(path); if (material && material.shader == source) return material;
        var made = new Material(source); tune(made);
        if (!material) { AssetDatabase.CreateAsset(made, path); return made; }
        // The street was a plain floor before: same file, new recipe.
        made.name = material.name; EditorUtility.CopySerialized(made, material); UnityEngine.Object.DestroyImmediate(made); EditorUtility.SetDirty(material); return material;
    }

    // ------------------------------------------------------------------ car, in metres: 4.6 long, 1.8 wide, 1.55 high

    private sealed class Shell
    {
        public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>(); public readonly List<int> Triangles = new List<int>();
        public readonly List<Vector3> OutPoints = new List<Vector3>(), OutNormals = new List<Vector3>(); public readonly List<int> OutTriangles = new List<int>();

        /// <summary>Profile (along, up) at several widths, each a little smaller; closed at both ends. The outline is the same skin blown up and turned inside out.</summary>
        public void Sweep(Vector2[] profile, (float across, float scale)[] sections, float outline)
        {
            int n = profile.Length; var skin = new List<Vector3>(); float middle = 0f, low = float.MaxValue; foreach (var p in profile) { middle += p.x / n; low = Mathf.Min(low, p.y); }
            foreach (var (across, scale) in sections) foreach (var p in profile) skin.Add(new Vector3(across, low + (p.y - low) * (1f - (1f - scale) * .8f), middle + (p.x - middle) * scale));
            var faces = new List<int[]>();
            for (int i = 0; i + 1 < sections.Length; i++) for (int j = 0; j < n; j++) { int a = i * n + j, b = i * n + (j + 1) % n; faces.Add(new[] { a, b, b + n, a + n }); }
            var first = new int[n]; var last = new int[n]; for (int i = 0; i < n; i++) { first[i] = i; last[i] = (sections.Length - 1) * n + i; } faces.Add(first); faces.Add(last);
            Vector3 heart = Vector3.zero; foreach (var p in skin) heart += p / skin.Count; var pushed = new Vector3[skin.Count];
            foreach (var face in faces)
            {
                Vector3 normal = Vector3.zero, at = Vector3.zero; for (int i = 0; i < face.Length; i++) { normal += Vector3.Cross(skin[face[i]] - heart, skin[face[(i + 1) % face.Length]] - heart); at += skin[face[i]] / face.Length; }
                normal.Normalize(); if (Vector3.Dot(normal, at - heart) < 0f) { normal = -normal; Array.Reverse(face); }
                int start = Points.Count; foreach (int i in face) { Points.Add(skin[i]); Normals.Add(normal); pushed[i] += normal; } Fan(Triangles, skin, face, start, at, normal);
            }
            for (int i = 0; i < pushed.Length; i++) pushed[i] = skin[i] + pushed[i].normalized * outline;
            foreach (var face in faces)
            {
                Vector3 at = Vector3.zero, normal = Vector3.zero; for (int i = 0; i < face.Length; i++) { at += pushed[face[i]] / face.Length; normal += Vector3.Cross(pushed[face[i]] - heart, pushed[face[(i + 1) % face.Length]] - heart); }
                int start = OutPoints.Count; foreach (int i in face) { OutPoints.Add(pushed[i]); OutNormals.Add(Vector3.up); } Fan(OutTriangles, new List<Vector3>(pushed), face, start, at, -normal);
            }
        }

        // Ear by ear would be exact; every profile here is seen whole from its middle, so a fan from the lowest corner is enough once each triangle faces the right way.
        private static void Fan(List<int> into, List<Vector3> points, int[] face, int start, Vector3 middle, Vector3 normal)
        {
            for (int i = 1; i + 1 < face.Length; i++)
            {
                bool flip = Vector3.Dot(Vector3.Cross(points[face[i]] - points[face[0]], points[face[i + 1]] - points[face[0]]), normal) < 0f;
                into.Add(start); into.Add(start + (flip ? i + 1 : i)); into.Add(start + (flip ? i : i + 1));
            }
        }

        public static Mesh ToMesh(string name, List<Vector3> points, List<Vector3> normals, List<int> triangles)
        { var mesh = new Mesh { name = name }; mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetUVs(0, new Vector2[points.Count]); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds(); return mesh; }
    }

    private static void BuildCar(NoirStyle.MeshSet g)
    {
        var shell = new Shell(); Vector2 V(float x, float y) => new Vector2(x, y);
        shell.Sweep(new[] { V(-2.3f, .36f), V(-2.36f, .62f), V(-2.1f, .9f), V(-1.6f, 1.03f), V(-.8f, 1.06f), V(.75f, 1.06f), V(1.6f, 1.02f), V(2.05f, .92f), V(2.25f, .7f), V(2.28f, .36f) }, new[] { (-.66f, .95f), (-.55f, 1f), (.55f, 1f), (.66f, .95f) }, .035f);
        shell.Sweep(new[] { V(-1.75f, 1f), V(-1.35f, 1.4f), V(-.95f, 1.54f), V(-.1f, 1.55f), V(.25f, 1.46f), V(.72f, 1.02f) }, new[] { (-.6f, .88f), (-.5f, 1f), (.5f, 1f), (.6f, .88f) }, .035f);
        var trim = new NoirTones();
        foreach (float axle in new[] { -1.42f, 1.45f })
            for (int side = -1; side <= 1; side += 2)
            {
                var fender = new List<Vector2> { V(axle - .72f, .34f) }; for (int i = 0; i < 8; i++) { float a = Mathf.Lerp(.15f, Mathf.PI - .15f, i / 7f); fender.Add(V(axle - .66f * Mathf.Cos(a), .36f + .52f * Mathf.Sin(a))); } fender.Add(V(axle + .72f, .34f));
                shell.Sweep(fender.ToArray(), new[] { (side * .62f, 1f), (side * .84f, .96f), (side * .9f, .8f) }, .03f);
                var hub = new Vector3(side * .91f, .33f, axle); trim.Disc(hub, Vector3.forward, Vector3.up, .33f, .03f, NoirTones.Paint, 0f, 16); trim.Disc(hub + Vector3.right * side * .012f, Vector3.forward, Vector3.up, .19f, .6f, NoirTones.Paint, .09f, 14);
            }
        const float glass = .38f;
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * .64f, y = side * .622f; Vector3 P(float w, float up, float z) => new Vector3(w, up, z);
            trim.Quad(P(x, 1.12f, -1.3f), P(y, 1.4f, -1.03f), P(y, 1.44f, -.62f), P(x, 1.12f, -.62f), glass); trim.Quad(P(x, 1.12f, -.5f), P(y, 1.44f, -.5f), P(y, 1.4f, .05f), P(x, 1.12f, .36f), glass);
            trim.Disc(P(side * .62f, .8f, 2.33f), Vector3.right, Vector3.up, .15f, .3f, NoirTones.Paint, 0f, 14); trim.Disc(P(side * .62f, .8f, 2.335f), Vector3.right, Vector3.up, .165f, .66f, NoirTones.Paint, .135f, 14);
        }
        trim.Quad(new Vector3(-.46f, 1.1f, .72f), new Vector3(-.43f, 1.45f, .335f), new Vector3(.43f, 1.45f, .335f), new Vector3(.46f, 1.1f, .72f), glass); trim.Quad(new Vector3(-.4f, 1.1f, -1.7f), new Vector3(-.37f, 1.4f, -1.42f), new Vector3(.37f, 1.4f, -1.42f), new Vector3(.4f, 1.1f, -1.7f), .26f);
        trim.Bar(new Vector3(0f, 1.09f, .8f), new Vector3(0f, .97f, 2.05f), .045f, .5f); trim.Bar(new Vector3(-.85f, .46f, 2.36f), new Vector3(.85f, .46f, 2.36f), .1f, .82f); trim.Bar(new Vector3(-.8f, .46f, -2.42f), new Vector3(.8f, .46f, -2.42f), .1f, .82f);
        for (int i = -3; i <= 3; i++) trim.Bar(new Vector3(i * .07f, .55f, 2.33f), new Vector3(i * .07f, .86f, 2.2f), .025f, .6f);

        var stored = new Dictionary<string, Mesh>(); var holder = AssetDatabase.LoadAssetAtPath<Mesh>(Meshes); if (holder) foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(Meshes)) if (asset is Mesh mesh) stored[mesh.name] = mesh;
        Mesh Store(Mesh made)
        {
            if (stored.TryGetValue(made.name, out var kept)) { EditorUtility.CopySerialized(made, kept); UnityEngine.Object.DestroyImmediate(made); EditorUtility.SetDirty(kept); return kept; }
            if (!holder) { holder = new Mesh { name = "Malhas da rua" }; AssetDatabase.CreateAsset(holder, Meshes); }
            AssetDatabase.AddObjectToAsset(made, holder); return made;
        }
        g.car = Store(Shell.ToMesh("Carro", shell.Points, shell.Normals, shell.Triangles)); g.carOutline = Store(Shell.ToMesh("Contorno do carro", shell.OutPoints, shell.OutNormals, shell.OutTriangles)); g.carTrim = Store(trim.ToMesh("Vidros do carro"));
    }
}
