using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TechGuy.Tests.Fluidity.EditMode
{
    /// <summary>Etapa 5d: an elite room keeps its elite and gets exactly five puppets at the drawn positions.</summary>
    public sealed class MaestroRoomPlanTests
    {
        [Test]
        public void EliteRoomBecomesTheMaestroAndFivePuppets()
        {
            var elite = new GameObject("Elite"); var common = new GameObject("Common"); var puppet = new GameObject("Puppet");
            try
            {
                var spawns = new[]
                {
                    new ManualEnemySpawn(common, new Vector3(1f, 0f, 0f), EnemyRank.Normal),
                    new ManualEnemySpawn(elite, Vector3.zero, EnemyRank.Elite),
                    new ManualEnemySpawn(common, new Vector3(-1f, 0f, 0f), EnemyRank.Normal),
                };
                var roster = MaestroRoomPlan.Apply(spawns, puppet);
                Assert.AreEqual(1 + MaestroOfPuppets.PuppetCount, roster.Count);
                Assert.AreSame(elite, roster[0].Prefab); Assert.AreEqual(EnemyRank.Elite, roster[0].Rank);
                Assert.IsTrue(roster.Skip(1).All(s => s.Prefab == puppet && s.Rank == EnemyRank.Normal));
                Assert.AreEqual(new Vector3(1f, 0f, 0f), roster[1].Offset, "Puppets stand where the commons were drawn.");
                Assert.IsNull(MaestroRoomPlan.Apply(new[] { spawns[0] }, puppet), "No elite, no change.");
            }
            finally { Object.DestroyImmediate(elite); Object.DestroyImmediate(common); Object.DestroyImmediate(puppet); }
        }
    }
}
