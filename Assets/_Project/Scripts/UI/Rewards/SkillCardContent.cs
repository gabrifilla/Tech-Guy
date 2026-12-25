using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>One number of a skill, for every level. <see cref="Table"/> is the short form used in the level table.</summary>
public sealed class SkillValue
{
    public readonly string Label, TableLabel;
    public readonly IReadOnlyList<string> List, Table;
    public SkillValue(string label, IReadOnlyList<string> list, IReadOnlyList<string> table = null, string tableLabel = null)
    { Label = label; List = list; Table = table ?? list; TableLabel = tableLabel ?? label; }
    public bool Changes => Table.Distinct().Count() > 1;
    /// <summary>The text of the choice list: the value now, or "antes → depois" when this pick changes it.</summary>
    public string ForPick(int rank)
    {
        int next = Mathf.Clamp(rank, 0, List.Count - 1);
        return rank <= 0 || rank >= List.Count || List[rank - 1] == List[next] ? List[next] : Table[rank - 1] + " → " + List[next];
    }
}

/// <summary>A word of the phrase that needs explaining.</summary>
public sealed class SkillTerm
{
    public readonly string Word, Title, Text;
    public SkillTerm(string word, string title, string text) { Word = word; Title = title; Text = text; }
}

/// <summary>Another skill that works together with the card.</summary>
public sealed class SkillCombo
{
    public readonly string Id, Name, Text, OwnedText, Art;
    public readonly bool Owned;
    public readonly Color NameColor, Light;
    public SkillCombo(string id, string name, string text, bool owned, string category)
    {
        Id = id; Name = name; Text = text; Owned = owned; OwnedText = "Você já tem. " + text;
        Art = RewardIllustrationCatalog.PathFor(id);
        SkillPalette.For(id, category, out NameColor, out Light);
    }
}

/// <summary>
/// Everything the skill choice screen says about one offer. It only reads the offer, the boon definitions, the Protocol
/// catalog and the run inventory: no text or number per boon lives here. A missing datum leaves its list empty and the
/// screen hides that part.
/// </summary>
public sealed class SkillCardContent
{
    private const int PhraseLimit = 170, ShortPhrase = 45;

    public string Id = "", Name = "", Phrase = "", Full = "", Meta = "", Level = "", Art;
    /// <summary>Current key of the move this card changes; empty when it is not tied to a key.</summary>
    public string Key = "";
    public bool IsContinue, IsUpgrade, UsesOwned;
    public int Rank;
    public Color NameColor, Light;
    public IReadOnlyList<SkillValue> Values = Array.Empty<SkillValue>();
    /// <summary>Label and text of the two numbers shown in the list; on an upgrade, the ones that change come first.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Rows = Array.Empty<KeyValuePair<string, string>>();
    public IReadOnlyList<SkillTerm> Terms = Array.Empty<SkillTerm>();
    public IReadOnlyList<SkillCombo> Combos = Array.Empty<SkillCombo>();
    /// <summary>True when it already works with something the player has.</summary>
    public bool CombinesNow => Combos.Any(combo => combo.Owned);
    public bool HasSidePlate => Terms.Count > 0 || CombinesNow;

    public static SkillCardContent For(RunBoons run, RunBoons.Offer offer) => Build(offer,
        id => RunModifierPresentation.Count(run, id), run.WeaponModifiers?.Family ?? RunWeaponFamily.Gauntlet, run.Protocols,
        slot => run.RunWeapon && run.RunWeapon.abilities != null && slot < run.RunWeapon.abilities.Length && run.RunWeapon.abilities[slot]
            ? run.RunWeapon.abilities[slot].DisplayName : "");

    public static SkillCardContent Build(RunBoons.Offer offer, Func<string, int> owned, RunWeaponFamily family,
        ProtocolInventory protocols, Func<int, string> abilityName = null)
    {
        var definitions = BoonOfferCompatibility.ExecutableDefinitions(protocols)
            .Where(d => (d.Weapons & Mask(family)) != 0 && !GauntletExpansionCatalog.RetiredFromDraw(d.Id)).ToList();
        var view = RunModifierPresentation.For(offer);
        var card = new SkillCardContent { Id = offer.Id, Rank = owned(offer.Id), Art = RewardIllustrationCatalog.PathFor(offer.Id) };
        SkillPalette.For(offer.Id, view.Category, out card.NameColor, out card.Light);
        card.IsUpgrade = card.Rank > 0;
        if (card.IsUpgrade) card.Level = "nível " + card.Rank + " → " + (card.Rank + 1);

        if (offer.Id == RunBoonOfferCatalog.ExhaustedId)
        {
            card.IsContinue = true; card.IsUpgrade = false; card.Level = "";
            card.Name = Sentence(offer.Title.Split('·')[0].Trim().ToLowerInvariant());
            card.Phrase = card.Full = Clean(offer.Description);
            return card;
        }

        bool isProtocol = ProtocolInventory.TryKind(offer.Id, out var kind) && protocols != null;
        card.Name = isProtocol ? ProtocolOfferPresentation.Title(kind) : offer.Title.Split('·').Last().Trim();
        if (isProtocol)
        {
            var data = protocols.Catalog.Get(kind);
            card.Phrase = ProtocolOfferPresentation.Phrase(kind);
            card.Full = ProtocolOfferPresentation.Detail(protocols, kind, card.Rank + 1);
            card.Values = ProtocolOfferPresentation.Values(data);
            card.Rows = card.Values.OrderByDescending(value => card.IsUpgrade && value.Changes).Take(2)
                .Select(value => new KeyValuePair<string, string>(value.Label, value.ForPick(card.Rank))).ToList();
            var term = ProtocolOfferPresentation.Term(protocols.Catalog, kind);
            if (term != null) card.Terms = new[] { term };
        }
        else
        {
            string source = Clean(view.Description);
            string body = SplitPrefix(source, out string prefix, out char prefixSlot);
            // A Golpe changes every move: the single slot its offer names is bookkeeping, not a key to show.
            bool isGolpe = BoonExpansionCatalog.TryDefinition(offer.Id, out var golpe) && golpe.Family == BoonFamily.Golpe;
            char slot = isGolpe ? '\0' : OfferTarget(offer.Description, view.Scope, prefixSlot);
            card.Phrase = RewardChoicePresentation.WithCurrentKeys(FirstSentence(body));
            card.Full = RewardChoicePresentation.WithCurrentKeys(Sentence(body));
            card.Key = GauntletLoudBoons.IsDashBoon(offer.Id) ? GamePreferences.BindingLabel(GameControl.Dash)
                : slot == '\0' ? "" : RewardChoicePresentation.WithCurrentKeys(slot.ToString());
            string move = slot != '\0' ? abilityName?.Invoke("QWER".IndexOf(slot)) ?? "" : prefix.Length > 0 ? prefix : ScopeName(view.Scope);
            string family1 = KindName(view.Category);
            card.Meta = isGolpe ? "Golpe · " + RunModifierPresentation.GolpeReach(golpe) : move.Length == 0 ? Sentence(family1) : family1.Length == 0 ? move : move + " · " + family1;
            // Effects named inside a description (a fusion that grants them) are explained by the catalog.
            if (protocols != null)
                card.Terms = new[] { ProtocolKind.Ignite, ProtocolKind.Frost, ProtocolKind.Conductor, ProtocolKind.Detonation }
                    .Where(k => HasWord(source, ProtocolOfferPresentation.Title(k)))
                    .Select(k => Titled(ProtocolOfferPresentation.Title(k), ProtocolOfferPresentation.Term(protocols.Catalog, k)))
                    .Where(t => t != null).ToList();
        }

        card.Combos = FindCombos(offer.Id, definitions, owned, protocols, out card.UsesOwned);
        card._highlight = Highlighter(card.Terms.Select(t => t.Word).Concat(card.Combos.Select(c => c.Name)));
        return card;
    }

    private static List<SkillCombo> FindCombos(string id, List<BoonDefinition> definitions, Func<string, int> owned,
        ProtocolInventory protocols, out bool usesOwned)
    {
        var result = new List<SkillCombo>();
        usesOwned = false;
        // Fusions and upgrades that ask for this card. The definition says which partner is missing and what comes out.
        foreach (var definition in definitions)
        {
            if (!definition.EnabledForOffers || owned(definition.Id) > 0 || !definition.RequiredBoonIds.Contains(id)) continue;
            string gain = FirstSentence(SplitPrefix(Description(definition), out _, out _));
            if (gain.Length == 0) continue;
            gain = RewardChoicePresentation.WithCurrentKeys(gain);
            var partners = definition.RequiredBoonIds.Where(other => other != id).ToList();
            if (definition.Family == BoonFamily.Resonance && partners.Count > 0)
                result.Add(new SkillCombo(partners[0], string.Join(" + ", partners.Select(p => Title(p, definitions))),
                    "Juntas viram " + Title(definition.Id, definitions) + ". " + gain, partners.All(p => owned(p) > 0), Category(partners[0], definitions)));
            else result.Add(new SkillCombo(definition.Id, Title(definition.Id, definitions), gain, false, Category(definition.Id, definitions)));
        }
        if (protocols != null)
        {
            foreach (var kind in ProtocolOfferPresentation.Shown)
            {
                string kindId = ProtocolCatalogValidator.IdFor(kind);
                foreach (var pair in ProtocolOfferPresentation.Partners(protocols.Catalog, kind))
                {
                    if (kindId == id)
                        result.Add(new SkillCombo(pair.Key, Title(pair.Key, definitions), pair.Value, owned(pair.Key) > 0, Category(pair.Key, definitions)));
                    // Seen from the other side, an effect only counts once it is owned: today it does not drop alone.
                    else if (pair.Key == id && owned(kindId) > 0 && !ProtocolInventory.TryKind(id, out _))
                        result.Add(new SkillCombo(kindId, ProtocolOfferPresentation.Title(kind), pair.Value, true, "PROTOCOL"));
                }
            }
        }
        // A fusion has no partner ahead of it: it shows what it is made of.
        var self = definitions.FirstOrDefault(d => d.Id == id);
        if (result.Count == 0 && self != null)
            foreach (string required in self.RequiredBoonIds)
            {
                var part = definitions.FirstOrDefault(d => d.Id == required);
                string text = part == null ? "" : RewardChoicePresentation.WithCurrentKeys(FirstSentence(SplitPrefix(Description(part), out _, out _)));
                if (text.Length == 0) continue;
                result.Add(new SkillCombo(required, Title(required, definitions), text, owned(required) > 0, Category(required, definitions)));
                usesOwned = true;
            }
        return result.OrderByDescending(combo => combo.Owned).ToList(); // stable: keeps catalog order inside each group
    }

    private static string Title(string id, List<BoonDefinition> definitions)
    {
        if (ProtocolInventory.TryKind(id, out var kind)) return ProtocolOfferPresentation.Title(kind);
        if (GauntletContentAuthoring.TryMutation(id, out var mutation)) return GauntletContentAuthoring.MutationTitle(mutation);
        return definitions.FirstOrDefault(d => d.Id == id)?.Title ?? "";
    }

    private static string Category(string id, List<BoonDefinition> definitions)
    {
        var family = definitions.FirstOrDefault(d => d.Id == id)?.Family;
        return family == BoonFamily.Resonance ? "RESONANCE / DUO" : family == BoonFamily.Augment ? "AUGMENT"
            : family == BoonFamily.Golpe ? "GOLPE" : "MUTATION";
    }

    private static string Description(BoonDefinition definition) => Clean(
        GauntletContentAuthoring.TryMutation(definition.Id, out var mutation) ? GauntletContentAuthoring.MutationDescription(mutation) : definition.Description);

    private static BoonWeaponMask Mask(RunWeaponFamily family) => family == RunWeaponFamily.Bow ? BoonWeaponMask.Bow
        : family == RunWeaponFamily.Spear ? BoonWeaponMask.Spear : BoonWeaponMask.Gauntlet;

    /// <summary>Same words the doors and the map use for each reward.</summary>
    private static string KindName(string category)
    {
        switch (category)
        {
            case "MUTATION": case "TRANSFORMAÇÃO": return "transformação";
            case "AUGMENT": case "TECHNIQUE": return "reforço";
            case "RESONANCE / DUO": return "fusão";
            default: return "";
        }
    }

    private static string ScopeName(string scope) => string.IsNullOrEmpty(scope) || scope == "Basic" ? "Ataque básico"
        : Regex.IsMatch(scope, @"^[QWER, /]+$") ? "" : Sentence(scope.ToLowerInvariant());

    /// <summary>The slot letter the offer names ("Alvo: Q."), then the description prefix, then the metadata scope.</summary>
    private static char OfferTarget(string description, string scope, char prefixSlot)
    {
        var target = Regex.Match(description ?? "", @"^Alvo: ([QWER])\.\s*$", RegexOptions.Multiline);
        if (target.Success) return target.Groups[1].Value[0];
        if (prefixSlot != '\0') return prefixSlot;
        return scope != null && Regex.IsMatch(scope, "^[QWER]$") ? scope[0] : '\0';
    }

    /// <summary>Drops tags and the bookkeeping lines ("Nível 1/3", "Alvo: Q.") that the offer adds around the description.</summary>
    private static string Clean(string text)
    {
        text = Regex.Replace(text ?? "", "<[^>]*>", "").Replace("\r", "");
        text = Regex.Replace(text, @"^(?:Nível \d+/\d+|Alvo: [^\n]*)\n?", "", RegexOptions.Multiline);
        return text.Trim();
    }

    /// <summary>Removes "Q: ", "Esquiva: " or "Furacão + Réplicas: " and reports what it said.</summary>
    private static string SplitPrefix(string text, out string prefix, out char slot)
    {
        prefix = ""; slot = '\0';
        var match = Regex.Match(text, @"^(?:TRANSFORMA )?([QWER])(?: ou [QWER])*: ");
        if (match.Success) { if (!match.Value.Contains(" ou ")) slot = match.Groups[1].Value[0]; return text.Substring(match.Length); }
        match = Regex.Match(text, @"^([^:.,\n]{1,60} \+ [^:.,\n]{1,60}): ");
        if (match.Success) return text.Substring(match.Length);
        match = Regex.Match(text, @"^(\p{Lu}[^:.,\n]{2,25}): ");
        if (!match.Success) return text;
        prefix = match.Groups[1].Value;
        return text.Substring(match.Length);
    }

    private static string FirstSentence(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        int end = SentenceEnd(text, 0);
        if (end < ShortPhrase && end < text.Length) end = SentenceEnd(text, end);
        string phrase = text.Substring(0, end).Trim();
        if (phrase.Length > PhraseLimit)
        {
            int cut = Mathf.Max(phrase.LastIndexOf("; ", PhraseLimit, StringComparison.Ordinal), phrase.LastIndexOf(". ", PhraseLimit, StringComparison.Ordinal));
            if (cut > ShortPhrase) phrase = phrase.Substring(0, cut) + ".";
            else phrase = phrase.Substring(0, Mathf.Max(1, phrase.LastIndexOf(' ', PhraseLimit))) + "…";
        }
        return Sentence(phrase);
    }

    private static int SentenceEnd(string text, int from)
    {
        var match = new Regex(@"[.!?](?=\s|$)|\n").Match(text, from);
        return match.Success ? match.Index + 1 : text.Length;
    }

    private static string Sentence(string text) => string.IsNullOrEmpty(text) ? "" : char.ToUpperInvariant(text[0]) + text.Substring(1);
    private static bool HasWord(string text, string word) => Regex.IsMatch(text, @"(?<!\w)" + Regex.Escape(word) + @"(?!\w)");
    private static SkillTerm Titled(string word, SkillTerm term) => term == null ? null : new SkillTerm(word, word, term.Text);

    private Regex _highlight;
    private static Regex Highlighter(IEnumerable<string> words)
    {
        var known = words.Where(word => !string.IsNullOrEmpty(word)).Distinct().OrderByDescending(word => word.Length).Select(Regex.Escape).ToArray();
        return known.Length == 0 ? null : new Regex(@"(?<!\w)(?:" + string.Join("|", known) + @")(?!\w)");
    }
    /// <summary>Colors the words explained elsewhere on the screen in one line of the phrase.</summary>
    public string Highlight(string line, string color) => _highlight == null ? line : _highlight.Replace(line, "<color=" + color + ">$0</color>");
}

/// <summary>Colors by kind of card. Purple stays out: on this screen it belongs to Ico.</summary>
public static class SkillPalette
{
    private static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    public static void For(string id, string category, out Color name, out Color light)
    {
        if (ProtocolInventory.TryKind(id, out var kind))
            switch (kind)
            {
                case ProtocolKind.Frost: name = Hex(0xa5dcec); light = Hex(0x6cc6e6); return;
                case ProtocolKind.Detonation: name = Hex(0xffc382); light = Hex(0xff9440); return;
                case ProtocolKind.Ignite: case ProtocolKind.Reactor: name = Hex(0xffb196); light = Hex(0xff7046); return;
                default: name = Hex(0xa9c4ff); light = Hex(0x7f9dff); return;
            }
        if (id == RunBoonOfferCatalog.ExhaustedId) { name = Hex(0xc3cedb); light = Hex(0x8fa0b5); return; }
        switch (category)
        {
            case "RESONANCE / DUO": name = Hex(0xffdc96); light = Hex(0xffc04d); return;
            case "GOLPE": name = Hex(0xb4e6c8); light = Hex(0x5fcf98); return;
            case "AUGMENT": case "TECHNIQUE": name = Hex(0xc5d8e2); light = Hex(0xa9c8d8); return;
            default: name = Hex(0xa9c4ff); light = Hex(0x7f9dff); return;
        }
    }
}
