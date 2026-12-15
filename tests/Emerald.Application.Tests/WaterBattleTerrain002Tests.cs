using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class WaterBattleTerrain002Tests
{
    [Theory]
    [InlineData(16, CampaignBattleTerrain.Pond)]
    [InlineData(17, CampaignBattleTerrain.Water)]
    [InlineData(18, CampaignBattleTerrain.Water)]
    [InlineData(20, CampaignBattleTerrain.Pond)]
    [InlineData(21, CampaignBattleTerrain.Water)]
    public void OutdoorSurfUsesTheDestinationMetatile(int behavior, CampaignBattleTerrain expected) =>
        Assert.Equal(expected, CampaignBattleTerrainRules.ForSurfTile(behavior));

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(19)]
    [InlineData(255)]
    public void UnreviewedSurfTerrainRejectsExplicitly(int behavior) =>
        Assert.Throws<NotSupportedException>(() => CampaignBattleTerrainRules.ForSurfTile(behavior));

    [Theory]
    [InlineData(CampaignBattleTerrain.Grass)]
    [InlineData(CampaignBattleTerrain.Pond)]
    [InlineData(CampaignBattleTerrain.Water)]
    public void TerrainIsOwnedByTheEncounterAndSurvivesMenuSnapshotsWithoutRng(
        CampaignBattleTerrain terrain)
    {
        var owner = ApplicationGameState.Empty(17);
        var generation = new Sfc32Random(19);
        owner.Party.SetSlot(0, CampaignBattleRules066.Create(SpeciesId.Mudkip, 5, ref generation));
        owner.Party.SelectActive(0);
        var opponent = SourceProgressionRules067.CreateOrdinaryWild((SpeciesId)118, 20, ref generation);
        var before = owner.RandomState;
        var session = new EncounterBattleSession("terrain", owner, opponent, new(0, 0), terrain: terrain);
        var menu = new EncounterBattleMenu(session);

        var first = menu.Snapshot;
        Assert.Equal(terrain, first.Terrain);
        Assert.Equal("Goldeen", first.OpponentName);
        Assert.Equal("Wild Goldeen appeared!", first.Message);
        Assert.True(menu.Handle(first.ExecutionId, first.Revision, CampaignBattleCommand.Confirm));
        Assert.Equal(terrain, menu.Snapshot.Terrain);
        Assert.Equal(before, owner.RandomState);
        Assert.Same(owner.Party, session.Party);

        // The default preserves the historical snapshot shape/fingerprints.
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(first));
        Assert.Equal(terrain != CampaignBattleTerrain.Grass,
            json.RootElement.TryGetProperty("Terrain002", out _));
    }

    [Fact]
    public void UnknownEnvironmentCannotChangeOwnedState()
    {
        var owner = ApplicationGameState.Empty(17);
        var generation = new Sfc32Random(19);
        var member = CampaignBattleRules066.Create(SpeciesId.Mudkip, 5, ref generation);
        owner.Party.SetSlot(0, member);
        owner.Party.SelectActive(0);
        var before = owner.RandomState;

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new EncounterBattleSession("terrain", owner, member, new(0, 0), terrain: (CampaignBattleTerrain)255));

        Assert.Equal(before, owner.RandomState);
        Assert.Same(member, owner.Party.Active);
    }
}
