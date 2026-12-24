using System.Collections.Generic;
using UnityEngine;

public enum IcoShape { Scale, Star, Streak, CrackStrip, CrackDisc, CrackRing, Bolt, Fist, FistEye, Arc, Burst }

/// <summary>
/// The unit meshes of Ico's scales. +Z is the length, +Y the keel, X the width, all 1 m, so an instance matrix gives the
/// real measures. UV.x is the tone read by IcoScale.shader; the normal is the direction of the ink hull, zero on flat
/// pieces. Cracks touch 1 (or ±.5) with their outermost points and never pass it.
/// </summary>
public static class IcoScaleMeshes
{
    public const int ShapeCount = 11;
    private const float LitSide = 0f, OtherSide = 1f, Underside = 2f, Crack = 3f, Star = 4f, Core = 5f, Trail = 6f, Edge = 7f, Ink = 8f;

    private sealed class Builder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>(), Normals = new List<Vector3>();
        public readonly List<Vector2> Tones = new List<Vector2>();
        public readonly List<int> Triangles = new List<int>();

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, float tone)
        {
            int first = Vertices.Count;
            Vertices.Add(a); Vertices.Add(b); Vertices.Add(c);
            for (int i = 0; i < 3; i++) { Normals.Add(Vector3.zero); Tones.Add(new Vector2(tone, 0f)); Triangles.Add(first + i); }
        }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float tone) { Triangle(a, b, c, tone); Triangle(a, c, d, tone); }

        // Drop shape of the approved concept: narrow root, widest at 40%, one keel that splits two tones, dark underneath.
        public void Drop(Vector3 root, Quaternion rotation, Vector3 size, float lit, float other, float under)
        {
            const float wide = .4f;
            var corner = new[]
            {
                new Vector3(-.28f, 0f, 0f), new Vector3(.28f, 0f, 0f), new Vector3(.5f, 0f, wide), new Vector3(0f, 0f, 1f), new Vector3(-.5f, 0f, wide),
                new Vector3(0f, .8f, .06f), new Vector3(0f, 1f, wide), new Vector3(0f, -.5f, .06f), new Vector3(0f, -.6f, wide), new Vector3(0f, .05f, .4f)
            };
            for (int i = 0; i < corner.Length; i++) corner[i] = root + rotation * new Vector3(corner[i].x * size.x, corner[i].y * size.y, corner[i].z * size.z);
            var face = new[]
            {
                0, 4, 6, 0, 6, 5, 4, 3, 6, 1, 2, 6, 1, 6, 5, 2, 3, 6,
                0, 4, 8, 0, 8, 7, 4, 3, 8, 1, 2, 8, 1, 8, 7, 2, 3, 8, 0, 5, 7, 1, 5, 7
            };
            var smooth = new Vector3[corner.Length]; Vector3 middle = corner[9]; int first = Vertices.Count;
            for (int i = 0; i < face.Length; i += 3)
            {
                int a = face[i], b = face[i + 1], c = face[i + 2];
                Vector3 normal = Vector3.Cross(corner[b] - corner[a], corner[c] - corner[a]);
                if (Vector3.Dot(normal, (corner[a] + corner[b] + corner[c]) / 3f - middle) < 0f) { (b, c) = (c, b); normal = -normal; face[i + 1] = b; face[i + 2] = c; }
                normal = normal / Mathf.Max(1e-9f, normal.magnitude); smooth[a] += normal; smooth[b] += normal; smooth[c] += normal;
                Triangle(corner[a], corner[b], corner[c], i < 9 ? lit : i < 18 ? other : under);
            }
            for (int i = 0; i < face.Length; i++) Normals[first + i] = smooth[face[i]].normalized;
        }

        public void Bar(Vector3 from, Vector3 to, float thick, float top, float rim, float side, float under)
            => Block((from + to) * .5f, new Vector3(thick, thick, (to - from).magnitude + thick * .5f), .05f, Quaternion.LookRotation(to - from), top, rim, side, under);

        // Box with cut edges. Every corner pushes its ink along the diagonal, so each block keeps a line of its own.
        public void Block(Vector3 centre, Vector3 size, float cut, Quaternion rotation, float top, float rim, float side, float under)
        {
            Vector3 half = size * .5f;
            Vector3 P(int axis, int x, int y, int z) => new Vector3(x * (half.x - (axis == 0 ? 0f : cut)), y * (half.y - (axis == 1 ? 0f : cut)), z * (half.z - (axis == 2 ? 0f : cut)));
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool quad, bool edge)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a), out_ = quad ? (a + b + c + d) * .25f : (a + b + c) / 3f; bool turn = Vector3.Dot(normal, out_) < 0f;
                Vector3 facing = rotation * (turn ? -normal : normal); facing = facing / Mathf.Max(1e-9f, facing.magnitude);
                float tone = facing.y > .8f ? top : facing.y > .35f && edge ? rim : facing.y > -.3f ? side : under;
                Push(a, turn ? c : b, turn ? b : c, tone); if (quad) Push(a, turn ? d : c, turn ? c : d, tone);
            }
            void Push(Vector3 a, Vector3 b, Vector3 c, float tone)
            {
                int first = Vertices.Count; Triangle(centre + rotation * a, centre + rotation * b, centre + rotation * c, tone);
                Normals[first] = Ink(a); Normals[first + 1] = Ink(b); Normals[first + 2] = Ink(c);
            }
            Vector3 Ink(Vector3 at) => rotation * new Vector3(at.x > 0f ? .577f : -.577f, at.y > 0f ? .577f : -.577f, at.z > 0f ? .577f : -.577f);
            for (int s = -1; s < 2; s += 2)
            {
                Face(P(0, s, -1, -1), P(0, s, 1, -1), P(0, s, 1, 1), P(0, s, -1, 1), true, false);
                Face(P(1, -1, s, -1), P(1, 1, s, -1), P(1, 1, s, 1), P(1, -1, s, 1), true, false);
                Face(P(2, -1, -1, s), P(2, 1, -1, s), P(2, 1, 1, s), P(2, -1, 1, s), true, false);
                for (int t = -1; t < 2; t += 2)
                {
                    Face(P(0, s, t, -1), P(0, s, t, 1), P(1, s, t, 1), P(1, s, t, -1), true, true);
                    Face(P(0, s, -1, t), P(0, s, 1, t), P(2, s, 1, t), P(2, s, -1, t), true, true);
                    Face(P(1, -1, s, t), P(1, 1, s, t), P(2, 1, s, t), P(2, -1, s, t), true, true);
                    for (int u = -1; u < 2; u += 2) Face(P(0, s, t, u), P(1, s, t, u), P(2, s, t, u), default, false, true);
                }
            }
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(Vertices); mesh.SetNormals(Normals); mesh.SetUVs(0, Tones); mesh.SetTriangles(Triangles, 0);
            mesh.RecalculateBounds(); mesh.UploadMeshData(true);
            return mesh;
        }
    }

    public static Mesh Build(IcoShape shape)
    {
        switch (shape)
        {
            case IcoShape.Scale: return BuildScale();
            case IcoShape.Star: return BuildStar();
            case IcoShape.Streak: return BuildStreak();
            case IcoShape.CrackStrip: return BuildStrip();
            case IcoShape.CrackDisc: return BuildDisc();
            case IcoShape.CrackRing: return BuildRing();
            case IcoShape.Bolt: return BuildBolt();
            case IcoShape.Arc: return BuildArc();
            case IcoShape.Burst: return BuildBurst();
            default: return BuildFist(shape == IcoShape.FistEye);
        }
    }

    private static Mesh BuildScale() { var builder = new Builder(); builder.Drop(Vector3.zero, Quaternion.identity, Vector3.one, LitSide, OtherSide, Underside); return builder.Build("Ico scale"); }

    // Closed fist, 1 m wide: four pale separate fingers, crossed thumb, dark back of the hand, a short cuff of scales.
    // +Z is the punch and +Y the back of the hand. The tones are baked per face, because the shader has no light.
    private static Mesh BuildFist(bool eye)
    {
        var builder = new Builder(); var still = Quaternion.identity;
        builder.Block(new Vector3(0f, -.03f, .18f), new Vector3(.92f, .5f, .62f), .05f, still, Underside, Underside, Underside, Underside);
        builder.Block(new Vector3(0f, .03f, -.16f), new Vector3(.98f, .6f, .66f), .13f, still, OtherSide, LitSide, OtherSide, Underside);
        var bend = new[] { -.02f, .05f, .04f, -.05f };
        for (int i = 0; i < 4; i++)
        {
            float x = -.375f + .25f * i, ahead = bend[i];
            builder.Block(new Vector3(x, .17f, .27f + ahead), new Vector3(.205f, .26f, .36f), .05f, Quaternion.AngleAxis(6f, Vector3.right), LitSide, Trail, LitSide, OtherSide);
            builder.Block(new Vector3(x, .06f, .45f + ahead), new Vector3(.205f, .34f, .17f), .05f, still, Trail, Edge, LitSide, OtherSide);
            builder.Block(new Vector3(x, -.2f, .41f + ahead), new Vector3(.2f, .2f, .24f), .045f, still, LitSide, LitSide, LitSide, OtherSide);
        }
        builder.Bar(new Vector3(.5f, -.08f, -.18f), new Vector3(.6f, -.2f, .2f), .24f, LitSide, LitSide, OtherSide, Underside);
        builder.Bar(new Vector3(.58f, -.24f, .2f), new Vector3(.1f, -.34f, .52f), .2f, LitSide, Trail, LitSide, OtherSide);
        builder.Block(new Vector3(0f, -.01f, -.6f), new Vector3(.66f, .48f, .34f), .09f, still, Underside, OtherSide, Underside, Underside);
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * .24f; bool middle = i == 1;
            builder.Drop(new Vector3(x, .15f, middle ? -.56f : -.5f), Quaternion.LookRotation(new Vector3(x * .7f, .04f, -1f)), new Vector3(.36f, .12f, middle ? .68f : .54f), LitSide, OtherSide, Underside);
        }
        if (eye)
        {
            Lens(.42f, .18f, .335f, Ink); Lens(.34f, .125f, .347f, Core); Lens(.12f, .125f, .356f, Star);
            const float p = .055f, y = .365f; builder.Quad(new Vector3(-p, y, -.17f - p), new Vector3(-p, y, -.17f + p), new Vector3(p, y, -.17f + p), new Vector3(p, y, -.17f - p), Ink);
        }
        else builder.Drop(new Vector3(0f, .325f, -.42f), still, new Vector3(.5f, .06f, .5f), LitSide, OtherSide, Underside);
        return builder.Build(eye ? "Ico fist with the eye" : "Ico fist");

        void Lens(float half, float tall, float height, float tone)
        {
            Vector3 P(float x, float z) => new Vector3(x * half, height, -.17f + z * tall);
            builder.Quad(P(-1f, 0f), P(-.45f, 1f), P(.45f, 1f), P(1f, 0f), tone); builder.Quad(P(-1f, 0f), P(1f, 0f), P(.45f, -1f), P(-.45f, -1f), tone);
        }
    }

    // Trail behind an orbiting fist that sits at +Z and moves to +X. Its outer edge is on the unit radius.
    private static Mesh BuildArc()
    {
        const int steps = 7; var builder = new Builder();
        for (int layer = 0; layer < 2; layer++)
            for (int i = 0; i < steps; i++)
            {
                float a = i / (float)steps, b = (i + 1f) / steps, y = layer * .02f;
                builder.Quad(P(a, true, y), P(b, true, y), P(b, false, y), P(a, false, y), layer == 0 ? Ink : Trail);
                Vector3 P(float t, bool outer, float height)
                {
                    float angle = Mathf.Lerp(-48f, -15f, t) * Mathf.Deg2Rad, ink = layer == 0 ? 0f : .009f, radius = outer ? 1f - ink : 1f - .025f - .085f * t + ink;
                    return new Vector3(Mathf.Sin(angle) * radius, height, Mathf.Cos(angle) * radius);
                }
            }
        return builder.Build("Ico arc");
    }

    // Faces -Z: LookRotation(camera.forward) turns it to the camera. Ink, cyan and white are three steps of depth.
    private static Mesh BuildStar()
    {
        var reach = new[] { 1f, .8f, .95f, .78f, 1f, .84f, .92f, .8f };
        var builder = new Builder();
        for (int layer = 0; layer < 3; layer++)
        {
            float scale = layer == 2 ? .6f : .9f, extra = layer == 0 ? .1f : 0f, depth = -.03f * layer;
            for (int i = 0; i < 16; i++) builder.Triangle(new Vector3(0f, 0f, depth), Point(i), Point((i + 1) % 16), layer == 0 ? Ink : layer == 1 ? Star : Core);
            Vector3 Point(int i)
            {
                float angle = Mathf.PI * i / 8f + .12f, radius = (i % 2 == 0 ? reach[i / 2] : .4f) * scale + extra;
                return new Vector3(Mathf.Sin(angle) * radius, Mathf.Cos(angle) * radius, depth);
            }
        }
        return builder.Build("Ico star");
    }

    private static Mesh BuildStreak()
    {
        var builder = new Builder(); var half = new[] { .05f, .28f, .5f };
        for (int layer = 0; layer < 2; layer++)
            for (int i = 0; i < 2; i++)
            {
                float extra = layer == 0 ? .28f : 0f, y = layer * .02f, a = half[i] + extra, b = half[i + 1] + extra;
                builder.Quad(new Vector3(-a, y, i * .5f), new Vector3(-b, y, i * .5f + .5f), new Vector3(b, y, i * .5f + .5f), new Vector3(a, y, i * .5f), layer == 0 ? Ink : Trail);
            }
        return builder.Build("Ico streak");
    }

    private static Mesh BuildStrip()
    {
        const int steps = 10;
        var builder = new Builder();
        float Half(int i, int side) => (i == 0 ? .34f : i == 1 ? .4f : i == 2 ? .46f : .5f) - ((i + side) % 2 == 0 ? 0f : .055f);
        for (int i = 0; i < steps; i++)
        {
            float a = i / (float)steps, b = (i + 1f) / steps;
            builder.Quad(new Vector3(-Half(i, 0), 0f, a), new Vector3(-Half(i + 1, 0), 0f, b), new Vector3(Half(i + 1, 1), 0f, b), new Vector3(Half(i, 1), 0f, a), Crack);
        }
        return builder.Build("Ico crack strip");
    }

    private static Vector3 Around(int i, int count, float radius)
    {
        float angle = Mathf.PI * 2f * (i % count) / count;
        return new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius);
    }

    private static Mesh BuildDisc()
    {
        const int count = 40; var builder = new Builder();
        for (int i = 0; i < count; i++) builder.Triangle(Vector3.zero, Around(i, count, i % 2 == 0 ? 1f : .74f), Around(i + 1, count, i % 2 == 0 ? .74f : 1f), Crack);
        return builder.Build("Ico crack disc");
    }

    private static Mesh BuildRing()
    {
        const int count = 48; var builder = new Builder();
        for (int i = 0; i < count; i++)
        {
            float a = i % 2 == 0 ? 1f : .975f, b = i % 2 == 0 ? .975f : 1f;
            builder.Quad(Around(i, count, a - .1f), Around(i, count, a), Around(i + 1, count, b), Around(i + 1, count, b - .1f), Crack);
        }
        return builder.Build("Ico crack ring");
    }

    // Uneven ink spikes behind the contrast frames, turned to the camera like the star.
    private static Mesh BuildBurst()
    {
        const int spikes = 13; var builder = new Builder(); var reach = new[] { 1f, .7f, .88f, .62f, .95f, .74f };
        for (int i = 0; i < spikes; i++)
        {
            float step = Mathf.PI * 2f / spikes, angle = i * step, radius = reach[i % reach.Length];
            Vector3 P(float at, float far) => new Vector3(Mathf.Sin(at) * far, Mathf.Cos(at) * far, 0f);
            builder.Triangle(Vector3.zero, P(angle - step * .5f, .42f), P(angle + step * .5f, .42f), Ink); builder.Triangle(P(angle - step * .5f, .42f), P(angle, radius), P(angle + step * .5f, .42f), Ink);
        }
        return builder.Build("Ico burst");
    }

    private static Mesh BuildBolt()
    {
        var x = new[] { 0f, .42f, -.3f, .5f, -.46f, .24f, 0f }; var builder = new Builder();
        for (int layer = 0; layer < 3; layer++)
            for (int i = 0; i < 6; i++)
            {
                float width = layer == 0 ? .2f : layer == 1 ? .12f : .05f, y = layer * .02f, a = i / 6f, b = (i + 1) / 6f;
                builder.Quad(new Vector3(x[i] - width, y, a), new Vector3(x[i + 1] - width, y, b), new Vector3(x[i + 1] + width, y, b), new Vector3(x[i] + width, y, a), layer == 0 ? Ink : layer == 1 ? Star : Edge);
            }
        return builder.Build("Ico bolt");
    }
}
