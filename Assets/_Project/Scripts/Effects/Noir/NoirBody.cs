using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Noir clothes over a borrowed body: swaps the materials of its renderers and hangs pieces without colliders on the
/// skeleton. <see cref="Undress"/> gives everything back. Sizes come from the height of the head, so any scale works.
/// </summary>
public sealed class NoirBody
{
    private static readonly int RevealId = Shader.PropertyToID("_Reveal"), OutlineWidthId = Shader.PropertyToID("_OutlineWidth");

    private struct Dressed { public Renderer Renderer; public Material[] Before, After; public bool Hidden; }

    private readonly GameObject _owner;
    private readonly List<Dressed> _dressed = new List<Dressed>();
    private readonly List<GameObject> _pieces = new List<GameObject>();
    private readonly Dictionary<string, Transform> _bones = new Dictionary<string, Transform>();
    private readonly float _line;
    private Transform _root;
    private Vector3 _rootScale;
    private float _heightInOwner = 1.5f;
    private Outline _hover;
    private bool _ownHover;

    public readonly NoirStyle Style;
    public readonly Material Coat, Pale;
    public bool IsDressed { get; private set; }
    /// <summary>From the floor to the neck, in world metres. The enemy may be resized after it was dressed.</summary>
    public float Height => _heightInOwner * _owner.transform.lossyScale.y;
    /// <summary>The owner's facing, flat.</summary>
    public Quaternion Turn => Quaternion.Euler(0f, _owner.transform.eulerAngles.y, 0f);
    public Transform Head => Bone("head");
    public Transform Hips => Bone("pelvis");
    public Transform Chest => Bone("spine_03");

    public NoirBody(GameObject owner, NoirStyle style)
    {
        _owner = owner; Style = style;
        Coat = new Material(style.materials.coat) { hideFlags = HideFlags.DontSave }; Pale = new Material(style.materials.pale) { hideFlags = HideFlags.DontSave };
        _line = Coat.GetFloat(OutlineWidthId);
    }

    public Transform Bone(string name) => _bones.TryGetValue(name, out var bone) && bone ? bone : null;

    /// <param name="hideBody">The pieces replace the whole body (rats).</param>
    /// <param name="stretch">Size of the drawn body only; colliders, reach and speed stay.</param>
    public void Dress(bool hideBody = false, float stretch = 1f)
    {
        if (IsDressed) return;
        IsDressed = true; _bones.Clear();
        foreach (var bone in _owner.GetComponentsInChildren<Transform>(true)) if (bone != _owner.transform && !_bones.ContainsKey(bone.name)) _bones.Add(bone.name, bone);
        // No humanoid clip writes the bone above the hips, so its scale stays.
        _root = Bone("root"); if (_root) { _rootScale = _root.localScale; _root.localScale = _rootScale * stretch; }
        if (Head) _heightInOwner = Mathf.Max(.2f, Head.position.y - _owner.transform.position.y) / Mathf.Max(.001f, _owner.transform.lossyScale.y);
        foreach (var renderer in _owner.GetComponentsInChildren<Renderer>(true))
        {
            if (!(renderer is SkinnedMeshRenderer || renderer is MeshRenderer) || renderer.GetComponent<CombatGroundFill>()) continue;
            var entry = new Dressed { Renderer = renderer, Hidden = renderer.forceRenderingOff };
            // The borrowed body has its own hat and glasses, which would cut through the noir ones.
            if (hideBody || renderer.name.Contains("_HAT_") || renderer.name.Contains("GLASSES")) renderer.forceRenderingOff = true;
            else
            {
                bool skin = renderer.name.Contains("HEAD") || renderer.name.Contains("HANDS");
                entry.Before = renderer.sharedMaterials; entry.After = new Material[entry.Before.Length];
                for (int i = 0; i < entry.After.Length; i++) entry.After[i] = skin ? Pale : Coat;
                renderer.sharedMaterials = entry.After;
            }
            _dressed.Add(entry);
        }
    }

    /// <summary>
    /// White hover outline over body and pieces: the one of the game is red, and here red is only a warning. Created first,
    /// the game reuses it. Call after the clothes and before anything that should stay out of it (pole, eyes).
    /// </summary>
    public void OwnHover()
    {
        if (!_owner.TryGetComponent(out _hover)) { _ownHover = true; _hover = _owner.AddComponent<Outline>(); _hover.OutlineWidth = 2f; _hover.enabled = false; }
        _hover.OutlineColor = Color.white;
    }

    public void Undress()
    {
        if (!IsDressed) return;
        IsDressed = false;
        foreach (var entry in _dressed)
        {
            if (!entry.Renderer) continue;
            entry.Renderer.forceRenderingOff = entry.Hidden;
            if (entry.Before == null) continue;
            // Another owner (hover outline) may have added its own materials after ours: only ours are swapped back.
            var now = entry.Renderer.sharedMaterials;
            for (int i = 0; i < now.Length && i < entry.Before.Length; i++) if (now[i] == entry.After[i]) now[i] = entry.Before[i];
            entry.Renderer.sharedMaterials = now;
        }
        _dressed.Clear();
        foreach (var piece in _pieces) if (piece) Object.Destroy(piece);
        _pieces.Clear();
        if (_root) _root.localScale = _rootScale;
        if (_ownHover && _hover) Object.Destroy(_hover); // It remembers the pieces just removed.
        _ownHover = false; _hover = null;
    }

    public void Dispose() { Undress(); Object.Destroy(Coat); Object.Destroy(Pale); }

    /// <summary>1 = whole body, 0 = black shape without contour.</summary>
    public void SetReveal(float reveal)
    {
        Coat.SetFloat(RevealId, reveal); Pale.SetFloat(RevealId, reveal);
        if (_hover) _hover.OutlineColor = new Color(1f, 1f, 1f, reveal);
    }

    /// <summary>Times the ordinary width of the white contour.</summary>
    public void SetContour(float times) => Coat.SetFloat(OutlineWidthId, _line * times);

    // ------------------------------------------------------------------ pieces (position, rotation and size in the world)

    public Transform Add(string label, Mesh mesh, Material material, Transform bone, Vector3 position, Quaternion rotation, Vector3 size, bool shadow = true)
    {
        var piece = Empty(label, bone, position, rotation, size);
        piece.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = piece.gameObject.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material; renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return piece;
    }

    /// <summary>Nothing drawn; removed with the clothes like any piece.</summary>
    public Transform Empty(string label, Transform bone, Vector3 position, Quaternion rotation, Vector3 size)
    {
        var piece = new GameObject(label); piece.transform.SetPositionAndRotation(position, rotation); piece.transform.localScale = size;
        piece.transform.SetParent(bone ? bone : _owner.transform, true); _pieces.Add(piece); return piece.transform;
    }

    /// <summary>The band goes with the hat, so the hat alone may be moved. Null without a head.</summary>
    public Transform Hat(Mesh hat, Mesh band, Vector3 size, Quaternion tilt, float lift = .115f)
    {
        if (!Head) return null;
        Vector3 at = Head.position + Vector3.up * Height * lift; var turn = Turn * tilt;
        var whole = Add("Chapéu", hat, Coat, Head, at, turn, size * Height);
        if (band) Add("Fita", band, Pale, Head, at, turn, size * Height).SetParent(whole, true);
        return whole;
    }

    /// <param name="bottom">Height of the hem, as a part of the body.</param>
    public void Overcoat(float wide, float bottom)
    {
        Vector3 feet = _owner.transform.position; float h = Height;
        if (Hips)
        {
            float low = h * bottom, top = Hips.position.y - feet.y + h * .08f;
            Add("Sobretudo", Style.meshes.skirt, Coat, Hips, new Vector3(Hips.position.x, feet.y + low, Hips.position.z), Turn, new Vector3(h * .25f * wide, Mathf.Max(.05f, top - low), h * .2f * wide));
        }
        if (!Chest || !Head) return;
        Add("Gola", Style.meshes.collar, Coat, Chest, new Vector3(Chest.position.x, Head.position.y - h * .12f, Chest.position.z), Turn, new Vector3(h * .2f * wide, h * .15f, h * .17f));
        Add("Camisa", Style.meshes.shirt, Pale, Chest, Chest.position + Vector3.up * h * .02f + Turn * Vector3.forward * h * .125f, Turn, Vector3.one * h * .12f);
    }

    public void Shoulders(float wide)
    {
        if (!Chest || !Head) return;
        float h = Height;
        Add("Ombros", Style.meshes.shoulders, Coat, Chest, new Vector3(Chest.position.x, Head.position.y - h * .2f, Chest.position.z), Turn, new Vector3(h * .3f * wide, h * .17f, h * .2f * wide));
    }

    /// <summary>In the right hand, pointing where the fingers point.</summary>
    public Transform InHand(string label, Mesh mesh, float size)
    {
        Transform hand = Bone("hand_r"), arm = Bone("lowerarm_r"); if (!hand || !arm) return null;
        Vector3 along = hand.position - arm.position; if (along.sqrMagnitude < .0001f) along = _owner.transform.forward;
        Vector3 up = Mathf.Abs(Vector3.Dot(along.normalized, Vector3.up)) > .9f ? _owner.transform.forward : Vector3.up;
        return Add(label, mesh, Coat, hand, hand.position + along.normalized * Height * .06f, Quaternion.LookRotation(along, up), Vector3.one * Height * size);
    }

    /// <summary>White point that stays visible in the dark: ember, fuse, lens. <paramref name="size"/> is its radius.</summary>
    public Transform Dot(string label, Transform bone, Vector3 position, float size) =>
        Add(label, Style.meshes.dot, Style.materials.white, bone, position, Quaternion.identity, Vector3.one * Height * size, false);
}
