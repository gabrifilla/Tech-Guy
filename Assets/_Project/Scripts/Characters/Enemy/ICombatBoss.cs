/// <summary>A boss with its own brain. The reaction controller only needs to cut whatever it is doing.</summary>
public interface ICombatBoss
{
    void InterruptAttack();
}
