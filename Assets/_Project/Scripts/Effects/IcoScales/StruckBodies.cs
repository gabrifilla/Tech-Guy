using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The enemies hit by a finisher shiver, get a white outline for two frames and give way. Only the skeleton is moved, after the animation of the
/// frame and before it is drawn: root, colliders, agent and the push of the game are never touched. Renderers that
/// already carry a tint of their own keep it.
/// </summary>
public sealed class StruckBodies : IIcoScaleMotion
{
    private const int Maximum = 8;
    private static readonly int OutlineColor = Shader.PropertyToID("_OutlineColor"), OutlineWidth = Shader.PropertyToID("_OutlineWidth");

    private sealed class Body
    {
        public bool Live, Lit; public Transform Bone; public Vector3 Rest, Moved; public bool Displaced; public BodyJolt Jolt;
        public readonly List<Renderer> Renderers = new List<Renderer>(24);
    }

    private readonly IcoScaleField _field;
    private readonly Body[] _bodies = new Body[Maximum];
    private readonly List<Renderer> _found = new List<Renderer>(32);
    private readonly List<Material> _materials = new List<Material>(4);
    private readonly MaterialPropertyBlock _tint = new MaterialPropertyBlock();

    public StruckBodies(IcoScaleField field) { _field = field; for (int i = 0; i < Maximum; i++) _bodies[i] = new Body(); }
    public bool IsLive { get { foreach (var body in _bodies) if (body.Live) return true; return false; } }

    /// <param name="power">1 on the finisher of a skill, less on the basic punches.</param>
    public void Hit(Transform enemy, Vector3 direction, float power)
    {
        if (!_field.isActiveAndEnabled || !enemy || power <= 0f) return;
        Transform bone = Skeleton(enemy); if (!bone) return;
        Body slot = null;
        foreach (var body in _bodies) { if (body.Live && body.Bone == bone) { slot = body; break; } if (!body.Live) slot ??= body; }
        if (slot == null) return;
        if (slot.Live) Release(slot);
        direction.y = 0f; slot.Live = true; slot.Bone = bone; slot.Jolt = new BodyJolt { Direction = direction.sqrMagnitude > .001f ? direction.normalized : _field.Forward, Power = power };
        if (_field.Look.struckLine <= 0f) return;
        enemy.GetComponentsInChildren(false, _found);
        foreach (var renderer in _found)
            if (renderer is SkinnedMeshRenderer or MeshRenderer && renderer.enabled && !renderer.HasPropertyBlock()) slot.Renderers.Add(renderer);
        Tint(slot);
    }

    private static Transform Skeleton(Transform enemy)
    {
        var animator = enemy.GetComponentInChildren<Animator>();
        if (animator && animator.isHuman) { var hips = animator.GetBoneTransform(HumanBodyBones.Hips); if (hips) return hips; }
        // Without a skeleton there is nothing to move that is not the enemy itself.
        var skin = enemy.GetComponentInChildren<SkinnedMeshRenderer>(); var root = skin ? skin.rootBone : null;
        return root && root != enemy ? root : null;
    }

    public void Tick(float delta)
    {
        foreach (var body in _bodies)
        {
            if (!body.Live) continue;
            if (!body.Bone) { Release(body); continue; }
            Restore(body); body.Jolt.Advance(delta, Time.unscaledDeltaTime);
            if (body.Lit && !body.Jolt.IsLit) Untint(body);
            if (body.Jolt.IsOver) { Release(body); continue; }
            body.Rest = body.Bone.localPosition; body.Bone.position += body.Jolt.Offset(_field.Look); body.Moved = body.Bone.localPosition; body.Displaced = true;
        }
    }

    public void Clear() { foreach (var body in _bodies) if (body.Live) Release(body); }

    private void Release(Body body) { Restore(body); Untint(body); body.Live = false; body.Bone = null; }

    // The animation normally writes the bone again every frame. If it did not, the place is given back here.
    private static void Restore(Body body)
    {
        if (body.Displaced && body.Bone && body.Bone.localPosition == body.Moved) body.Bone.localPosition = body.Rest;
        body.Displaced = false;
    }

    private void Tint(Body body)
    {
        body.Lit = true; _tint.SetColor(OutlineColor, _field.Look.edge); _tint.SetFloat(OutlineWidth, _field.Look.struckLine * Mathf.Min(1f, body.Jolt.Power));
        foreach (var renderer in body.Renderers)
        {
            if (!renderer) continue;
            renderer.GetSharedMaterials(_materials);
            for (int i = 0; i < _materials.Count; i++)
                if (_materials[i] && _materials[i].HasProperty(OutlineWidth)) renderer.SetPropertyBlock(_tint, i);
        }
    }

    private void Untint(Body body)
    {
        if (body.Lit)
            foreach (var renderer in body.Renderers)
            {
                if (!renderer) continue;
                renderer.GetSharedMaterials(_materials);
                for (int i = 0; i < _materials.Count; i++) renderer.SetPropertyBlock(null, i);
            }
        body.Lit = false; body.Renderers.Clear();
    }
}
