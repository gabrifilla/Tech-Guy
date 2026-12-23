using UnityEngine;
using UnityEngine.Rendering;

/// <summary>PROVISIONAL spectral arms of the Asura Form prototype: transparent lines and spheres, no gameplay.</summary>
public sealed class AsuraFormArms : MonoBehaviour
{
    private const float PunchSeconds = .2f, WarningSeconds = 1.5f, Opacity = .42f;
    // Drawn before the enemy warnings (transparent queue, 3000), which therefore stay on top.
    private const int Queue = 2990;
    private static readonly Color Tint = new Color(1f, .42f, .12f, Opacity);

    private sealed class Arm
    {
        public Vector3 Shoulder, Rest, Target;
        public LineRenderer Line, Mark;
        public Transform Fist;
        public float Age = PunchSeconds;
        public float MarkRadius;
    }

    private readonly Arm[] _arms = new Arm[4];
    private Transform _owner;
    private Material _material;
    private int _next;
    private float _clock;

    public static AsuraFormArms Create(Transform owner)
    {
        var arms = new GameObject("Braços da Forma Asura (provisório)").AddComponent<AsuraFormArms>();
        arms._owner = owner; arms.Build();
        arms.gameObject.SetActive(false);
        return arms;
    }

    private void Build()
    {
        _material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Asura Form arms (owned)" };
        _material.SetFloat("_Surface", 1); _material.SetFloat("_ZWrite", 0); _material.SetFloat("_Cull", (float)CullMode.Off);
        _material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); _material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); _material.renderQueue = Queue;
        _material.SetColor("_BaseColor", Tint);
        for (int i = 0; i < _arms.Length; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f; bool high = i >= 2;
            var fist = GameObject.CreatePrimitive(PrimitiveType.Sphere); fist.name = "Punho";
            var collider = fist.GetComponent<Collider>(); collider.enabled = false; Destroy(collider);
            fist.transform.SetParent(transform, false); fist.transform.localScale = Vector3.one * .3f;
            var renderer = fist.GetComponent<MeshRenderer>(); renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            _arms[i] = new Arm
            {
                Shoulder = new Vector3(side * .22f, high ? 1.5f : 1.2f, -.12f),
                Rest = new Vector3(side * (high ? .85f : 1.05f), high ? 2.15f : 1.35f, high ? -.05f : .2f),
                Line = Stroke("Braço", 3, .15f, .1f), Mark = Stroke("Marca do golpe", 25, .05f, .05f), Fist = fist.transform
            };
        }
    }

    private LineRenderer Stroke(string label, int points, float start, float end)
    {
        var line = new GameObject(label).AddComponent<LineRenderer>(); line.transform.SetParent(transform, false);
        line.sharedMaterial = _material; line.useWorldSpace = true; line.positionCount = points;
        line.startWidth = start; line.endWidth = end; line.numCapVertices = 4; line.numCornerVertices = 4;
        line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false;
        return line;
    }

    /// <summary>Shows the arms; near the end of the time they blink.</summary>
    public void Present(bool visible, float remaining)
    {
        if (gameObject.activeSelf != visible)
        {
            gameObject.SetActive(visible);
            foreach (var arm in _arms) arm.Age = PunchSeconds;
            if (visible) Pose(0f);
        }
        if (!visible) return;
        var color = Tint;
        if (remaining > 0f && remaining < WarningSeconds) color.a *= .45f + .55f * Mathf.Abs(Mathf.Cos(remaining * Mathf.PI * 3f));
        _material.SetColor("_BaseColor", color);
    }

    internal void Punch(in GauntletStrike strike)
    {
        var arm = _arms[_next]; _next = (_next + 1) % _arms.Length;
        bool radial = strike.Shape == AreaHitShape.Sphere;
        arm.Target = strike.Origin + strike.Forward * (radial ? 0f : strike.Range * .8f); arm.Target.y = _owner.position.y + 1.05f;
        arm.MarkRadius = radial ? strike.SphereRadius : .32f;
        arm.Age = 0f;
    }

    private void LateUpdate() { if (_owner) Pose(Time.deltaTime); }

    private void Pose(float delta)
    {
        _clock += delta;
        for (int i = 0; i < _arms.Length; i++)
        {
            var arm = _arms[i];
            arm.Age = Mathf.Min(PunchSeconds, arm.Age + delta);
            float t = arm.Age / PunchSeconds;
            // Snaps out in the first third, then returns.
            float reach = t >= 1f ? 0f : t < .3f ? Mathf.Lerp(.6f, 1f, t / .3f) : 1f - (t - .3f) / .7f;
            Vector3 shoulder = _owner.TransformPoint(arm.Shoulder);
            Vector3 rest = _owner.TransformPoint(arm.Rest + Vector3.up * (Mathf.Sin(_clock * 3f + i * 1.7f) * .06f));
            Vector3 fist = Vector3.Lerp(rest, arm.Target, reach);
            Vector3 elbow = Vector3.Lerp(shoulder, fist, .5f) + Vector3.down * (.22f * (1f - reach));
            arm.Line.SetPosition(0, shoulder); arm.Line.SetPosition(1, elbow); arm.Line.SetPosition(2, fist);
            arm.Fist.position = fist;
            arm.Mark.enabled = t < 1f;
            if (!arm.Mark.enabled) continue;
            for (int p = 0; p < arm.Mark.positionCount; p++)
            {
                float angle = p * Mathf.PI * 2f / (arm.Mark.positionCount - 1);
                arm.Mark.SetPosition(p, arm.Target + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * arm.MarkRadius);
            }
        }
    }

    private void OnDestroy() { if (_material) Destroy(_material); }
}
