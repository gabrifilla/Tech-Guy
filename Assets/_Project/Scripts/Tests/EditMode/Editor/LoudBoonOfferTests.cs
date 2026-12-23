using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TechGuy.Tests.Fluidity.EditMode
{
    /// <summary>Etapa 5a: the loud Manopla/dash boons reach the real reward draw and respect the graph limits.</summary>
    public sealed class LoudBoonOfferTests
    {
        private static WeaponScript Gauntlet() => Resources.Load<WeaponScript>(WeaponLoadout.ResourcePaths[0]);

        [Test]
        public void LoudBoonsAreOfferedAndTheQuietEchoesLeaveTheDraw()
        {
            var weapon = Gauntlet();
            var modifiers = new WeaponRunModifiers(RunWeaponFamily.Gauntlet);
            var mutations = ManualRewardCatalog.Eligible(RunRewardKind.Mutation, modifiers, weapon).Select(o => o.Id).ToList();
            var techniques = ManualRewardCatalog.Eligible(RunRewardKind.Technique, modifiers, weapon).Select(o => o.Id).ToList();
            CollectionAssert.IsSubsetOf(new[] { GauntletLoudBoons.ChainAdvanceId, GauntletLoudBoons.HurricaneId,
                GauntletLoudBoons.MeteorId, GauntletLoudBoons.MagnetShockId }, mutations);
            CollectionAssert.IsSubsetOf(new[] { GauntletLoudBoons.AftershocksId, GauntletLoudBoons.LightningTrailId, GauntletLoudBoons.ColossalFistId,
                GauntletLoudBoons.DoubleDashId, GauntletLoudBoons.BlastDashId, GauntletLoudBoons.FightRhythmId, GauntletLoudBoons.PhantomStepId }, techniques);
            CollectionAssert.DoesNotContain(techniques, GauntletExpansionCatalog.TemporalEchoId);
            CollectionAssert.DoesNotContain(techniques, GauntletExpansionCatalog.EchoingFistId);
            CollectionAssert.Contains(mutations, TitanicFistsDefinition.Id, "The Titanic → Conductor → Detonation entry stays in the pool.");
        }

        [Test]
        public void OneMutationPerSkillAndAtMostTwoDashBoonsPerRun()
        {
            var weapon = Gauntlet();
            var modifiers = new WeaponRunModifiers(RunWeaponFamily.Gauntlet);
            Assert.IsTrue(BoonExpansionCatalog.TryAcquire(GauntletLoudBoons.MeteorId, modifiers, weapon, null, out string error), error);
            Assert.IsFalse(BoonExpansionCatalog.TryAcquire(GauntletLoudBoons.MagnetShockId, modifiers, weapon, null, out _),
                "Abalo Aéreo and Abalo Magnético both replace the Abalo.");
            Assert.IsTrue(BoonExpansionCatalog.TryAcquire(GauntletLoudBoons.AftershocksId, modifiers, weapon, null, out error),
                "Réplicas still fits an Abalo replaced by Abalo Aéreo: " + error);
            Assert.IsTrue(BoonExpansionCatalog.TryAcquire(GauntletLoudBoons.DoubleDashId, modifiers, weapon, null, out error), error);
            Assert.IsTrue(BoonExpansionCatalog.TryAcquire(GauntletLoudBoons.FightRhythmId, modifiers, weapon, null, out error), error);
            Assert.IsFalse(BoonExpansionCatalog.TryAcquire(GauntletLoudBoons.BlastDashId, modifiers, weapon, null, out _),
                "A third dash boon exceeds the per-ability Augment cap.");
            Assert.IsFalse(ManualRewardCatalog.Eligible(RunRewardKind.Technique, modifiers, weapon).Any(o => o.Id == GauntletLoudBoons.PhantomStepId),
                "No dead dash card once two are owned.");
        }

        [Test]
        public void AvancoEmCadeiaCannotStackOnAnotherAdvanceReplacement()
        {
            var weapon = Gauntlet();
            var modifiers = new WeaponRunModifiers(RunWeaponFamily.Gauntlet);
            Assert.IsTrue(modifiers.GauntletMutations.Select(GauntletMutation.EclipseUppercut));
            Assert.IsFalse(BoonExpansionCatalog.TryAcquire(GauntletLoudBoons.ChainAdvanceId, modifiers, weapon, null, out _));
            Assert.IsFalse(ManualRewardCatalog.Eligible(RunRewardKind.Mutation, modifiers, weapon).Any(o => o.Id == GauntletLoudBoons.ChainAdvanceId));
        }

        [Test]
        public void DashChargesFollowTheBoonAndRhythmOnlyShortensThePendingRecharge()
        {
            var dash = ScriptableObject.CreateInstance<DashScript>();
            var owner = new GameObject("Dash owner");
            try
            {
                Assert.AreEqual(1, dash.MaxCharges(owner), "Without the boon the dash keeps one charge.");
                Assert.AreEqual(1, dash.ReadyCharges(owner));
                Assert.AreEqual(0f, dash.GetRemainingCooldown(owner));
                dash.ReduceCooldown(owner, 5f);
                Assert.AreEqual(1, dash.ReadyCharges(owner), "Nothing pending: nothing to shorten.");
            }
            finally { Object.DestroyImmediate(owner); Object.DestroyImmediate(dash); }
        }
    }
}
