using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TechGuy.Tests.Fluidity.EditMode
{
    /// <summary>Etapa 5f.2: how the four Golpe cards enter the draw. In memory only: no save, PlayerPrefs or menu state.</summary>
    public sealed class GauntletGolpeOfferTests
    {
        private static readonly string[] Three =
            { GauntletGolpeCatalog.HeavyWeightId, GauntletGolpeCatalog.AirFistId, GauntletGolpeCatalog.PlantedChargeId };

        private static WeaponScript Weapon(int index = 0) => Resources.Load<WeaponScript>(WeaponLoadout.ResourcePaths[index]);
        private static WeaponRunModifiers Fresh() => new WeaponRunModifiers(RunWeaponFamily.Gauntlet);
        private static string[] Golpes(RunRewardKind kind, WeaponRunModifiers modifiers, WeaponScript weapon) =>
            ManualRewardCatalog.Eligible(kind, modifiers, weapon).Select(o => o.Id).Where(GauntletGolpeCatalog.IsGolpe).ToArray();
        private static void Take(string id, WeaponRunModifiers modifiers) =>
            Assert.IsTrue(BoonExpansionCatalog.TryAcquire(id, modifiers, Weapon(), null, out string error), id + ": " + error);

        [Test]
        public void TheThreeGolpesAreReforcosOfTheManoplaOnly()
        {
            CollectionAssert.AreEquivalent(Three, Golpes(RunRewardKind.Technique, Fresh(), Weapon()));
            CollectionAssert.IsEmpty(Golpes(RunRewardKind.Mutation, Fresh(), Weapon()));
            for (int index = 1; index < 3; index++)
                CollectionAssert.IsEmpty(Golpes(RunRewardKind.Technique, new WeaponRunModifiers(WeaponRunModifiers.Identify(Weapon(index))), Weapon(index)));
        }

        [Test]
        public void RajadaNeedsSocoDeArAndTheWeightsStayFixed()
        {
            var modifiers = Fresh();
            Assert.IsFalse(BoonExpansionCatalog.TryAcquire(GauntletGolpeCatalog.AirFistEveryPunchId, modifiers, Weapon(), null, out _));
            Take(GauntletLoudBoons.HurricaneId, modifiers); // A transformation doubles its own reforços, never the Golpes.
            Take(TitanicFistsDefinition.Id, modifiers);
            var offers = ManualRewardCatalog.Eligible(RunRewardKind.Technique, modifiers, Weapon());
            foreach (string id in Three) Assert.AreEqual(1, offers.Single(o => o.Id == id).SelectionWeight, id);
            Assert.IsFalse(offers.Any(o => o.Id == GauntletGolpeCatalog.AirFistEveryPunchId));

            Take(GauntletGolpeCatalog.AirFistId, modifiers);
            offers = ManualRewardCatalog.Eligible(RunRewardKind.Technique, modifiers, Weapon());
            Assert.AreEqual(2, offers.Single(o => o.Id == GauntletGolpeCatalog.AirFistEveryPunchId).SelectionWeight);
            Assert.IsTrue(modifiers.Golpes.AirFist);
            Assert.IsFalse(modifiers.Golpes.AirFistEveryPunch || modifiers.Golpes.HeavyWeight || modifiers.Golpes.PlantedCharge);
        }

        [Test]
        public void AllFourFitTogetherAndTakeNoRoomFromTheOtherLimits()
        {
            var modifiers = Fresh();
            foreach (string id in Three) Take(id, modifiers);
            Take(GauntletGolpeCatalog.AirFistEveryPunchId, modifiers);
            var golpes = modifiers.Golpes;
            Assert.IsTrue(golpes.HeavyWeight && golpes.AirFist && golpes.AirFistEveryPunch && golpes.PlantedCharge);
            CollectionAssert.IsEmpty(Golpes(RunRewardKind.Technique, modifiers, Weapon()), "An owned Golpe never comes back as a dead card.");
            Assert.IsFalse(BoonExpansionCatalog.TryAcquire(GauntletGolpeCatalog.HeavyWeightId, modifiers, Weapon(), null, out _), "One level only.");

            // One transformation per slot, two dash reforços and two fusions still fit, and only their own caps stop the next one.
            Take(TitanicFistsDefinition.Id, modifiers); Take(GauntletLoudBoons.HurricaneId, modifiers); Take(GauntletLoudBoons.MagnetShockId, modifiers);
            Take(GauntletLoudBoons.BlastDashId, modifiers); Take(GauntletLoudBoons.DoubleDashId, modifiers);
            Assert.IsFalse(BoonExpansionCatalog.TryAcquire(GauntletLoudBoons.PhantomStepId, modifiers, Weapon(), null, out _));
            Take(GauntletFusions.TitanicStormId, modifiers); Take(GauntletFusions.CycloneEyeId, modifiers);
            Assert.AreEqual(TitanicFistsDefinition.Id, modifiers.Expansion.MutationId(BoonSlot.Basic));
        }

        [Test]
        public void SeedsShowAGolpeInAboutSixOfTenFirstReforcos()
        {
            const int seeds = 600;
            var pool = ManualRewardCatalog.Eligible(RunRewardKind.Technique, Fresh(), Weapon());
            var draws = Enumerable.Range(0, seeds).Select(seed => BoonOfferDraw.Draw(pool, new System.Random(seed)).Select(o => o.Id).ToArray()).ToArray();
            Assert.IsTrue(draws.All(d => d.Length == 3 && d.Distinct().Count() == 3), "Every offer is full.");
            CollectionAssert.AreEqual(draws[7], BoonOfferDraw.Draw(pool.Reverse(), new System.Random(7)).Select(o => o.Id));
            foreach (string id in Three) Assert.IsTrue(draws.Any(d => d.Contains(id)), id);
            Assert.That(draws.Count(d => d.Any(GauntletGolpeCatalog.IsGolpe)) / (float)seeds, Is.InRange(.52f, .72f));
        }

        [Test]
        public void EveryPlaytestSelectionIsAcquirableFromRealOffers()
        {
            var items = Three.Concat(new[] { GauntletGolpeCatalog.AirFistEveryPunchId, GauntletFusions.TitanicStormId,
                GauntletLoudBoons.MagnetShockId, GauntletLoudBoons.ChainAdvanceId, GauntletLoudBoons.BlastDashId }).ToArray();
            for (int mask = 0; mask < 1 << items.Length; mask++)
            {
                var ticked = items.Where((_, i) => (mask & 1 << i) != 0).ToArray();
                var plan = GolpesRunPlaytest.Plan(id => Array.IndexOf(ticked, id) >= 0);
                CollectionAssert.IsSubsetOf(ticked, plan);
                // Every pair and the full set are enough to cover each prerequisite; the rest only checks the plan.
                if (ticked.Length > 2 && ticked.Length < items.Length) continue;
                var modifiers = Fresh();
                foreach (string id in plan)
                {
                    Assert.IsTrue(ManualRewardCatalog.Eligible(RunRewardKind.Mutation, modifiers, Weapon())
                        .Concat(ManualRewardCatalog.Eligible(RunRewardKind.Technique, modifiers, Weapon())).Any(o => o.Id == id), id);
                    Take(id, modifiers);
                }
            }
        }
    }
}
