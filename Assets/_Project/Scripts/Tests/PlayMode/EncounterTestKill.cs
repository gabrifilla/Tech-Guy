using UnityEngine;

namespace TechGuy.Tests
{
    /// <summary>Kills a room's enemies from behind: the Guarda (Mirror) is immune from the front and can be in any room.</summary>
    internal static class EncounterTestKill
    {
        public static void All(ProgressionDirector director, PlayerActor player)
        {
            foreach (var enemy in director.GetComponentsInChildren<Actor>())
            {
                if (!enemy || enemy.IsDead) continue;
                Vector3 away = enemy.transform.position - player.transform.position; away.y = 0f;
                enemy.transform.rotation = Quaternion.LookRotation(away.sqrMagnitude > .01f ? away : Vector3.forward);
                enemy.TakeDamage(1000000f);
            }
        }
    }
}
