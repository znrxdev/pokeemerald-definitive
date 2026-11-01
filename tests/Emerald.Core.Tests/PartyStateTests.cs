namespace Emerald.Core.Tests;

public sealed class PartyStateTests
{
    private static PersistentPokemon Mudkip(byte level = 5) => new(
        SpeciesId.Mudkip, level, ExperienceTables.MediumSlow(level), NatureId.Hardy,
        IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 67);

    private static PersistentPokemon Treecko(byte level = 5) => new(
        SpeciesId.Treecko, level, ExperienceTables.MediumSlow(level), NatureId.Hardy,
        IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 65);

    [Fact]
    public void PartyUsesSixExplicitSlotsAndStablePersonalityIdentity()
    {
        var party = new PartyState();
        var mudkipSlot = party.Add(PartyPokemon.Create(0x01020304, Mudkip(), [new(33, 35, 35)]));
        var treeckoSlot = party.Add(PartyPokemon.Create(0x05060708, Treecko(), [new(1, 35, 35)]));

        Assert.Equal(0, mudkipSlot);
        Assert.Equal(1, treeckoSlot);
        Assert.Equal(2, party.Count);
        Assert.Equal(PartyState.MaxPartySize, party.Slots.Count);
        Assert.Equal((uint)0x01020304, party.Slots[0]!.Personality);
        Assert.Null(party.Slots[5]);
        Assert.Throws<InvalidOperationException>(() => party.Add(PartyPokemon.Create(0x01020304, Treecko(), [new(1, 35, 35)])));
    }

    [Fact]
    public void PartyRejectsInvalidMovesHpAndFaintedActiveSelection()
    {
        var mudkip = Mudkip();
        Assert.Throws<ArgumentOutOfRangeException>(() => PartyPokemon.Create(1, mudkip, [new(33, 35, 35)], currentHp: (ushort)(mudkip.CalculateStats().Hp + 1)));
        Assert.Throws<ArgumentException>(() => PartyPokemon.Create(1, mudkip, [new(33, 35, 35), new(33, 35, 35)]));

        var party = new PartyState([PartyPokemon.Create(1, mudkip, [new(33, 35, 35)], currentHp: 0)]);
        Assert.False(party.TrySelectActive(0));
        Assert.Throws<InvalidOperationException>(() => party.SelectActive(0));
        Assert.False(party.TrySelectActive(6));
    }

    [Fact]
    public void SnapshotAndBattleFacingUpdatesPreserveIdentityOrderingAndPersistentState()
    {
        var party = new PartyState([
            PartyPokemon.Create(0x11111111, Mudkip(), [new(33, 35, 35)]),
            PartyPokemon.Create(0x22222222, Treecko(), [new(1, 35, 35)], PersistentStatus.Healthy)]);
        party.SelectActive(0);
        party.UpdateSlot(0, member => member with { CurrentHp = (ushort)(member.CurrentHp - 3), Status = new(PrimaryStatusCondition.Paralysis) });

        var snapshot = party.Snapshot();
        Assert.Equal(0, snapshot.ActiveSlot);
        Assert.Equal((uint)0x11111111, snapshot.Slots[0]!.Personality);
        Assert.Equal((ushort)(party.Slots[0]!.MaxHp - 3), snapshot.Slots[0]!.Hp);
        Assert.Equal(PrimaryStatusCondition.Paralysis, snapshot.Slots[0]!.Status.Condition);
        Assert.Equal((uint)0x22222222, snapshot.Slots[1]!.Personality);
        Assert.Equal(4, snapshot.Slots.Count(slot => slot is null));
        Assert.Equal(new[] { 0, 1 }, party.UsableSlots().ToArray());
        Assert.Equal(new[] { 1 }, party.UsableSlots(includeActive: false).ToArray());
    }
}
