using System;
using UnityEngine;

/// <summary>Materials of the "Núcleo do Servidor" language. Magenta is only for what is corrupted; amber stays out: it means danger.</summary>
[Serializable]
public sealed class ServerCorePalette
{
    [Tooltip("Piso, do valor médio ao mais claro.")] public Material FloorA;
    public Material FloorB, FloorC, Slab;
    [Tooltip("Miolo das salas de luta: mais claro, para os inimigos escuros se destacarem.")] public Material FloorFight;
    public Material Rack, Blade, Trim, Cable, Tower;
    public Material Cyan, CyanDim, Magenta, MagentaDark, Core, CoreInner;
    [Tooltip("Faixa elétrica (perigo de chão).")] public Material Strip;
    public Material Arc;
    [Tooltip("Portão fechado: folha de energia vazada.")] public Material Barrier;

    public bool IsComplete => FloorA && FloorB && FloorC && FloorFight && Slab && Rack && Blade && Trim && Cable && Tower && Cyan && CyanDim &&
        Magenta && MagentaDark && Core && CoreInner && Strip && Arc && Barrier;
}

/// <summary>Look of a universe built at run time by <see cref="ServerCoreRoomArt"/>: materials, light, fog and post-processing.</summary>
[CreateAssetMenu(menuName = "Tech Guy/Arte/Estilo Núcleo do Servidor")]
public sealed class ServerCoreStyle : ScriptableObject
{
    [SerializeField] private ServerCorePalette _materials = new ServerCorePalette();
    [Tooltip("Prefab com o Volume global (perfil Atmosfera). Prefab porque o código do jogo não referencia o pacote de render.")]
    [SerializeField] private GameObject _atmosphere;
    [Header("Luz principal")]
    [SerializeField] private Vector3 _keyAngles = new Vector3(52, -38, 0);
    [SerializeField] private Color _keyColor = new Color(.66f, .88f, 1f);
    [SerializeField, Min(0)] private float _keyIntensity = 1.05f;
    [SerializeField, Range(0, 1)] private float _keyShadow = .85f;
    [Header("Luz de recorte (rasante, do lado oposto à principal: contorna personagens e não toca o piso)")]
    [SerializeField] private Vector3 _rimAngles = new Vector3(19, 112, 0);
    [SerializeField] private Color _rimColor = new Color(.6f, .9f, 1f);
    [SerializeField, Min(0)] private float _rimIntensity = 7f;
    [Header("Ambiente")]
    [SerializeField] private Color _sky = new Color(.26f, .38f, .5f);
    [SerializeField] private Color _equator = new Color(.1f, .17f, .24f);
    [SerializeField] private Color _ground = new Color(.02f, .05f, .08f);
    [SerializeField] private Color _fog = new Color(.015f, .024f, .043f);
    [SerializeField] private Vector2 _fogRange = new Vector2(31, 74);

    public ServerCorePalette Materials => _materials;
    public GameObject Atmosphere => _atmosphere;
    public Vector3 KeyAngles => _keyAngles;
    public Color KeyColor => _keyColor;
    public float KeyIntensity => _keyIntensity;
    public float KeyShadow => _keyShadow;
    public Vector3 RimAngles => _rimAngles;
    public Color RimColor => _rimColor;
    public float RimIntensity => _rimIntensity;
    public Color Sky => _sky;
    public Color Equator => _equator;
    public Color Ground => _ground;
    public Color Fog => _fog;
    public Vector2 FogRange => _fogRange;
    public bool IsComplete => _materials != null && _materials.IsComplete && _atmosphere;
}
