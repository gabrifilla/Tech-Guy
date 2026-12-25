using System;
using UnityEngine;

/// <summary>Materials and pieces of the noir. Created and filled by NoirArtBuilder; its values are tuned in the assets themselves.</summary>
public sealed class NoirStyle : ScriptableObject
{
    public const string ResourcePath = "Noir/NoirStyle";

    [Serializable]
    public sealed class MaterialSet
    {
        [Header("Cenário")] public Material floor;
        public Material wall, iron, edge, white, window, windowLight, rain;
        [Header("Rua das salas sorteadas")] [Tooltip("Asfalto e calçada do outro lado, em volta das salas.")] public Material outside;
        [Tooltip("Piso da luta, um pouco mais claro que o das salas fixas. Vazio usa o piso comum.")] public Material pavement;
        [Tooltip("Piso dos corredores.")] public Material cobble, asphalt;
        [Tooltip("Cinzas chapados: guia, faixas, vitrines, toldos, letras.")] public Material tone;
        [Tooltip("Contorno do que fica fora da luta.")] public Material greyEdge;
        [Tooltip("Luz das vitrines e dos faróis no chão.")] public Material shopLight;
        [Header("Bar")] [Tooltip("Tábuas do piso.")] public Material planks;
        [Tooltip("Luz baixa das mesas, do lustre e da porta.")] public Material houseLight;
        [Tooltip("Nuvem de pó das batidas.")] public Material dust;
        [Tooltip("Chuva dos mapas com bar: não entra nele.")] public Material cityRain;
        [Header("Postes")] public Material pool;
        public Material cone, flash, bulb;
        [Tooltip("Marcas da luta no chão: vida e borda dos postes, janela do boss, fio de luz.")] public Material chance;
        [Header("Inimigos")] public Material coat;
        public Material pale;
        [Header("Tinta e perigo")] public Material drop;
        public Material stain, hazard, arc;
        [Tooltip("Aviso vermelho dentro do noir: linha e preenchimento.")] public Material warning, warningFill;
    }

    [Serializable]
    public sealed class MeshSet
    {
        [Tooltip("Quadrado de lado 2 no chão.")] public Mesh square;
        [Tooltip("Raio 1 no chão, altura 1.")] public Mesh cone;
        public Mesh post, lampHead, lampBulb, lampBroken;
        public Mesh hat, hatBand, skirt, collar, shirt, gun, eyes;
        public Mesh ratBody, ratTail;
        [Header("Silhuetas")] public Mesh shoulders;
        [Tooltip("Raio 1.")] public Mesh dot;
        public Mesh bowler, bowlerBand, beanie, beanieBand, cap, topHat, topHatBand;
        public Mesh scarf, cigar, rifle, drumGun, umbrella, umbrellaRibs, bomb, fuse, pole, hook;
        [Header("Bonde e letreiro")] public Mesh rail;
        public Mesh tunnel, tunnelEdge, tram, tramEdge, tramWindows;
        public Mesh signBase, signBaseEdge, signPost, signBoard, signFrame, signLetters;
        [Header("Carro, frente em +z, em metros")] public Mesh car;
        public Mesh carOutline, carTrim;
    }

    public MaterialSet materials = new MaterialSet();
    public MeshSet meshes = new MeshSet();
    [Tooltip("Volume global. Prefab porque o código do jogo não referencia o pacote de render.")] public GameObject atmosphere;

    [NonSerialized] private Material _spareChance;
    /// <summary>
    /// Material of the marks of the fight. In the Editor it also works before "Gerar arte" creates it; a build needs the asset.
    /// Null when the shader is missing.
    /// </summary>
    public Material Chance
    {
        get
        {
            if (materials.chance) return materials.chance;
            var shader = _spareChance ? null : Shader.Find("Tech Guy/Noir/Chance");
            if (shader) _spareChance = new Material(shader) { hideFlags = HideFlags.DontSave };
            return _spareChance;
        }
    }

    /// <summary>Null, with one warning in the Console, while the assets were not generated.</summary>
    public static NoirStyle Load()
    {
        var style = Resources.Load<NoirStyle>(ResourcePath);
        if (!style) Debug.LogWarning("Noir style is missing. Run Tech Guy/Noir/Gerar arte.");
        return style;
    }
}
