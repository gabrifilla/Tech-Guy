using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TechGuy.Tests.Fluidity.EditMode
{
    /// <summary>The skill choice screen only repeats what the definitions and the Protocol catalog say.</summary>
    public sealed class SkillCardContentTests
    {
        private ProtocolCatalogDefinition _source;
        private ProtocolInventory _protocols;

        [SetUp] public void SetUp()
        {
            _source = ScriptableObject.CreateInstance<ProtocolCatalogDefinition>();
            Assert.IsTrue(_source.TryCreateSnapshot(out var snapshot, out string error), error);
            _protocols = new ProtocolInventory(Guid.NewGuid(), snapshot);
        }
        [TearDown] public void TearDown() => Object.DestroyImmediate(_source);

        private SkillCardContent Card(RunBoons.Offer offer, params (string id, int rank)[] owned)
        {
            var ranks = owned.ToDictionary(entry => entry.id, entry => entry.rank);
            return SkillCardContent.Build(offer, id => ranks.TryGetValue(id, out int rank) ? rank : 0, RunWeaponFamily.Gauntlet, _protocols);
        }
        private static RunBoons.Offer OfferOf(string id)
        {
            var definition = BoonExpansionCatalog.Definitions().First(d => d.Id == id);
            return new RunBoons.Offer(id, definition.Title, "Nível 0/1\n" + definition.Description);
        }

        [Test] public void AnUpgradeShowsTheCatalogNumbersThatChange()
        {
            var data = _protocols.Catalog.Get(ProtocolKind.Conductor);
            var offer = ProtocolOfferPresentation.Create(_protocols, ProtocolKind.Conductor, false);
            var fresh = Card(offer); var upgrade = Card(offer, (data.Id, 1));
            Assert.IsEmpty(fresh.Level); Assert.AreEqual("1 inimigo", fresh.Rows[0].Value);
            Assert.AreEqual("nível 1 → 2", upgrade.Level); Assert.AreEqual("1 → 2 inimigos", upgrade.Rows[0].Value);
            Assert.AreEqual(data.MaxRank, upgrade.Values[0].Table.Count);
        }

        [Test] public void CombinationsFollowTheRequirementsAndWhatIsOwned()
        {
            var fusion = BoonExpansionCatalog.Definitions().First(d => GauntletFusions.IsFusion(d.Id) && d.RequiredBoonIds.Count == 2 &&
                d.RequiredBoonIds.All(id => BoonExpansionCatalog.TryDefinition(id, out _)));
            string first = fusion.RequiredBoonIds[0], second = fusion.RequiredBoonIds[1];
            var alone = Card(OfferOf(first)); var paired = Card(OfferOf(first), (second, 1));
            Assert.IsFalse(alone.CombinesNow, "Nothing owned: the plate must not promise anything.");
            Assert.IsTrue(paired.Combos.Any(c => c.Id == second && c.Owned && c.Text.Contains(fusion.Title)));
            Assert.IsTrue(paired.CombinesNow); Assert.IsTrue(paired.HasSidePlate);
        }

        [Test] public void EveryGauntletCardHasACleanNameAndPhrase()
        {
            foreach (var definition in BoonExpansionCatalog.Definitions().Where(d => (d.Weapons & BoonWeaponMask.Gauntlet) != 0))
            {
                var card = Card(OfferOf(definition.Id));
                Assert.IsNotEmpty(card.Name, definition.Id); Assert.IsNotEmpty(card.Phrase, definition.Id);
                StringAssert.DoesNotMatch(@"^[QWER]: |Nível \d|<", card.Phrase, definition.Id);
            }
            var rest = Card(RunBoonOfferCatalog.ExhaustedOffer());
            Assert.IsTrue(rest.IsContinue); Assert.IsFalse(rest.HasSidePlate); Assert.IsNotEmpty(rest.Phrase);
        }

        [Test] public void EveryPieceAndDrawingOfTheScreenLoads()
        {
            foreach (string piece in SkillScreenArt.Pieces) Assert.IsNotNull(Resources.Load<Texture2D>(SkillScreenArt.Folder + piece), piece);
            foreach (string id in new[] { "conductor", "detonation", "frost", "ignite", TitanicFistsDefinition.Id })
                Assert.IsNotNull(Resources.Load<Texture2D>(RewardIllustrationCatalog.PathFor(id)), id);
        }

        [Test] public void CardsKeepTheApprovedPlacesAndFourStillFit()
        {
            Assert.AreEqual(new[] { 246f, 563f, 836f }, Centers(3, 0)); Assert.AreEqual(new[] { 202f, 475f, 792f }, Centers(3, 2));
            for (int cards = 1; cards <= 4; cards++)
                for (int focus = 0; focus < cards; focus++)
                {
                    float[] centers = Centers(cards, focus);
                    for (int i = 0; i < cards; i++)
                    {
                        float half = SkillScreenLayout.CardSize(cards, i == focus ? 1 : 0) * .5f;
                        Assert.GreaterOrEqual(centers[i] - half, 0); Assert.Less(centers[i] + half, SkillScreenLayout.FooterY);
                        if (i > 0) Assert.Greater(centers[i] - half, centers[i - 1] + SkillScreenLayout.CardSize(cards, i - 1 == focus ? 1 : 0) * .5f);
                    }
                }
        }
        private static float[] Centers(int cards, int focused)
        {
            var focus = Enumerable.Range(0, cards).Select(i => i == focused ? 1f : 0f).ToArray();
            return Enumerable.Range(0, cards).Select(i => Mathf.Round(SkillScreenLayout.CardCenter(i, cards, focus) * 10) / 10).ToArray();
        }
    }
}
