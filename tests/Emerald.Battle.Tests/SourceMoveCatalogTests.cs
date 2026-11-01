using Emerald.Battle;
using Xunit;

namespace Emerald.Battle.Tests;

public sealed class SourceMoveCatalogTests
{
    [Fact]
    public void EffectiveExpansionSubsetOverridesManualMigrationValues()
    {
        var tackle = MoveCatalog.Get(MoveId.Tackle);
        var absorb = MoveCatalog.Get(MoveId.Absorb);
        var mudSlap = MoveCatalog.Get(MoveId.MudSlap);

        Assert.Equal((ushort)40, tackle.Power);
        Assert.Equal((byte)100, tackle.Accuracy);
        Assert.Equal((byte)25, absorb.Pp);
        Assert.Equal(MoveCategory.Special, mudSlap.Category);
    }

    [Fact]
    public void ImplementedSourceEffectsAreNoLongerMarkedUnsupported()
    {
        Assert.DoesNotContain("MUD_SLAP:MOVE_EFFECT_STAT_MINUS", MoveCatalog.UnsupportedGeneratedEffects);
        Assert.DoesNotContain("WATERFALL:MOVE_EFFECT_FLINCH", MoveCatalog.UnsupportedGeneratedEffects);
        Assert.Empty(MoveCatalog.UnsupportedGeneratedEffects);
    }

    [Fact]
    public void ValidatedMetadataIsScalableAndKeepsSupportStatesSeparate()
    {
        Assert.Equal(839, MoveCatalog.ValidatedMetadata.Count);
        Assert.Equal(MoveSupportStatus.ParityTested, MoveCatalog.GetMetadata(33).SupportStatus);
        Assert.Equal(MoveSupportStatus.Executable, MoveCatalog.GetMetadata(189).SupportStatus);
        Assert.Equal(MoveSupportStatus.Executable, MoveCatalog.GetMetadata(127).SupportStatus);
        Assert.Equal(MoveSupportStatus.DataValidated, MoveCatalog.GetMetadata(663).SupportStatus);
        Assert.Equal("src/data/moves_info.h", MoveCatalog.MetadataSource);
        Assert.Equal(829, MoveCatalog.ValidatedMetadata.Values.Count(x => x.SupportStatus == MoveSupportStatus.DataValidated));
        Assert.Equal(9, MoveCatalog.ValidatedMetadata.Values.Count(x => x.SupportStatus == MoveSupportStatus.Executable));
        Assert.Equal(1, MoveCatalog.ValidatedMetadata.Values.Count(x => x.SupportStatus == MoveSupportStatus.ParityTested));
        Assert.Equal(0, MoveCatalog.ValidatedMetadata.Values.Count(x => x.SupportStatus == MoveSupportStatus.UnsupportedEffect));
    }

    [Fact]
    public void ParityBoundaryClassifiesGeneratedDataWithoutMakingItExecutable()
    {
        Assert.Equal(839, MoveParityCatalog.Entries.Count);
        Assert.Contains(MoveParityCatalog.Entries, x => x.Metadata.Id == (ushort)MoveId.Waterfall && x.Classification == MoveParityClassification.SourceExecutable);
        Assert.Contains(MoveParityCatalog.Entries, x => x.Metadata.Id == (ushort)MoveId.Tackle && x.Classification == MoveParityClassification.SourceParityTested);
        Assert.Contains(MoveParityCatalog.Entries, x => x.Metadata.Id == 663 && x.Classification == MoveParityClassification.ManualExecutableUnverified);
        Assert.Contains(MoveParityCatalog.Entries, x => x.Metadata.Id == 813 && x.Classification == MoveParityClassification.DataValidatedOnly);
        Assert.Throws<NotSupportedException>(() => MoveCatalog.Get((MoveId)813));
    }
}
