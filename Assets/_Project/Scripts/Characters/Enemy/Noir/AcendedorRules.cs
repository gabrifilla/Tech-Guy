using UnityEngine;

/// <summary>Scene-free decisions of O Acendedor.</summary>
public static class AcendedorRules
{
    /// <summary>
    /// A burst lamp brings him to his knees when no control is running, the guard after a posture break is over and the last
    /// window is long gone. The lamp he is putting out skips that last wait, never the others.
    /// </summary>
    public static bool OpensWindow(float now, float cooldownUntil, float guardUntil, bool dousedLamp, bool kneeling, bool controlLocked) =>
        !kneeling && !controlLocked && now >= guardUntil && (dousedLamp || now >= cooldownUntil);

    /// <summary>He stands in the circle of light of a lamp. Heights do not count.</summary>
    public static bool InsideLight(Vector3 boss, Vector3 lamp, float lightRadius, float margin) =>
        NoirEnemyRules.FlatDistance(boss, lamp) <= lightRadius + margin;

    /// <summary>Any combo but the last one. <paramref name="roll"/> in [0, 1).</summary>
    public static int NextCombo(int last, int count, float roll)
    {
        if (count <= 1) return 0;
        bool avoid = last >= 0 && last < count;
        int options = avoid ? count - 1 : count;
        int pick = Mathf.Clamp((int)(roll * options), 0, options - 1);
        return avoid && pick >= last ? pick + 1 : pick;
    }

    /// <summary>The combo whose opener reaches farthest, used when Dante kept away for too long.</summary>
    public static int LongestOpener(AcendedorCombo[] combos)
    {
        int best = 0; float reach = -1f;
        for (int i = 0; i < combos.Length; i++)
        {
            if (combos[i].strikes.Length == 0) continue;
            var opener = combos[i].strikes[0];
            float total = opener.reach + (opener.shape == EnemyAttackShape.Circle ? opener.castDistance : 0f);
            if (total > reach) { reach = total; best = i; }
        }
        return best;
    }

    public static EnemyAttackArea Area(AcendedorStrike strike, Vector3 origin, Vector3 target)
    {
        Vector3 forward = target - origin; forward.y = 0f;
        float distance = forward.magnitude;
        forward = distance > .01f ? forward / distance : Vector3.forward;
        Vector3 center = strike.shape == EnemyAttackShape.Circle
            ? origin + forward * Mathf.Min(distance, strike.castDistance) : origin;
        return new EnemyAttackArea(strike.shape, center, forward, strike.reach, strike.width, angle: strike.angle);
    }
}
