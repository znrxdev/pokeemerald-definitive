using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class TrainerMetadataTests
{
    [Fact]
    public void CompleteExpansionTrainerCatalogIsEmbeddedWithoutReplacingBoundedRuntimeCatalog()
    {
        Assert.Equal(854, TrainerCatalog.CompleteValidatedMetadata.Count);
        Assert.Equal("TRAINER_RICK", TrainerCatalog.GetComplete("TRAINER_RICK").Symbol);
        Assert.Contains("TRAINER_RICK", TrainerCatalog.ValidatedMetadata.Keys);
    }
    [Fact]
    public void SelectedExpansionTrainerPartiesAreSourceBackedAndOrdered()
    {
        var rick = TrainerCatalog.Get("TRAINER_RICK");
        Assert.Equal("Bug Catcher", rick.ClassName);
        Assert.Equal("Check Bad Move", rick.Ai);
        Assert.False(rick.DoubleBattle);
        Assert.Equal(["Wurmple", "Wurmple"], rick.Party.Select(mon => mon.Species));
        Assert.All(rick.Party, mon => Assert.Equal((byte)4, mon.Level));

        var eddie = TrainerCatalog.Get("TRAINER_EDDIE");
        Assert.Equal(2, eddie.Party.Count);
        Assert.Equal([14, 16], eddie.Party.Select(mon => (int)mon.Level));
        Assert.All(eddie.Party, mon => Assert.Equal((ushort)263, mon.SpeciesId));

        var rival = TrainerCatalog.Get("TRAINER_MAY_ROUTE_103_MUDKIP");
        Assert.Equal("MAY", rival.Name);
        Assert.Equal((ushort)252, rival.Party.Single().SpeciesId);
        Assert.Equal((byte)5, rival.Party.Single().Level);
    }

    [Fact]
    public void CompleteTrainerFactoryKeepsUnsupportedCompleteMovesFailClosed()
    {
        var party = TrainerPartyFactory.CreateComplete("TRAINER_RICK");
        Assert.Equal(2, party.Slots.Count(slot => slot is not null));
        Assert.Throws<NotSupportedException>(() => TrainerPartyFactory.CreateComplete("TRAINER_GABRIELLE_1"));
    }

    [Fact]
    public void TrainerMetadataDoesNotPretendMissingMovesAreExecutable()
    {
        var billy = TrainerCatalog.Get("TRAINER_BILLY");
        Assert.Equal(2, billy.Party.Count);
        Assert.All(billy.Party, mon => Assert.Empty(mon.Moves));
        Assert.Throws<KeyNotFoundException>(() => TrainerCatalog.Get("TRAINER_NOT_IN_SELECTION"));
    }

    [Fact]
    public void TrainerPartyFactoryDerivesEddiesMovesFromValidatedLevelUpData()
    {
        var party = TrainerPartyFactory.Create(TrainerCatalog.Get("TRAINER_EDDIE"));

        Assert.Equal(2, party.Count);
        Assert.Equal((byte)14, party.Slots[0]!.Pokemon.Level);
        Assert.Equal((byte)16, party.Slots[1]!.Pokemon.Level);
        Assert.Equal(["Growl", "Tail Whip", "Headbutt", "Sand Attack"], party.Slots[0]!.Moves.Select(move => MoveCatalog.Get((MoveId)move.MoveId).Name));
        Assert.All(party.Slots.Where(member => member is not null), member => Assert.NotEqual(0u, member!.Personality));
    }

    [Fact]
    public void TrainerPartyFactoryDerivesRoute102RickMovesFromValidatedData()
    {
        var party = TrainerPartyFactory.Create(TrainerCatalog.Get("TRAINER_RICK"));
        Assert.Equal(2, party.Count);
        Assert.All(party.Slots.Where(member => member is not null), member =>
            Assert.Equal(["Tackle", "String Shot"], member!.Moves.Select(move => MoveCatalog.Get((MoveId)move.MoveId).Name)));
    }
}
