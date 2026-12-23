using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// Every flat effect, spark and rock of the Asura Form, in fixed pools drawn straight to the game camera. Everything is
/// below the transparent queue (3000) of the enemy warnings, and the shaders also open a hole over opaque warnings.
/// </summary>
public sealed class AsuraFormEffects : IDisposable
{
    private enum Kind { Glow, Ring, Cracks, Column, Halo }

    private struct Shape
    {
        public Kind Kind;
        public float Age, Life, Seed, Heat, Fade;
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector2 From, To;
        public Color Color;
        public Vector4 Data;
        public bool Billboard;
    }

    private struct Spark { public Vector3 Position, Velocity, Pull; public float Age, Life, Width, Length, Gravity, Attraction; public Color Color; }
    private struct Rock { public Vector3 Position, Velocity; public Quaternion Rotation; public Vector3 Spin; public float Size, Age, Life, Hover; }

    public const int MaximumShapes = 28, MaximumSparks = 260, MaximumRocks = 72;
    private const int GroundQueue = 2960, AirQueue = 2985;

    private static readonly int ColorId = Shader.PropertyToID("_Color"), ModeId = Shader.PropertyToID("_Mode"), DataId = Shader.PropertyToID("_Data"),
        LifeId = Shader.PropertyToID("_Life"), EmberId = Shader.PropertyToID("_Ember"), CoreId = Shader.PropertyToID("_Core");

    private readonly Material _ground, _air, _sparkMaterial, _rockMaterial;
    private readonly Mesh _quad, _sparkMesh, _rockMesh;
    private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
    private readonly Shape[] _shapes = new Shape[MaximumShapes];
    private readonly Spark[] _sparks = new Spark[MaximumSparks];
    private readonly Rock[] _rocks = new Rock[MaximumRocks];
    private readonly Vector3[] _vertices = new Vector3[MaximumSparks * 4];
    private readonly Color[] _colors = new Color[MaximumSparks * 4];
    private readonly Matrix4x4[] _matrices = new Matrix4x4[MaximumRocks];
    private readonly System.Random _random = new System.Random(7);
    private readonly AsuraFormLook _look;
    private int _shapeCount, _sparkCount, _rockCount;

    public AsuraFormEffects(AsuraFormLook look, Shader flat)
    {
        _look = look;
        _ground = Own(flat, GroundQueue); _air = Own(flat, AirQueue); _sparkMaterial = Own(flat, AirQueue + 3);
        _sparkMaterial.SetFloat(ModeId, 5f);
        _rockMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Asura Form rocks (owned)", enableInstancing = true, hideFlags = HideFlags.DontSave };
        _rockMaterial.SetColor("_BaseColor", new Color(.2f, .19f, .2f)); _rockMaterial.SetFloat("_Smoothness", .05f);
        _quad = new Mesh { name = "Asura Form quad", hideFlags = HideFlags.DontSave };
        _quad.vertices = new[] { new Vector3(-1, -1), new Vector3(1, -1), new Vector3(1, 1), new Vector3(-1, 1) };
        _quad.uv = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
        _quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        _quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        _sparkMesh = BuildSparkMesh(); _rockMesh = BuildRock();
    }

    public int LiveCount => _shapeCount + _sparkCount + _rockCount;

    public void Clear() => _shapeCount = _sparkCount = _rockCount = 0;

    // ---------------------------------------------------------------- flat shapes
    public void Glow(Vector3 position, float from, float to, float life, Color color)
        => Add(new Shape { Kind = Kind.Glow, Position = position, From = Vector2.one * from, To = Vector2.one * to, Life = life, Color = color, Billboard = true });

    public void GroundRing(Vector3 position, float from, float to, float life, Color color)
        => Add(new Shape { Kind = Kind.Ring, Position = position + Vector3.up * .035f, Rotation = OnGround(Vector3.forward), From = Vector2.one * from, To = Vector2.one * to, Life = life, Color = color });

    public void AirRing(Vector3 position, Vector3 normal, float from, float to, float life, Color color)
        => Add(new Shape { Kind = Kind.Ring, Position = position, Rotation = Quaternion.LookRotation(normal, Mathf.Abs(normal.y) > .9f ? Vector3.forward : Vector3.up), From = Vector2.one * from, To = Vector2.one * to, Life = life, Color = color });

    /// <summary>Round web of glowing cracks that cools down.</summary>
    public void Cracks(Vector3 position, float radius, float life, float heat)
        => Add(new Shape { Kind = Kind.Cracks, Position = position + Vector3.up * .022f, Rotation = OnGround(Vector3.forward), From = Vector2.one * radius, To = Vector2.one * radius, Life = life, Heat = heat, Color = Color.white, Data = new Vector4(radius, radius, 0f, 0f) });

    /// <summary>The crater. Its lit rim is exactly the damage box: <paramref name="halfWidth"/> × <paramref name="halfLength"/>.</summary>
    public void Crater(Vector3 center, Vector3 forward, float halfWidth, float halfLength, float life, float heat)
    {
        // The quad is 25% larger than the box, for the cracks that escape it; the shader puts the rim at 1/1.25.
        var size = new Vector2(halfWidth, halfLength) * 1.25f;
        Add(new Shape { Kind = Kind.Cracks, Position = center + Vector3.up * .025f, Rotation = OnGround(forward), From = size, To = size, Life = life, Heat = heat, Color = Color.white, Data = new Vector4(size.x, size.y, 1f, 0f) });
    }

    public void Column(Vector3 ground, float width, float height, float life, Color color)
        => Add(new Shape { Kind = Kind.Column, Position = ground + Vector3.up * height * .5f, From = new Vector2(width, height * .5f), To = new Vector2(width * .35f, height * .56f), Life = life, Color = color });

    private void Add(Shape shape)
    {
        shape.Seed = Next() * 50f;
        if (_shapeCount == MaximumShapes)
        {
            // The one closest to its end gives up its place.
            int weakest = 0; float least = float.MaxValue;
            for (int i = 0; i < _shapeCount; i++) if (_shapes[i].Life - _shapes[i].Age < least) { least = _shapes[i].Life - _shapes[i].Age; weakest = i; }
            _shapes[weakest] = shape;
            return;
        }
        _shapes[_shapeCount++] = shape;
    }

    // ---------------------------------------------------------------- sparks and rocks
    /// <summary>Strokes of energy sucked into <paramref name="center"/>.</summary>
    public void Inhale(Vector3 center, float radius, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 direction = Direction(.1f, 1f);
            Vector3 swirl = Vector3.Cross(Vector3.up, direction) * 2.2f;
            Add(new Spark { Position = center + direction * radius * (.7f + Next() * .5f), Velocity = -direction * 2.5f + swirl, Pull = center, Attraction = 34f, Life = .34f + Next() * .14f, Width = .022f + Next() * .03f, Length = .17f, Color = Next() < .3f ? _look.core : _look.flame });
        }
    }

    public void Burst(Vector3 center, int count, float speed, float gravity, float width)
    {
        for (int i = 0; i < count; i++)
            Add(new Spark { Position = center, Velocity = Direction(.05f, 1f) * speed * (.35f + Next() * .85f), Gravity = gravity, Life = .3f + Next() * .5f, Width = width * (.5f + Next()), Length = .06f, Color = Next() < .35f ? _look.core : _look.flame });
    }

    /// <summary>Slow flame wisps climbing around the body.</summary>
    public void Wisp(Vector3 feet)
    {
        float angle = Next() * Mathf.PI * 2f, radius = .25f + Next() * .4f;
        Add(new Spark { Position = feet + new Vector3(Mathf.Cos(angle) * radius, Next() * 1.1f, Mathf.Sin(angle) * radius), Velocity = new Vector3(-Mathf.Sin(angle), 2.1f + Next() * 1.8f, Mathf.Cos(angle)), Life = .38f + Next() * .3f, Width = .05f + Next() * .07f, Length = .12f, Color = _look.flame * .75f });
    }

    /// <summary>Rocks that leave the floor and hang around him until <see cref="Throw"/>.</summary>
    public void Raise(Vector3 center, float radius, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = Next() * Mathf.PI * 2f, distance = radius * (.35f + Next() * .65f);
            Add(new Rock { Position = center + new Vector3(Mathf.Cos(angle) * distance, .02f, Mathf.Sin(angle) * distance), Velocity = Vector3.up * (1.1f + Next() * 2.6f), Spin = Direction(-1f, 1f) * (60f + Next() * 200f), Rotation = Quaternion.Euler(Next() * 360f, Next() * 360f, 0f), Size = .05f + Next() * Next() * .2f, Life = 3f, Hover = 1f });
        }
    }

    /// <summary>Everything that hangs in the air is thrown outward.</summary>
    public void Throw(Vector3 center, float speed)
    {
        for (int i = 0; i < _rockCount; i++)
        {
            if (_rocks[i].Hover <= 0f) continue;
            Vector3 away = _rocks[i].Position - center; away.y = 0f;
            _rocks[i].Velocity = away.normalized * speed * (.7f + Next() * .7f) + Vector3.up * (2f + Next() * 3.5f);
            _rocks[i].Hover = 0f; _rocks[i].Age = 0f; _rocks[i].Life = 1.1f + Next() * .7f; _rocks[i].Spin *= 4f;
        }
    }

    public void Eject(Vector3 center, Vector2 halfSize, Vector3 forward, int count, float speed, float largest)
    {
        Quaternion facing = Quaternion.LookRotation(forward);
        for (int i = 0; i < count; i++)
        {
            Vector3 local = new Vector3((Next() * 2f - 1f) * halfSize.x, .05f, (Next() * 2f - 1f) * halfSize.y);
            Vector3 offset = facing * local;
            Vector3 away = new Vector3(offset.x, 0f, offset.z).normalized;
            Add(new Rock { Position = center + offset * .8f, Velocity = away * speed * (.3f + Next() * .7f) + Vector3.up * speed * (.5f + Next() * .8f), Spin = Direction(-1f, 1f) * (200f + Next() * 500f), Rotation = Quaternion.Euler(Next() * 360f, Next() * 360f, 0f), Size = Mathf.Lerp(.07f, largest, Next() * Next()), Life = 1.3f + Next() * 1.1f });
        }
    }

    // A full pool simply spawns less.
    private void Add(Spark spark) { if (_sparkCount < MaximumSparks) _sparks[_sparkCount++] = spark; }
    private void Add(Rock rock) { if (_rockCount < MaximumRocks) _rocks[_rockCount++] = rock; }

    // ---------------------------------------------------------------- clock
    public void Tick(float delta, float groundY)
    {
        if (delta <= 0f) return;
        for (int i = 0; i < _shapeCount; i++) { _shapes[i].Age += delta; if (_shapes[i].Age >= _shapes[i].Life) _shapes[i--] = _shapes[--_shapeCount]; }
        for (int i = 0; i < _sparkCount; i++)
        {
            ref var spark = ref _sparks[i];
            spark.Age += delta;
            if (spark.Attraction > 0f)
            {
                Vector3 inward = spark.Pull - spark.Position;
                spark.Velocity += inward.normalized * (spark.Attraction * delta);
                if (inward.sqrMagnitude < .09f) spark.Age = spark.Life;
            }
            spark.Velocity += Vector3.down * (spark.Gravity * delta); spark.Position += spark.Velocity * delta;
            if (spark.Gravity > 0f && spark.Position.y < groundY) { spark.Position.y = groundY; spark.Velocity.y *= -.35f; }
            if (spark.Age >= spark.Life) _sparks[i--] = _sparks[--_sparkCount];
        }
        for (int i = 0; i < _rockCount; i++)
        {
            ref var rock = ref _rocks[i];
            rock.Age += delta;
            if (rock.Hover > 0f) rock.Velocity = Vector3.Lerp(rock.Velocity, Vector3.up * .25f, delta * 3.5f);
            else rock.Velocity += Vector3.down * (15f * delta);
            rock.Position += rock.Velocity * delta;
            float rest = groundY + rock.Size * .35f;
            if (rock.Position.y < rest && rock.Hover <= 0f)
            { rock.Position.y = rest; rock.Velocity = new Vector3(rock.Velocity.x * .45f, Mathf.Abs(rock.Velocity.y) > 1.5f ? -rock.Velocity.y * .3f : 0f, rock.Velocity.z * .45f); rock.Spin *= .4f; }
            rock.Rotation = (Quaternion.Euler(rock.Spin * delta) * rock.Rotation).normalized; // Without this the product drifts away from unit length.
            if (rock.Age >= rock.Life) _rocks[i--] = _rocks[--_rockCount];
        }
    }

    // ---------------------------------------------------------------- drawing
    public void Draw(Camera camera)
    {
        SetPalette(_ground); SetPalette(_air); SetPalette(_sparkMaterial);
        Transform view = camera.transform;
        for (int i = 0; i < _shapeCount; i++)
        {
            ref var shape = ref _shapes[i];
            float t = shape.Age / shape.Life, eased = 1f - (1f - t) * (1f - t) * (1f - t);
            Vector2 size = Vector2.Lerp(shape.From, shape.To, eased);
            Quaternion rotation = shape.Billboard ? view.rotation : shape.Rotation;
            if (shape.Kind == Kind.Column)
            {
                // Upright, turned to the camera around its own axis.
                Vector3 facing = shape.Position - view.position; facing.y = 0f;
                rotation = Quaternion.LookRotation(facing.sqrMagnitude > .01f ? facing : Vector3.forward);
            }
            bool ground = shape.Kind == Kind.Cracks || shape.Kind == Kind.Ring && Mathf.Abs((rotation * Vector3.forward).y) > .9f;
            Flat(camera, ground ? _ground : _air, shape.Kind, shape.Position, rotation, size, shape.Color, shape.Data, new Vector4(t, shape.Age, shape.Heat, shape.Seed));
        }
        DrawSparks(camera, view.position); DrawRocks(camera);
    }

    /// <summary>Ring of energy behind him; its length is the time that remains.</summary>
    public void DrawHalo(Camera camera, Vector3 center, Quaternion rotation, float radius, float filled, float strength, float clock)
    { SetPalette(_air); Flat(camera, _air, Kind.Halo, center, rotation, Vector2.one * radius, _look.flame * strength, new Vector4(filled, 0f, 0f, 0f), new Vector4(0f, clock, 0f, 3f)); }

    public void DrawGlow(Camera camera, Vector3 center, float radius, Color color)
    { Flat(camera, _air, Kind.Glow, center, camera.transform.rotation, Vector2.one * radius, color, Vector4.zero, Vector4.zero); }

    private void Flat(Camera camera, Material material, Kind kind, Vector3 position, Quaternion rotation, Vector2 size, Color color, Vector4 data, Vector4 life)
    {
        _block.SetFloat(ModeId, (float)kind); _block.SetColor(ColorId, color); _block.SetVector(DataId, data); _block.SetVector(LifeId, life);
        float reach = Mathf.Max(size.x, size.y) * 2f;
        var parameters = new RenderParams(material)
        { camera = camera, matProps = _block, worldBounds = new Bounds(position, Vector3.one * reach), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
        Graphics.RenderMesh(parameters, _quad, 0, Matrix4x4.TRS(position, rotation, new Vector3(size.x, size.y, 1f)));
    }

    private void DrawSparks(Camera camera, Vector3 eye)
    {
        if (_sparkCount == 0) return;
        for (int i = 0; i < MaximumSparks; i++)
        {
            int v = i * 4;
            if (i >= _sparkCount) { _vertices[v] = _vertices[v + 1] = _vertices[v + 2] = _vertices[v + 3] = Vector3.zero; continue; }
            ref var spark = ref _sparks[i];
            float left = 1f - spark.Age / spark.Life;
            Vector3 trail = spark.Velocity * spark.Length;
            Vector3 side = Vector3.Cross(trail, spark.Position - eye).normalized * (spark.Width * left);
            _vertices[v] = spark.Position - trail - side * .15f; _vertices[v + 1] = spark.Position - trail + side * .15f;
            _vertices[v + 2] = spark.Position + side; _vertices[v + 3] = spark.Position - side;
            Color color = spark.Color; color.a = left;
            _colors[v] = _colors[v + 1] = _colors[v + 2] = _colors[v + 3] = color;
        }
        _sparkMesh.SetVertices(_vertices); _sparkMesh.SetColors(_colors);
        var bounds = new Bounds(_sparks[0].Position, Vector3.one * 80f);
        _sparkMesh.bounds = bounds;
        var parameters = new RenderParams(_sparkMaterial) { camera = camera, worldBounds = bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
        Graphics.RenderMesh(parameters, _sparkMesh, 0, Matrix4x4.identity);
    }

    private void DrawRocks(Camera camera)
    {
        if (_rockCount == 0) return;
        for (int i = 0; i < _rockCount; i++)
        {
            ref var rock = ref _rocks[i];
            float size = rock.Size * Mathf.Clamp01((rock.Life - rock.Age) * 4f) * Mathf.Clamp01(rock.Hover > 0f ? rock.Age * 8f : 1f);
            _matrices[i] = Matrix4x4.TRS(rock.Position, rock.Rotation, Vector3.one * size);
        }
        var parameters = new RenderParams(_rockMaterial) { camera = camera, worldBounds = new Bounds(_rocks[0].Position, Vector3.one * 80f), shadowCastingMode = ShadowCastingMode.On, receiveShadows = true };
        Graphics.RenderMeshInstanced(parameters, _rockMesh, 0, _matrices, _rockCount);
    }

    private void SetPalette(Material material) { material.SetColor(EmberId, _look.ember); material.SetColor(CoreId, _look.core); }

    // ---------------------------------------------------------------- building
    private static Quaternion OnGround(Vector3 forward) => Quaternion.LookRotation(Vector3.down, forward);
    private float Next() => (float)_random.NextDouble();
    private Vector3 Direction(float lowestY, float highestY)
    {
        float angle = Next() * Mathf.PI * 2f, y = Mathf.Lerp(lowestY, highestY, Next()), flat = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
        return new Vector3(Mathf.Cos(angle) * flat, y, Mathf.Sin(angle) * flat);
    }

    private static Material Own(Shader shader, int queue) => new Material(shader) { name = "Asura Form effect (owned)", renderQueue = queue, hideFlags = HideFlags.DontSave };

    private static Mesh BuildSparkMesh()
    {
        var mesh = new Mesh { name = "Asura Form sparks", hideFlags = HideFlags.DontSave }; mesh.MarkDynamic();
        var uv = new Vector2[MaximumSparks * 4]; var triangles = new int[MaximumSparks * 6];
        for (int i = 0; i < MaximumSparks; i++)
        {
            int v = i * 4, t = i * 6;
            uv[v] = new Vector2(-1, -1); uv[v + 1] = new Vector2(1, -1); uv[v + 2] = new Vector2(1, 1); uv[v + 3] = new Vector2(-1, 1);
            triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1; triangles[t + 3] = v; triangles[t + 4] = v + 3; triangles[t + 5] = v + 2;
        }
        mesh.vertices = new Vector3[MaximumSparks * 4]; mesh.colors = new Color[MaximumSparks * 4]; mesh.uv = uv; mesh.triangles = triangles;
        return mesh;
    }

    /// <summary>An uneven eight-corner block with flat faces.</summary>
    private static Mesh BuildRock()
    {
        var corners = new[]
        {
            new Vector3(-.9f, -.6f, -.7f), new Vector3(.8f, -.7f, -.9f), new Vector3(1f, -.5f, .8f), new Vector3(-.7f, -.7f, .9f),
            new Vector3(-.6f, .7f, -.5f), new Vector3(.6f, .5f, -.7f), new Vector3(.7f, .8f, .5f), new Vector3(-.8f, .5f, .6f)
        };
        var faces = new[] { 0, 4, 5, 0, 5, 1, 1, 5, 6, 1, 6, 2, 2, 6, 7, 2, 7, 3, 3, 7, 4, 3, 4, 0, 4, 7, 6, 4, 6, 5, 0, 1, 2, 0, 2, 3 };
        var vertices = new Vector3[faces.Length]; var triangles = new int[faces.Length];
        for (int i = 0; i < faces.Length; i++) { vertices[i] = corners[faces[i]]; triangles[i] = i; }
        var mesh = new Mesh { name = "Asura Form rock", hideFlags = HideFlags.DontSave, vertices = vertices, triangles = triangles };
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }

    public void Dispose()
    {
        Clear();
        Object.Destroy(_ground); Object.Destroy(_air); Object.Destroy(_sparkMaterial); Object.Destroy(_rockMaterial);
        Object.Destroy(_quad); Object.Destroy(_sparkMesh); Object.Destroy(_rockMesh);
    }
}
