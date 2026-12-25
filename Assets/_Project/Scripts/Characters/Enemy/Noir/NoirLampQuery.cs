using UnityEngine;

/// <summary>Read-only questions about the lamps of a room, without allocation.</summary>
public static class NoirLampQuery
{
    /// <summary>False when there is no light or its owner was destroyed.</summary>
    public static bool Alive(object owned) => owned != null && !(owned is Object unity && !unity);

    public static bool IsLit(INoirLamp lamp) => Alive(lamp) && lamp.State == NoirLampState.Lit;

    public static int CountLit(INoirLight light)
    {
        if (!Alive(light)) return 0;
        int lit = 0;
        for (int i = 0; i < light.Lamps.Count; i++) if (IsLit(light.Lamps[i])) lit++;
        return lit;
    }

    /// <summary>Nearest lit lamp that may be put out, or null: the last lit one is never put out.</summary>
    public static INoirLamp NearestToDouse(INoirLight light, Vector3 position)
    {
        if (CountLit(light) <= 1) return null;
        INoirLamp nearest = null; float best = float.PositiveInfinity;
        for (int i = 0; i < light.Lamps.Count; i++)
        {
            var lamp = light.Lamps[i];
            if (!IsLit(lamp)) continue;
            float distance = NoirEnemyRules.FlatDistance(lamp.Position, position);
            if (distance < best) { best = distance; nearest = lamp; }
        }
        return nearest;
    }

    /// <summary>A lamp being put out may go on only while it is lit and is not the last one.</summary>
    public static bool MayKeepDousing(INoirLight light, INoirLamp lamp) => IsLit(lamp) && CountLit(light) > 1;
}
