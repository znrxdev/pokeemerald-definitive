using Emerald.Core;
using Xunit;

public sealed class AbilityKnowledge107Tests
{
    // Literal expectations from the static Python oracle's 44 vectors. This
    // test data never invokes the implementation to derive an expected mask/ID.
    public static IEnumerable<object?[]> IndependentOracleVectors()
    {
        foreach (var branch in new[] { (Cocoon: 266, Adult: 267, Normal: 68, Hidden: 79),
                                      (Cocoon: 268, Adult: 269, Normal: 19, Hidden: 14) })
        {
            yield return Row("legacy-normal", 265, branch.Cocoon, 19, null, null, "Ready", 61, 3);
            yield return Row("prospective-normal", branch.Cocoon, branch.Adult, 61, null, 3, "Ready", branch.Normal, 3);
            yield return Row("legacy-hidden", 265, branch.Cocoon, 50, null, null, "Ready", 61, 4);
            yield return Row("prospective-hidden", branch.Cocoon, branch.Adult, 61, null, 4, "Ready", branch.Hidden, 4);
            for (byte slot = 0; slot < 3; slot++)
            {
                yield return Row("exact-first", 265, branch.Cocoon, slot == 2 ? 50 : 19,
                    slot, null, "Ready", 61, null);
                yield return Row("exact-second", branch.Cocoon, branch.Adult, 61,
                    slot, null, "Ready", slot == 2 ? branch.Hidden : branch.Normal, null);
            }
            yield return Row("unproven-cocoon", branch.Cocoon, branch.Adult, 61, null, null, "Ambiguous", null, null);
            for (byte mask = 1; mask <= 7; mask++)
                yield return Row("cocoon-mask", branch.Cocoon, branch.Adult, 61, null, mask,
                    mask > 4 ? "Ambiguous" : "Ready", mask > 4 ? null : mask == 4 ? branch.Hidden : branch.Normal, mask);
        }
        yield return Row("intersect-current-ID", 265, 266, 19, null, 7, "Ready", 61, 3);
        yield return Row("contradict-current-ID", 265, 266, 19, null, 4, "Invalid", null, 4);
        yield return Row("contradict-exact-ID", 265, 266, 19, 2, null, "Invalid", null, null);
        yield return Row("contradict-exact-mask", 266, 267, 61, 0, 4, "Invalid", null, 4);
        foreach (byte mask in new byte[] { 0, 8, 255 })
            yield return Row("out-of-domain-mask", 266, 267, 61, null, mask, "Invalid", null, mask);
        yield return Row("legacy-diagnostic-zero", 265, 266, 0, null, null, "Unknown", null, null);
    }

    private static object?[] Row(string label, int source, int target, int ability,
        byte? exact, byte? mask, string outcome, int? afterAbility, byte? afterMask) =>
        [label, (ushort)source, (ushort)target, (ushort)ability, exact, mask, outcome,
            afterAbility is { } id ? (ushort)id : null, afterMask];

    [Theory]
    [MemberData(nameof(IndependentOracleVectors))]
    public void MatchesIndependentSourceOracle(string label, ushort source, ushort target, ushort ability,
        byte? exact, byte? mask, string outcome, ushort? afterAbility, byte? afterMask)
    {
        var before = Member(source, target, ability) with { AbilitySlot105 = exact, AbilitySlotMask107 = mask };
        if (outcome == "Invalid")
        {
            Assert.Throws<InvalidDataException>(() => before.Validate());
            return;
        }
        before.Validate();
        byte previousLevel = source == 265 ? (byte)6 : (byte)9;
        Assert.Equal((SpeciesId)target, SourceEvolutionRules105.LevelTarget(before, previousLevel));
        var after = SourceEvolutionRules105.PrepareByLevel(before, previousLevel);
        Assert.Equal(mask, before.AbilitySlotMask107);
        Assert.Equal(exact, before.AbilitySlot105);
        Assert.Equal(ability, before.Pokemon.AbilityId);
        if (outcome != "Ready")
        {
            Assert.True(after is null, label);
            return;
        }
        Assert.NotNull(after);
        Assert.Equal((SpeciesId)target, after.Pokemon.Species);
        Assert.Equal(afterAbility, after.Pokemon.AbilityId);
        Assert.Equal(exact, after.AbilitySlot105);
        Assert.Equal(afterMask, after.AbilitySlotMask107);
        after.Validate();
    }

    [Fact]
    public void IndependentOracleContainsAllFortyFourVectors() =>
        Assert.Equal(44, IndependentOracleVectors().Count());

    [Theory]
    [InlineData(266, 267, 19, 3, 68)]
    [InlineData(268, 269, 19, 3, 19)]
    [InlineData(266, 267, 50, 4, 79)]
    [InlineData(268, 269, 50, 4, 14)]
    public void ProspectiveKnowledgeSurvivesBothTransitionsWithoutInventingAnExactSlot(
        ushort cocoon, ushort adult, ushort initialAbility, byte mask, ushort finalAbility)
    {
        var original = Member(265, cocoon, initialAbility);
        var first = Assert.IsType<PartyPokemon>(SourceEvolutionRules105.PrepareByLevel(original, 6));
        Assert.Null(original.AbilitySlot105);
        Assert.Null(original.AbilitySlotMask107);
        Assert.Null(first.AbilitySlot105);
        Assert.Equal(mask, first.AbilitySlotMask107);
        var leveled = first with { Pokemon = first.Pokemon with { Level = 10, Experience = 1000 } };
        var second = Assert.IsType<PartyPokemon>(SourceEvolutionRules105.PrepareByLevel(leveled, 9));
        Assert.Equal((SpeciesId)adult, second.Pokemon.Species);
        Assert.Equal(finalAbility, second.Pokemon.AbilityId);
        Assert.Equal(mask, second.AbilitySlotMask107);
        Assert.Null(second.AbilitySlot105);
    }

    [Fact]
    public void PreparingKnowledgeLeavesTheOriginalResourcesAndIdentityUntouched()
    {
        var before = Member(265, 266, 19) with
        {
            OriginalTrainerId = 0x12345678,
            Origin005 = new("BRENDAN", 0, 3, 16, 3, 1, 70, 0, 0, false, false),
            Nickname = "SILK",
            Pokerus = 0x21,
            HeldItem = ItemId.OranBerry,
            Status = new(PrimaryStatusCondition.ToxicPoison, 4)
        };
        var after = Assert.IsType<PartyPokemon>(SourceEvolutionRules105.PrepareByLevel(before, 6));
        Assert.Equal(before, after with
        {
            Pokemon = before.Pokemon,
            CurrentHp = before.CurrentHp,
            AbilitySlotMask107 = null
        });
        Assert.Null(before.AbilitySlotMask107);
        Assert.Equal((byte)3, after.AbilitySlotMask107);
        Assert.Equal(before.CurrentHp + after.MaxHp - before.MaxHp, after.CurrentHp);
        Assert.Equal(before.Moves, after.Moves);
        Assert.Equal(before.Status, after.Status);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(0x00040000u)]
    [InlineData(0x00050000u)]
    [InlineData(uint.MaxValue)]
    public void CocoonWithoutProvenanceRemainsAmbiguousForEveryPersonality(uint personality)
    {
        var legacy = Member(266, 267, 61) with { Personality = personality };
        Assert.Null(SourceEvolutionRules105.PrepareByLevel(legacy, 9));
        Assert.Null(legacy.AbilitySlot105);
        Assert.Null(legacy.AbilitySlotMask107);
    }

    private static PartyPokemon Member(ushort source, ushort target, ushort ability)
    {
        byte level = source == 265 ? (byte)7 : (byte)10;
        uint personality = target is 266 or 267 ? 0x00050001u : 0x00040001u;
        var pokemon = new PersistentPokemon((SpeciesId)source, level, ExperienceTables.MediumFast(level),
            NatureId.Hardy, new(1, 2, 3, 4, 5, 6), new(), ability);
        return PartyPokemon.Create(personality, pokemon, [new(33, 12, 40), new(81, 9, 40)], currentHp: 5);
    }
}
