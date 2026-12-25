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
