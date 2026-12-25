using System;
using System.Collections.Generic;
using UnityEngine;

public enum NoirLampState { Lit, Out, Burst }

/// <summary>A street lamp. In ordinary rooms it is only scenery; in a blackout room it is part of the light rule.</summary>
public interface INoirLamp
{
    Vector3 Position { get; }
    float LightRadius { get; }
    NoirLampState State { get; }
    /// <summary>0 = nobody is putting it out, 1 = about to go out.</summary>
    float DouseProgress { get; }
    event Action<INoirLamp> StateChanged;
    int MaxHits { get; }
    /// <summary>Points left before it bursts. Whole again only when the lamp is lit again or the fight starts over.</summary>
    int HitsLeft { get; }
    /// <summary>Points just taken. The blow that bursts it reports here too, before <see cref="StateChanged"/>.</summary>
    event Action<INoirLamp, int> Damaged;
    /// <summary>Progress of someone putting the lamp out. Only a lit lamp accepts it; reaching 1 puts it out.</summary>
    void SetDouseProgress(float progress);
}

/// <summary>Whose blow set off a piece of the scenery.</summary>
[Flags]
public enum NoirBlowSource
{
    None = 0,
    [InspectorName("Habilidade do Dante")] Skill = 1,
    [InspectorName("Golpe pesado de inimigo")] HeavyEnemy = 2,
    [InspectorName("Soco básico")] Basic = 4
}

/// <summary>A piece of the scenery that answers to blows. Each one decides which blows count.</summary>
public interface INoirStrikable
{
    void Blow(in GauntletStrikeArea area, NoirBlowSource source);
}

/// <summary>A lamp that Dante has just burst.</summary>
public readonly struct NoirFlash
{
    public readonly INoirLamp Lamp;
    public readonly Vector3 Center;
    public readonly float Radius;
    public NoirFlash(INoirLamp lamp, Vector3 center, float radius) { Lamp = lamp; Center = center; Radius = radius; }
}

/// <summary>Light of one room. Enemies and art only read it; the room owns it.</summary>
public interface INoirLight
{
    /// <summary>False in ordinary rooms and once the fight is decided: nobody hides and light exposes nobody.</summary>
    bool RuleActive { get; }
    IReadOnlyList<INoirLamp> Lamps { get; }
    /// <summary>Always true while the rule is off.</summary>
    bool IsLit(Vector3 position);
    /// <summary>Lit, with the rule on, and not the last lamp of a blackout room, which takes no damage.</summary>
    bool CanBurst(INoirLamp lamp);
    event Action<bool> RuleChanged;
    event Action<NoirFlash> Flashed;
}

/// <summary>Whether an enemy shows its whole body or only its eyes. Attack warnings never depend on this.</summary>
public interface INoirVisibility
{
    bool Revealed { get; }
    event Action<bool> RevealedChanged;
}
