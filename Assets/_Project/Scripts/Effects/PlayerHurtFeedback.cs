using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// What is seen when Dante loses life: the body flashes and gives way, scales chip off on the side of the blow and that
/// side of the screen turns red. Presentation only: root, movement, attack and camera are never touched. The player adds
/// it to himself, so it works in every scene. Blocked hits, life spent on purpose and healing never get here.
/// </summary>
[DefaultExecutionOrder(650)] // After the pose of the frame is final and after Ico's scales read the hand.
[DisallowMultipleComponent]
public sealed class PlayerHurtFeedback : MonoBehaviour
{
    private const float NearReach = 4f, FarReach = 16f, TinyReach = 3.5f;
    private const float ChestHeight = 1.15f, StarSeconds = .2f;
    private static readonly int BaseId = Shader.PropertyToID("_BaseColor"), EmissionId = Shader.PropertyToID("_EmissionColor"), EmissionMapId = Shader.PropertyToID("_EmissionMap"),
        LineId = Shader.PropertyToID("_OutlineColor"), WidthId = Shader.PropertyToID("_OutlineWidth"), LookId = Shader.PropertyToID("_Look");

    [Header("Corpo")]
    [SerializeField, Range(0f, 2f), Tooltip("Branco somado ao corpo no golpe forte.")] private float _white = 1.15f;
    [SerializeField, Min(1f), Tooltip("Vezes a cor do corpo logo depois do branco.")] private float _bright = 1.35f;
    [SerializeField] private Color _line = new Color(1f, .1f, .14f);
    [SerializeField, Range(0f, .08f), Tooltip("Metros a mais no contorno durante o clarão.")] private float _lineWidth = .025f;
    [SerializeField, Range(0f, .5f), Tooltip("Metros que o corpo cede. Só desenho.")] private float _push = .15f;
    [SerializeField, Range(0f, 45f), Tooltip("Graus que o tronco dobra para longe do golpe.")] private float _tilt = 18f;
    [Header("Contato")]
    [SerializeField, Min(0f)] private float _lightStar = .34f;
    [SerializeField, Min(0f)] private float _heavyStar = .66f;
    [SerializeField, Min(0)] private int _lightChips = 4;
    [SerializeField, Min(0)] private int _heavyChips = 12;
    [Header("Pausa de impacto")]
    [SerializeField, Range(0f, .1f), Tooltip("Só em golpe que tira 8% da vida ou mais. 0 desliga.")] private float _hitStop = .045f;

    private readonly PlayerHurtModel _model = new PlayerHurtModel();
    private readonly List<SkinnedMeshRenderer> _body = new List<SkinnedMeshRenderer>();
    private readonly List<Material> _materials = new List<Material>();
    private readonly Collider[] _near = new Collider[256];
    private readonly Matrix4x4[] _starMatrix = new Matrix4x4[1];
    private readonly Vector4[] _starLook = new Vector4[1];
    private MaterialPropertyBlock _block, _starBlock;
    private PlayerActor _player;
    private Transform _hips, _spine;
    private Vector3 _hipsRest, _hipsMoved, _away, _starOffset;
    private Quaternion _spineRest, _spineMoved;
    private float _flashAge = float.MaxValue, _poseAge = float.MaxValue, _edgeAge = float.MaxValue, _starAge = float.MaxValue;
    private float _power, _starRadius, _starTurn;
    private bool _lit, _displaced;
    private PlayerHurtEdge _edge;
    private Mesh _starMesh;
    private Material _starMaterial;
    private Camera _camera;

    public static PlayerHurtFeedback Ensure(PlayerActor player) =>
        player.TryGetComponent(out PlayerHurtFeedback feedback) ? feedback : player.gameObject.AddComponent<PlayerHurtFeedback>();

    private void Awake()
    {
        _block = new MaterialPropertyBlock(); _starBlock = new MaterialPropertyBlock(); _player = GetComponent<PlayerActor>();
        if (!TryGetComponent(out Animator animator) || !animator.isHuman) return;
        _hips = animator.GetBoneTransform(HumanBodyBones.Hips); _spine = animator.GetBoneTransform(HumanBodyBones.Spine);
    }

    private void OnEnable()
    {
        if (_player) { _player.DamageReceived += OnHurt; _player.Died += OnDied; }
        RenderPipelineManager.endCameraRendering += OnRendered;
    }

    private void OnDisable()
    {
        if (_player) { _player.DamageReceived -= OnHurt; _player.Died -= OnDied; }
        RenderPipelineManager.endCameraRendering -= OnRendered;
        Clear();
    }

    private void OnDestroy()
    {
        if (_edge) _edge.Remove();
        if (_starMesh) Destroy(_starMesh);
        if (_starMaterial) Destroy(_starMaterial);
    }

    private void OnDied(Actor _) => Clear();

    private void Clear()
    {
        Restore(); Unlight(); _model.Reset();
        _flashAge = _poseAge = _edgeAge = _starAge = float.MaxValue;
        if (_edge) _edge.Fade(0f);
    }

    // ------------------------------------------------------------------ the hit

    private void OnHurt(Actor _, float lost)
    {
        float share = lost / Mathf.Max(1f, _player.maxHealth);
        if (!_model.TryAnswer(Time.time, share, out float power)) return;
        _power = power;
        Vector3 toward = Toward(share); // Zero: nobody to point at.
        _away = toward == Vector3.zero ? -Flat(transform.forward, Vector3.forward) : -toward;
        Unlight(); GetComponentsInChildren(true, _body);
        _flashAge = _poseAge = _edgeAge = 0f; _camera = Camera.main;
        Burst(toward);
        if (!_edge) _edge = PlayerHurtEdge.Create();
        _edge.Show(OnScreen(toward), PlayerHurtModel.EdgeStrength(power, _player.health / Mathf.Max(1f, _player.maxHealth)));
        if (share >= PlayerHurtModel.HeavyShare && _player.health > 0f) _player.HoldForHurt(_hitStop);
    }

    /// <summary>Flat direction to whoever hit: the origin given with the damage, or the closest enemy, preferring one turned to him.</summary>
    private Vector3 Toward(float share)
    {
        if (_player.PublishedDamageOrigin is Vector3 origin) return Flat(origin - transform.position, Vector3.zero);
        if (EnvironmentDamage.IsBeingReported(_player)) return Vector3.zero;
        // A tiny loss with nobody beside him is the floor.
        if (PlayerHurtModel.IsTiny(share)) return Closest(TinyReach);
        Vector3 found = Closest(NearReach);
        return found != Vector3.zero ? found : Closest(FarReach);
    }

    private Vector3 Closest(float radius)
    {
        int count = Physics.OverlapSphereNonAlloc(transform.position, radius, _near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        Vector3 best = Vector3.zero; float least = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var enemy = _near[i].GetComponentInParent<Actor>(); _near[i] = null;
            if (!enemy || enemy.IsDead || enemy.Affiliation != CombatAffiliation.Enemy) continue;
            Vector3 way = enemy.transform.position - transform.position; way.y = 0f;
            float distance = way.magnitude; if (distance < .01f) continue;
            float score = distance * (Vector3.Dot(enemy.transform.forward, -way / distance) > .3f ? 1f : 1.8f);
            if (score < least) { least = score; best = way / distance; }
        }
        return best;
    }

    private static Vector3 Flat(Vector3 way, Vector3 otherwise) { way.y = 0f; return way.sqrMagnitude > .0001f ? way.normalized : otherwise; }

    private Vector2 OnScreen(Vector3 toward)
    {
        if (toward == Vector3.zero || !_camera) return Vector2.zero;
        Transform view = _camera.transform;
        return new Vector2(Vector3.Dot(toward, Flat(view.right, Vector3.right)), Vector3.Dot(toward, Flat(view.forward, Vector3.forward)));
    }

    // ------------------------------------------------------------------ contact

    private void Burst(Vector3 toward)
    {
        Vector3 offset = Vector3.up * ChestHeight + toward * .35f;
        var look = IcoScaleLook.Load(); if (!look || !look.scaleShader) return;
        if (!_starMaterial)
        {
            // Same drawing as the star of his own punches, in red: blue is a hit given, red is a hit taken.
            _starMaterial = new Material(look.scaleShader) { name = "Hurt star (owned)", enableInstancing = true, hideFlags = HideFlags.DontSave };
            look.Apply(_starMaterial); _starMaterial.SetColor("_Star", _line); _starMaterial.SetColor("_Core", new Color(1.5f, 1.2f, 1.2f));
            _starMesh = IcoScaleMeshes.Build(IcoShape.Star);
        }
        _starOffset = offset; _starAge = .035f; _starRadius = Mathf.Lerp(_lightStar, _heavyStar, _power); _starTurn = Random.Range(-20f, 20f);
        if (WearsIco()) Chips(transform.position + offset, toward, look);
    }

    // Same reading as DanteVisual: whoever hides the model in his hand also says that Ico is not there yet.
    private bool WearsIco()
    {
        var glove = _player.HandTransform ? _player.HandTransform.GetComponentInChildren<IcoGauntletGlow>() : null;
        var model = glove ? glove.GetComponentInChildren<Renderer>(true) : null;
        return model && model.enabled;
    }

    private void Chips(Vector3 from, Vector3 toward, IcoScaleLook look)
    {
        var field = IcoScaleField.Ensure(gameObject, _player.HandTransform); if (!field) return;
        int count = Mathf.RoundToInt(Mathf.Lerp(_lightChips, _heavyChips, _power));
        Vector3 outward = toward == Vector3.zero ? field.TowardsCamera : toward, side = Vector3.Cross(Vector3.up, outward);
        for (int i = 0; i < count; i++)
        {
            Vector3 way = (outward * field.Range(.15f, .8f) + side * field.Range(-1f, 1f) + Vector3.up * field.Range(.15f, .9f)).normalized;
            float size = field.Range(.7f, 1.15f) * Mathf.Lerp(.75f, 1.1f, _power);
            field.Add(new IcoPiece
            {
                Shape = IcoShape.Scale, Exit = IcoExit.Fall, Tone = i % 3 == 0 ? IcoTone.Bright : IcoTone.Main, Position = from + way * .12f,
                Rotation = Quaternion.LookRotation(way, field.CameraNormal), Size = new Vector3(.17f, .07f, .36f) * size, Velocity = way * (look.shardSpeed * field.Range(.45f, .85f)),
                Age = .03f, Grow = .03f, Leave = field.Range(.32f, .5f), Flash = .5f
            });
        }
    }

    private void DrawStar()
    {
        if (!_camera || !_starMaterial) return;
        float size = _starRadius * IcoScaleField.Pop(Mathf.Clamp01(_starAge / .06f), 4f) * (1f - Mathf.Clamp01((_starAge - .11f) / (StarSeconds - .11f)));
        if (size <= .001f) return;
        Transform view = _camera.transform; Vector3 at = transform.position + _starOffset - view.forward * .45f;
        _starMatrix[0] = Matrix4x4.TRS(at, view.rotation * Quaternion.Euler(0f, 0f, _starTurn), new Vector3(size, size, 1f));
        _starLook[0] = new Vector4(0f, 0f, 1f, 0f); _starBlock.SetVectorArray(LookId, _starLook);
        var parameters = new RenderParams(_starMaterial)
        {
            camera = _camera, layer = gameObject.layer, worldBounds = new Bounds(at, Vector3.one * 4f), matProps = _starBlock,
            shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false
        };
        Graphics.RenderMeshInstanced(parameters, _starMesh, 0, _starMatrix, 1);
    }

    // ------------------------------------------------------------------ every frame

    // Everything is drawn at its age before it advances, so the frame of the hit is the strongest one.
    private void LateUpdate()
    {
        Restore();
        float delta = Time.deltaTime;
        if (_flashAge < PlayerHurtModel.FlashSeconds) { Light(); _flashAge += delta; } else if (_lit) Unlight();
        if (_poseAge < PlayerHurtModel.PoseSeconds) { Bend(PlayerHurtModel.Pose(_poseAge) * _power); _poseAge += delta; }
        if (_starAge < StarSeconds) { DrawStar(); _starAge += delta; }
        if (_edgeAge <= PlayerHurtModel.EdgeSeconds)
        {
            _edge.Fade(PlayerHurtModel.Edge(_edgeAge)); _edgeAge += delta;
            if (_edgeAge > PlayerHurtModel.EdgeSeconds) _edge.Fade(0f);
        }
    }

    // Written per material and not per renderer: that one wins while it exists, and what others wrote on the renderer
    // (the noir look, Ico's glow) is still there, up to date, when it is taken away.
    private void Light()
    {
        _lit = true;
        bool white = _flashAge < PlayerHurtModel.WhiteSeconds; float back = PlayerHurtModel.Recovery(_flashAge), strength = Mathf.Lerp(.6f, 1f, _power);
        foreach (var renderer in _body)
        {
            if (!renderer) continue;
            renderer.GetSharedMaterials(_materials);
            for (int i = 0; i < _materials.Count; i++)
            {
                var material = _materials[i]; if (!material || !material.HasProperty(BaseId)) continue;
                renderer.GetPropertyBlock(_block);
                if (white && material.HasProperty(EmissionMapId))
                { _block.SetTexture(EmissionMapId, Texture2D.whiteTexture); _block.SetVector(EmissionId, new Vector4(1f, .93f, .93f, 1f) * (_white * strength)); }
                else _block.SetColor(BaseId, Now(material, BaseId) * Mathf.Lerp(1f, _bright, back * strength));
                if (material.HasProperty(WidthId) && material.HasProperty(LineId))
                {
                    float width = _block.HasFloat(WidthId) ? _block.GetFloat(WidthId) : material.GetFloat(WidthId);
                    _block.SetColor(LineId, Color.Lerp(Now(material, LineId), _line, back)); _block.SetFloat(WidthId, width + _lineWidth * back * strength);
                }
                renderer.SetPropertyBlock(_block, i);
            }
        }
    }

    // Always as Color: a block converts on the way in and back on the way out, while GetVector hands over the converted value
    // and writing that again converts it twice.
    private Color Now(Material material, int id) => _block.HasProperty(id) ? _block.GetColor(id) : material.GetColor(id);

    private void Unlight()
    {
        if (_lit)
            foreach (var renderer in _body)
            {
                if (!renderer) continue;
                renderer.GetSharedMaterials(_materials);
                for (int i = 0; i < _materials.Count; i++) renderer.SetPropertyBlock(null, i);
            }
        _lit = false; _body.Clear();
    }

    // Only the skeleton, only while the frame is drawn: hitboxes on the hand and the next pose never see it.
    private void Bend(float amount)
    {
        if (!_hips || !_spine) return;
        _hipsRest = _hips.localPosition; _spineRest = _spine.localRotation;
        _hips.position += _away * (_push * amount);
        _spine.rotation = Quaternion.AngleAxis(_tilt * amount, Vector3.Cross(Vector3.up, _away)) * _spine.rotation;
        _hipsMoved = _hips.localPosition; _spineMoved = _spine.localRotation; _displaced = true;
    }

    private void OnRendered(ScriptableRenderContext context, Camera rendered) { if (_displaced && rendered == _camera) Restore(); }

    private void Restore()
    {
        if (!_displaced) return;
        _displaced = false;
        // Whoever posed the bone in between keeps its pose.
        if (_hips && _hips.localPosition == _hipsMoved) _hips.localPosition = _hipsRest;
        if (_spine && _spine.localRotation == _spineMoved) _spine.localRotation = _spineRest;
    }
}
