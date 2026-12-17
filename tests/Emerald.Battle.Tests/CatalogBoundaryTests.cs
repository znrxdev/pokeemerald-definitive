using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class CatalogBoundaryTests
{
    [Fact]
    public void SupplementalRowsKeepTheirSourceOrderAndUniqueIds()
    {
        var rows = SourceDirectMoveCatalog.Rows;
        MoveId[] expected = [MoveId.Gust, MoveId.Snarl, MoveId.Pursuit];
        Assert.Equal(expected, rows.Skip(365).Take(3).Select(row => (MoveId)row.Id));
        Assert.Equal(MoveId.FuryCutter, (MoveId)rows[^1].Id);
        Assert.Equal(rows.Count, rows.Select(row => row.Id).Distinct().Count());
    }

    [Fact]
    public void TrainerViewsRetainTheirOwnPartyDataAndPopulation()
    {
        Assert.Equal(28, TrainerCatalog.ValidatedMetadata.Count);
        Assert.Equal(854, TrainerCatalog.CompleteValidatedMetadata.Count);
        Assert.Equal("Magnemite", TrainerCatalog.Get("TRAINER_WATTSON_1").Party[2].Species);
        Assert.Equal("Magneton", TrainerCatalog.GetComplete("TRAINER_WATTSON_1").Party[2].Species);
        Assert.Equal("Sand-Attack", TrainerCatalog.Get("TRAINER_BEN").Party[0].Moves[1]);
        Assert.Equal("Sand Attack", TrainerCatalog.GetComplete("TRAINER_BEN").Party[0].Moves[1]);
    }
}
