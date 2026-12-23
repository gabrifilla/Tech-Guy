using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// Ghosts of the Manopla weave and the slide of the feet, in Ico's violet facets. Everything is drawn from meshes kept
/// by the owner: no scene objects to leak on a room change, and nothing allocated per frame.
/// </summary>
internal sealed class DashWeaveTrail : IDisposable
{
    private const int GhostCount = 3;
    private const float GhostLife = .2f, SlideLife = .22f;
    // A ghost only shows once the body has left it; over the body it would tint Dante for a frame.
    private const float ClearOfBody = .35f, FullyClear = .9f;
    // Moments of the dash that keep a ghost: going down, under the punch, coming up on the other side.
    private static readonly float[] Moments = { .2f, .5f, .8f };
    private static readonly int FadeId = Shader.PropertyToID("_Fade"), SlideId = Shader.PropertyToID("_Slide");

    private struct Part { public Mesh Mesh; public Matrix4x4 Matrix; }

    private sealed class Ghost
    {
        public readonly List<Part> Parts = new List<Part>();
        public readonly List<Mesh> Baked = new List<Mesh>();
        public readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
        public Vector3 Center;
        public float Age = float.PositiveInfinity;
    }

    private readonly Ghost[] _ghosts = new Ghost[GhostCount];
    private readonly List<SkinnedMeshRenderer> _skins = new List<SkinnedMeshRenderer>();
    private readonly List<MeshFilter> _held = new List<MeshFilter>();
    private readonly MaterialPropertyBlock _slideBlock = new MaterialPropertyBlock();
    private Material _material;
    private Mesh _slideMesh;
    private Vector3 _start, _end;
    private Quaternion _slideRotation = Quaternion.identity;
    private float _dashTime, _slideAge = float.PositiveInfinity;
    private int _nextMoment = GhostCount;
    private bool _sliding;

    public DashWeaveTrail() { for (int i = 0; i < GhostCount; i++) _ghosts[i] = new Ghost(); }

    public void Begin(Material material, Vector3 position, Vector3 direction, float dashTime)
    {
        _material = material; _dashTime = dashTime; _nextMoment = 0;
        _start = _end = position; _slideRotation = Quaternion.LookRotation(direction, Vector3.up);
        _slideAge = 0f; _sliding = true;
        if (!_slideMesh) _slideMesh = BuildSlide();
    }

    public void Follow(Vector3 position, float elapsed, Animator body)
    {
        _end = position;
        if (_nextMoment >= GhostCount || elapsed < Moments[_nextMoment] * _dashTime) return;
        Keep(_ghosts[_nextMoment], body);
        // A slow frame may cross two moments; both would be the same pose in the same place.
        while (_nextMoment < GhostCount && elapsed >= Moments[_nextMoment] * _dashTime) _nextMoment++;
    }

    public void EndSlide(Vector3 position) { _end = position; _sliding = false; }

    public void Clear()
    {
        foreach (Ghost ghost in _ghosts) ghost.Age = float.PositiveInfinity;
        _slideAge = float.PositiveInfinity; _sliding = false; _nextMoment = GhostCount;
    }

    private void Keep(Ghost ghost, Animator body)
    {
        if (!body) return;
        ghost.Parts.Clear(); ghost.Center = body.transform.position + Vector3.up; ghost.Age = 0f;
        body.GetComponentsInChildren(false, _skins);
        int baked = 0;
        foreach (SkinnedMeshRenderer skin in _skins)
        {
            if (!skin.enabled || !skin.sharedMesh) continue;
            if (baked == ghost.Baked.Count) ghost.Baked.Add(new Mesh { name = "Dash ghost", hideFlags = HideFlags.HideAndDontSave });
            Mesh mesh = ghost.Baked[baked++];
            skin.BakeMesh(mesh, true);
            ghost.Parts.Add(new Part { Mesh = mesh, Matrix = skin.transform.localToWorldMatrix });
        }
        KeepHeld(ghost, body.GetBoneTransform(HumanBodyBones.LeftHand));
        KeepHeld(ghost, body.GetBoneTransform(HumanBodyBones.RightHand));
    }

    // The Manopla itself, when it is a rigid model in the hand.
    private void KeepHeld(Ghost ghost, Transform hand)
    {
        if (!hand) return;
        hand.GetComponentsInChildren(false, _held);
        foreach (MeshFilter held in _held)
            if (held.sharedMesh && held.TryGetComponent(out MeshRenderer renderer) && renderer.enabled)
                ghost.Parts.Add(new Part { Mesh = held.sharedMesh, Matrix = held.transform.localToWorldMatrix });
    }

    public void Draw(float delta, int layer)
    {
        if (!_material) return;
        Camera camera = Camera.main;
        Vector3 view = camera ? Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized : Vector3.zero;
        foreach (Ghost ghost in _ghosts)
        {
            if (ghost.Age >= GhostLife) continue;
            float left = 1f - ghost.Age / GhostLife;
            Vector3 behind = ghost.Center - Vector3.up - _end; float distance = behind.magnitude;
            // Between the camera and Dante a ghost has to be further away to stop covering his legs.
            float reach = distance > .01f ? 1f + Mathf.Max(0f, -Vector3.Dot(behind / distance, view)) : 1f;
            float apart = Mathf.InverseLerp(ClearOfBody * reach * reach, FullyClear * reach, distance);
            ghost.Block.SetFloat(FadeId, left * left * apart); ghost.Block.SetFloat(SlideId, 0f);
            foreach (Part part in ghost.Parts) if (part.Mesh) Submit(part.Mesh, part.Matrix, ghost.Block, ghost.Center, 3f, layer);
            ghost.Age += delta;
        }
        if (_slideAge >= SlideLife) return;
        float gone = _slideAge / SlideLife;
        // The tail catches up with the feet instead of only fading.
        Vector3 tail = Vector3.Lerp(_start, _end, gone * .8f);
        float length = Vector3.Distance(tail, _end);
        if (length > .15f)
        {
            _slideBlock.SetFloat(FadeId, 1f - gone); _slideBlock.SetFloat(SlideId, 1f);
            Submit(_slideMesh, Matrix4x4.TRS(tail + Vector3.up * .03f, _slideRotation, new Vector3(1f, 1f, length)),
                _slideBlock, _end, length + 2f, layer);
        }
        if (!_sliding) _slideAge += delta;
    }

    private void Submit(Mesh mesh, Matrix4x4 matrix, MaterialPropertyBlock block, Vector3 center, float size, int layer)
    {
        var settings = new RenderParams(_material)
        {
            matProps = block, layer = layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
            worldBounds = new Bounds(center, Vector3.one * (size * 2f))
        };
        for (int i = 0; i < mesh.subMeshCount; i++) Graphics.RenderMesh(settings, mesh, i, matrix);
    }

    // One metre long, stretched by the matrix. Two blades from the feet, cut in facets; the colour holds the tone.
    private static Mesh BuildSlide()
    {
        var points = new List<Vector3>(); var colors = new List<Color>(); var triangles = new List<int>();
        void Facet(Vector3 a, Vector3 b, Vector3 c, float tone)
        {
            int first = points.Count;
            points.Add(a); points.Add(b); points.Add(c);
            // Strength grows from the tail to the feet.
            foreach (Vector3 p in new[] { a, b, c }) colors.Add(new Color(tone, tone, tone, Mathf.Clamp01(p.z)));
            triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
        }
        void Blade(float x, float width, float back)
        {
            Vector3 tail = new Vector3(x, 0f, back), head = new Vector3(x, 0f, 1f);
            Vector3 left = new Vector3(x - width, 0f, .82f), right = new Vector3(x + width, 0f, .7f), middle = new Vector3(x + width * .15f, 0f, .6f);
            // Tones of the shader: 0 deep, 1/3 violet, 2/3 lilac edge, 1 trail.
            Facet(tail, left, middle, 0f); Facet(tail, middle, right, .33f);
            Facet(middle, left, head, .67f); Facet(middle, head, right, 1f);
        }
        Blade(-.19f, .075f, 0f); Blade(.2f, .06f, .18f);
        var mesh = new Mesh { name = "Dash slide", hideFlags = HideFlags.HideAndDontSave };
        mesh.SetVertices(points); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }

    public void Dispose()
    {
        foreach (Ghost ghost in _ghosts)
        {
            ghost.Parts.Clear();
            foreach (Mesh mesh in ghost.Baked) Discard(mesh);
            ghost.Baked.Clear();
        }
        Discard(_slideMesh);
    }

    private static void Discard(Mesh mesh)
    { if (!mesh) return; if (Application.isPlaying) Object.Destroy(mesh); else Object.DestroyImmediate(mesh); }
}
