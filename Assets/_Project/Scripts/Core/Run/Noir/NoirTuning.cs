using System;
using UnityEngine;

public enum NoirRoomKind { Ordinary, Blackout, Boss }
public enum NoirEnemyRole { Common, LampHelper, Boss }

/// <summary>How many points a street lamp takes and how many each blow of Dante removes.</summary>
[Serializable]
public sealed class NoirLampHits
{
    public const int Default = 3;
    [Tooltip("Vida do poste.")]
    [Min(1)] public int max = Default;
    [Tooltip("Pontos que cada soco básico tira.")]
    [Min(0)] public int basic = 1;
    [Tooltip("Pontos que cada uso de Q, E ou R tira.")]
    [Min(0)] public int skill = 2;
    [Min(0)] public int asura = 3;
}

/// <summary>One room of the noir, in metres from its centre (z grows towards the exit). A new room is a new entry of the list.</summary>
[Serializable]
public sealed class NoirRoomData
{
    [Serializable] public struct EnemyGroup { public GameObject prefab; public NoirEnemyRole role; public Vector3[] spots; }
    [Serializable] public struct Puddle { public Vector3 point; public float yaw, width, length, startOffset; }
    /// <summary>Tram, along its local z: the way back is the same track turned 180 degrees. Its own clock, or 0 for the general one.</summary>
    [Serializable] public struct Track { public Vector3 point; public float yaw, length, firstWarning, interval; }
    /// <summary>Base of the sign and centre of the fall from it.</summary>
    [Serializable] public struct Sign { public Vector3 point, landing; }
    /// <summary>The yaw is only used by the drawn rooms.</summary>
    [Serializable] public struct Cover { public Vector3 point; public Vector3 size; public float yaw; }

    /// <summary>A piece that stands on the floor: middle of its foot, local z = its front, size as width, height and depth.</summary>
    [Serializable] public struct Piece { public Vector3 point; public float yaw; public Vector3 size; }
    /// <summary>Inside of the bar. The colliders of the counter and the stage are the whole piece: nobody walks behind the counter.</summary>
    [Serializable] public sealed class Bar
    {
        [Tooltip("Balcão e estante num bloco só, de costas para a parede.")] public Piece counter;
        [Tooltip("Largura 0 quando não coube.")] public Piece stage;
        public Piece[] tables = Array.Empty<Piece>();
        [Tooltip("Uma por porta da sala, na ordem dela, no lugar exato do portão; z local aponta para dentro.")] public Piece[] doors = Array.Empty<Piece>();
        [Tooltip("Pé = centro da queda; largura = diâmetro do perigo; altura = de onde ele pende.")] public Piece chandelier;
        [Tooltip("z local aponta para o lustre.")] public Piece winch;
        public bool HasStage => stage.size.x > 0f;
    }

    public string name = "Sala";
    public NoirRoomKind kind;
    public Vector2 size = new Vector2(30f, 24f);
    [Tooltip("Só valem como luz na sala de blecaute; na comum são cenário.")]
    public Vector3[] lamps = Array.Empty<Vector3>();
    [Header("Perigos: no máximo um tipo por sala comum, nenhum nas outras")]
    public Puddle[] puddles = Array.Empty<Puddle>();
    public Track[] trams = Array.Empty<Track>();
    public Sign[] signs = Array.Empty<Sign>();
    public Cover[] covers = Array.Empty<Cover>();
    public EnemyGroup[] enemies = Array.Empty<EnemyGroup>();
    // Only the drawn rooms fill these; they are never saved in the asset.
    /// <summary>Null when the room is not a bar.</summary>
    [NonSerialized] public Bar bar;
    [NonSerialized] public Vector3[] hydrants = Array.Empty<Vector3>();
    /// <summary>Where each car stands before it is struck; it slides along its local z.</summary>
    [NonSerialized] public Piece[] cars = Array.Empty<Piece>();
}

/// <summary>Numbers shared by what Dante can bring down or push in a drawn room.</summary>
[Serializable]
public abstract class NoirPropTuning
{
    [Tooltip("Aviso em listras preto e branco, em segundos.")]
    [Min(.1f)] public float warning = 1f;
    [Tooltip("Folga em volta do ponto que se golpeia.")]
    [Min(0f)] public float strikeReach = .5f;
    [Min(0f)] public float playerDamage = 40f;
    [Min(0f)] public float enemyDamage = 120f;
    [Tooltip("Fração do dano em elites e boss.")]
    [Range(0f, 1f)] public float toughShare = .4f;
}

[Serializable]
public sealed class NoirChandelierTuning : NoirPropTuning
{
    [Min(.5f)] public float radius = 2.6f;
}

[Serializable]
public sealed class NoirHydrantTuning : NoirPropTuning
{
    [Min(.5f)] public float radius = 3f;
    [Tooltip("Metros que o jato joga cada um para longe. Quem resiste a arremesso anda menos; boss não anda.")]
    [Min(0f)] public float push = 3f;
    [Min(.01f)] public float pushSeconds = .3f;
    [Min(0f)] public float puddleSeconds = 8f;
    [Tooltip("Fração da velocidade perdida dentro da poça.")]
    [Range(0f, .9f)] public float slow = .35f;
    public NoirHydrantTuning() { warning = .8f; playerDamage = 10f; enemyDamage = 30f; }
}

[Serializable]
public sealed class NoirCarTuning : NoirPropTuning
{
    [Tooltip("Largura, altura e comprimento.")]
    public Vector3 size = new Vector3(1.8f, 1.55f, 4.6f);
    [Tooltip("Largura e comprimento da faixa ferida. O carro anda o comprimento dela.")]
    public Vector2 lane = new Vector2(2.3f, 7.3f);
    [Min(.05f)] public float slideSeconds = .6f;
    [Tooltip("Metros além da borda da faixa em que o empurrão para.")]
    [Min(0f)] public float pushMargin = 1.1f;
    [Min(.01f)] public float pushSeconds = .24f;
    public NoirCarTuning() { warning = .7f; strikeReach = .9f; }
}

/// <summary>
/// Every provisional number of the noir rooms. Enemies are read when a room starts and the numbers of the light when the
/// Play does; size, lamps, puddles, tracks, covers and the number of rooms are built into the scene, so they need "Reconstruir cena".
/// </summary>
public sealed class NoirTuning : ScriptableObject
{
    [Header("Luz")]
    [Tooltip("Exige reconstruir a cena.")]
    [Min(.1f)] public float lampRadius = 3.5f;
    [Min(.1f)] public float flashRadius = 4f;
    [Tooltip("Folga em volta do poste para a área do golpe alcançá-lo.")]
    [Min(0f)] public float lampReach = .35f;
    [Tooltip("Cada uso de habilidade tira vida de no máximo um poste. Impactos do mesmo golpe com menos que isto entre eles, em segundos, são a mesma execução.")]
    [Min(0f)] public float sameSkillGap = .6f;
    [Tooltip("Postes das salas de blecaute.")]
    public NoirLampHits lampHits = new NoirLampHits();
    [Tooltip("Com este número de inimigos vivos a cidade inteira acende.")]
    [Min(0)] public int enemiesLeftToRelight = 2;
    [Min(0f)] public float blackoutSeconds = .6f;
    [Min(0f)] public float relightSeconds = 1.2f;

    [Header("Luz na arena do boss")]
    [Tooltip("Postes da arena: mais vida, para derrubar o boss exigir trabalho.")]
    public NoirLampHits bossLampHits = new NoirLampHits { max = 6 };
    [Tooltip("Só o tamanho do clarão na tela. O Acendedor cai pela luz do poste (AcendedorSettings).")]
    [Min(1f)] public float bossFlashRadius = 60f;
    [Tooltip("Segundos para um poste estourado ou apagado acender de novo.")]
    [Min(.1f)] public float bossRelightSeconds = 15f;

    [Header("Perigos")]
    public NoirTramTuning tram = new NoirTramTuning();
    public NoirSignTuning sign = new NoirSignTuning();

    [Header("Interações das salas sorteadas")]
    [Tooltip("Quem aciona letreiro, lustre, hidrante e carro. Golpe pesado de inimigo = pancada e pisão do Pesado. Na cena de teste fixa o letreiro continua só com habilidade.")]
    public NoirBlowSource triggeredBy = NoirBlowSource.Skill | NoirBlowSource.HeavyEnemy;
    [Tooltip("Fração das salas elegíveis que ganha uma interação. Cada caminho tenta ter pelo menos duas.")]
    [Range(0f, 1f)] public float interactionShare = .5f;
    public NoirChandelierTuning chandelier = new NoirChandelierTuning();
    public NoirHydrantTuning hydrant = new NoirHydrantTuning();
    public NoirCarTuning car = new NoirCarTuning();

    [Header("Luta")]
    [Min(1)] public int meleeAtOnce = 3;
    [Tooltip("Exposição, clarão e atiradores. Vazio usa os números padrão.")]
    public NoirEnemySettings enemySettings;
    public AcendedorSettings bossSettings;
    [Tooltip("Metros depois da porta para a sala começar e fechar atrás de Dante.")]
    [Min(.5f)] public float entranceDepth = 2.5f;

    [Header("Planta (exige reconstruir a cena)")]
    [Min(2f)] public float doorWidth = 5f;
    [Min(1f)] public float passageLength = 6f;

    [Header("Salas, na ordem")]
    public NoirRoomData[] rooms = Array.Empty<NoirRoomData>();
}
