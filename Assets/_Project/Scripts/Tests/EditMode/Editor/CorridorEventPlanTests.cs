using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TechGuy.Tests.Fluidity.EditMode
{
    /// <summary>Etapa 5c: corridor events are seeded, frequent but not everywhere, varied and capped.</summary>
    public sealed class CorridorEventPlanTests
    {
        [Test]
        public void PlanIsSeededVariedAndCapped()
        {
            var definition = FluidityRouteTestFactory.Create();
            try
            {
                Assert.IsTrue(ManualRouteValidator.TrySnapshot(definition, Resources.Load<WeaponScript>(WeaponLoadout.ResourcePaths[0]),
                    out var source, out string error), error);
                int edges = 0, events = 0;
                var kinds = new System.Collections.Generic.HashSet<CorridorEventKind>();
                for (ulong seed = 1; seed <= 60; seed++)
                {
                    var route = ManualRunRandomizer.Generate(source, seed, Array.Empty<GameObject>());
                    var plan = CorridorEventPlan.Plan(route);
                    CollectionAssert.AreEquivalent(plan, CorridorEventPlan.Plan(route), "Same route, same events.");
                    edges += route.Connections.Count; events += plan.Count;
                    Assert.LessOrEqual(plan.Values.Count(k => k == CorridorEventKind.DanteMemory), CorridorEventPlan.MaxMemories);
                    Assert.LessOrEqual(plan.Values.Count(k => k == CorridorEventKind.RepairPoint), CorridorEventPlan.MaxRepairs);
                    if (plan.Count > 0 && plan.Values.Any(k => k != CorridorEventKind.RepairPoint && k != CorridorEventKind.CorruptBargain))
                        Assert.GreaterOrEqual(plan.Values.Count(k => k == CorridorEventKind.DanteMemory), 1, "A run with events tells a memory.");
                    var ordered = route.Connections.OrderBy(e => e.Id).Select(e => e.Id).ToList();
                    for (int i = 1; i < ordered.Count; i++)
                        if (plan.TryGetValue(ordered[i - 1], out var a) && plan.TryGetValue(ordered[i], out var b) && a != CorridorEventKind.DanteMemory)
                            Assert.AreNotEqual(a, b, "Never the same event twice in a row.");
                    foreach (var kind in plan.Values) kinds.Add(kind);
                }
                float share = events / (float)edges;
                Assert.That(share, Is.InRange(.45f, .75f), "About 60% of corridors have something.");
                Assert.AreEqual(4, kinds.Count, "All four kinds show up across seeds.");
            }
            finally { UnityEngine.Object.DestroyImmediate(definition); }
        }

        [Test]
        public void AnchorStandsInTheLongestSegment()
        {
            var points = new[] { Vector3.zero, new Vector3(0f, 0f, 2f), new Vector3(10f, 0f, 2f) };
            Assert.AreEqual(new Vector3(5f, 0f, 2f), CorridorEventPlan.Anchor(points));
            CollectionAssert.AreEquivalent(Enumerable.Range(0, DanteMemories.Lines.Length), DanteMemories.Order(7UL));
        }
    }
}
