/// <summary>
/// Player mana is switched off in the game since 11/11/2026 (CombatBalanceConfig.playerManaEnabled = false), but the mana
/// system still exists and is to be revisited. MetaProgressTestIsolation, the only assembly-wide SetUpFixture, turns it back
/// on for every PlayMode test, so the existing mana contracts keep being exercised. Tests about the switched-off game state clear the
/// override themselves (see PlayerManaSwitchPlayModeTests).
/// </summary>
public static class ManaSystemTestDefaults
{
    public static void EnableManaForTests() => PlayerActor.ManaEnabledOverride = true;
    public static void RestoreGameDefault() => PlayerActor.ManaEnabledOverride = null;
}
