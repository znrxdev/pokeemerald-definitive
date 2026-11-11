using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class WaterBattleTerrain002Tests
{
    [Theory]
    [InlineData(16, CampaignBattleTerrain002.Pond)]
    [InlineData(17, CampaignBattleTerrain002.Water)]
    [InlineData(18, CampaignBattleTerrain002.Water)]
    [InlineData(20, CampaignBattleTerrain002.Pond)]
    [InlineData(21, CampaignBattleTerrain002.Water)]
    public void OutdoorSurfUsesTheDestinationMetatile(int behavior, CampaignBattleTerrain002 expected) =>
        Assert.Equal(expected, CampaignBattleTerrainRules002.ForSurfTile(behavior));

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(19)]
    [InlineData(255)]
    public void UnreviewedSurfTerrainRejectsExplicitly(int behavior) =>
        Assert.Throws<NotSupportedException>(() => CampaignBattleTerrainRules002.ForSurfTile(behavior));

    [Theory]
    [InlineData(CampaignBattleTerrain002.Grass)]
    [InlineData(CampaignBattleTerrain002.Pond)]
    [InlineData(CampaignBattleTerrain002.Water)]
    public void TerrainIsOwnedByTheEncounterAndSurvivesMenuSnapshotsWithoutRng(
        CampaignBattleTerrain002 terrain)
    {
        var owner = ApplicationGameState.Empty(17);
        var generation = new Sfc32Random(19);
        owner.Party.SetSlot(0, CampaignBattleRules066.Create(SpeciesId.Mudkip, 5, ref generation));
        owner.Party.SelectActive(0);
        var opponent = SourceProgressionRules067.CreateOrdinaryWild((SpeciesId)118, 20, ref generation);
        var before = owner.RandomState;
        var session = new EncounterBattleSession067("terrain", owner, opponent, new(0, 0), terrain: terrain);
        var menu = new EncounterBattleMenu067(session);

        var first = menu.Snapshot;
        Assert.Equal(terrain, first.Terrain002);
        Assert.Equal("Goldeen", first.OpponentName);
        Assert.Equal("Wild Goldeen appeared!", first.Message);
        Assert.True(menu.Handle(first.ExecutionId, first.Revision, CampaignBattleCommand.Confirm));
        Assert.Equal(terrain, menu.Snapshot.Terrain002);
        Assert.Equal(before, owner.RandomState);
        Assert.Same(owner.Party, session.Party);

        // The default preserves the historical snapshot shape/fingerprints.
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(first));
        Assert.Equal(terrain != CampaignBattleTerrain002.Grass,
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
            new EncounterBattleSession067("terrain", owner, member, new(0, 0), terrain: (CampaignBattleTerrain002)255));

        Assert.Equal(before, owner.RandomState);
        Assert.Same(member, owner.Party.Active);
    }
}
