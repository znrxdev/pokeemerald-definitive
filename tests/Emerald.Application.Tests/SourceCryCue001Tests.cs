using Emerald.Application;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceCryCue001Tests
{
    private static CampaignBattleSnapshot View(string phase = "Actions") =>
        new("source-owner", 1, phase, 0, true, 0, 0, "", SpeciesId.Treecko, SpeciesId.Zigzagoon,
            5, 2, 20, 20, 14, 14, [], null, new(1, 2, 3, 4, 5));
    private static BattleVisualSample003 Send(CampaignBattleSnapshot view, int actor, int tick, long id = 7) =>
        new(view, new(id, BattleVisualKind003.SendOut, actor, 64, view, view), tick, true, BattleTransition003.Slice, null, 0);

    [Theory]
    [InlineData(0, SpeciesId.Treecko, "treecko.wav")]
    [InlineData(1, SpeciesId.Torchic, "torchic.wav")]
    [InlineData(2, SpeciesId.Mudkip, "mudkip.wav")]
    public void StarterConfirmationUsesSourceSelectionAndFiresOncePerEntry(int selection, SpeciesId species, string file)
    {
        var b = new SourceCryBoundary001();
        var s = View("ConfirmStarter") with { StarterSelection = selection };
        var a = b.ObserveStarter(s)!;
        Assert.Equal(species, a.Cue!.Species); Assert.EndsWith(file, a.Cue.Resource);
        Assert.Equal(0, a.Cue.SourcePan); Assert.Equal(120, a.Cue.SourceVolume);
        Assert.Equal("CRY_MODE_NORMAL", a.Cue.Mode);
        Assert.Null(b.ObserveStarter(s));
        Assert.Null(b.ObserveStarter(s with { Revision = 2, Yes = false }));
        Assert.Null(b.ObserveStarter(s with { Phase = "SelectingStarter" }));
        var again = b.ObserveStarter(s)!;
        Assert.True(again.Sequence > a.Sequence);
    }

    [Fact]
    public void InvalidSelectionOrUnavailableSpeciesDoesNotInventAudio()
    {
        var b = new SourceCryBoundary001();
        var invalid = b.ObserveStarter(View("ConfirmStarter") with { StarterSelection = 99 });
        Assert.Null(invalid!.Cue); Assert.Equal("SOURCE_PCM_UNAVAILABLE", invalid.Status);
        var absent = b.ObserveSendOut(Send(View() with { Opponent = (SpeciesId)65535 }, 1, 48));
        Assert.Null(absent!.Cue); Assert.Equal("SOURCE_PCM_UNAVAILABLE", absent.Status);
        Assert.Null(SourceCryBoundary001.Resource((SpeciesId)65535));
    }

    [Theory]
    [InlineData(SpeciesId.Lotad,270)]
    [InlineData(SpeciesId.Seedot,273)]
    [InlineData(SpeciesId.Ralts,280)]
    [InlineData((SpeciesId)72,72)]
    [InlineData((SpeciesId)118,118)]
    [InlineData((SpeciesId)183,183)]
    [InlineData(SpeciesId.Wingull,278)]
    [InlineData((SpeciesId)279,279)]
    public void ProjectedEncounterSpeciesReuseVerifiedPokedexPcm(SpeciesId species,int national)
    {
        var boundary=new SourceCryBoundary001();
        var cue=boundary.ObserveSendOut(Send(View() with{Opponent=species},1,48))!.Cue;
        Assert.NotNull(cue);
        Assert.Equal($"res://PokedexOriginal002/cries/{national}.wav",cue.Resource);
        Assert.Equal(25,cue.SourcePan);
        Assert.Equal(120,cue.SourceVolume);
        var art=SourceBattleSpecies002.Find(species)!;
        Assert.Equal($"res://PokedexOriginal002/species/{national}.png",art.FrontResource);
        Assert.Equal(cue.Resource,art.CryResource);
        Assert.Equal(national,PokedexCatalog002.Original.Species[art.Species].NationalNumber);
    }

    [Fact]
    public void NumericSpeciesResolveOriginalKeysAndOnlyConfiguredFemalePortraits()
    {
        Assert.Equal("tentacool", SourceBattleSpecies002.ArtKey((SpeciesId)72));
        Assert.Equal("wingull", SourceBattleSpecies002.ArtKey(SpeciesId.Wingull));
        Assert.Equal("portrait-goldeen-female-shiny1", SourceBattleSpecies002.PortraitKey((SpeciesId)118, BattleDisplayGender001.Female, true));
        Assert.Equal("portrait-goldeen-shiny0", SourceBattleSpecies002.PortraitKey((SpeciesId)118, BattleDisplayGender001.Male, false));
        Assert.Equal("portrait-marill-shiny0", SourceBattleSpecies002.PortraitKey((SpeciesId)183, BattleDisplayGender001.Female, false));
        var goldeen = SourceBattleSpecies002.Find((SpeciesId)118)!;
        Assert.Equal("res://BattleSpeciesWater002/118-female-front.png", goldeen.FemaleFrontResource);
        Assert.Equal("res://BattleSpeciesWater002/118-female-back.png", goldeen.FemaleBackResource);
    }

    [Theory]
    [InlineData(0, SpeciesId.Treecko, -25)]
    [InlineData(1, SpeciesId.Zigzagoon, 25)]
    public void SendOutWaitsForExistingRevealThenDeduplicatesByOwnerAndVisualId(int actor, SpeciesId species, int pan)
    {
        var b = new SourceCryBoundary001(); var v = View(); var rng = v.RandomState;
        Assert.Null(b.ObserveSendOut(Send(v, actor, 0)));
        Assert.Null(b.ObserveSendOut(Send(v, actor, 47)));
        var started = b.ObserveSendOut(Send(v, actor, 48))!;
        Assert.Equal(species, started.Cue!.Species); Assert.Equal(pan, started.Cue.SourcePan);
        Assert.Null(b.ObserveSendOut(Send(v, actor, 63)));
        Assert.Null(b.ObserveSendOut(Send(v, actor, 63)));
        Assert.NotNull(b.ObserveSendOut(Send(v, actor, 48, 8))!.Cue);
        Assert.NotNull(b.ObserveSendOut(Send(v with { ExecutionId = "next-owner" }, actor, 48))!.Cue);
        Assert.Equal(rng, v.RandomState);
    }

    [Theory]
    [InlineData(10, 20, PrimaryStatusCondition.None, "SOURCE_PCM_MODE_AVAILABLE")]
    [InlineData(10, 21, PrimaryStatusCondition.None, "SOURCE_PCM_MODE_AVAILABLE")]
    [InlineData(0, 21, PrimaryStatusCondition.None, "INVALID_HP")]
    [InlineData(21, 21, PrimaryStatusCondition.Poison, "SOURCE_PCM_MODE_AVAILABLE")]
    [InlineData(22, 21, PrimaryStatusCondition.None, "INVALID_HP")]
    [InlineData(0, 0, PrimaryStatusCondition.None, "INVALID_HP")]
    public void WeakSendOutUsesTheModeResourceAndInvalidHpRemainsSilent(ushort hp, ushort max, PrimaryStatusCondition status, string expected)
    {
        var b = new SourceCryBoundary001();
        var result = b.ObserveSendOut(Send(View() with { PlayerHp = hp, PlayerMaxHp = max, PlayerStatus = status }, 0, 48))!;
        Assert.Equal(expected, result.Status);
        if (expected == "INVALID_HP") { Assert.Null(result.Cue); return; }
        Assert.Equal("CRY_MODE_WEAK", result.Cue!.Mode);
        Assert.Equal("res://BattleCriesOriginal002/252-weak.wav", result.Cue.Resource);
        Assert.True(result.Cue.VolumeRendered);
        Assert.True(result.Cue.DucksBattleMusic);
    }

    [Fact]
    public void FirstGreenHpAboveIntegerHalfThresholdIsNormal()
    {
        var b = new SourceCryBoundary001();
        Assert.Equal("CRY_MODE_NORMAL", b.ObserveSendOut(Send(View() with { PlayerHp = 11, PlayerMaxHp = 21 }, 0, 48))!.Cue!.Mode);
    }

    [Fact]
    public void WildAppearanceIgnoresTheBallReleaseModePredicate()
    {
        var b = new SourceCryBoundary001();
        var view = View() with { OpponentHp = 4, OpponentStatus = PrimaryStatusCondition.Sleep, Opponent=SpeciesId.Duskull };
        var clip = new BattleVisualEvent003(7, BattleVisualKind003.WildEntrance, 1, 36, view, view);
        var sample = new BattleVisualSample003(view, clip, 24, true, BattleTransition003.Slice, null, 0);
        Assert.Null(b.ObserveSendOut(sample));
        var cry = b.ObserveSendOut(sample with { Tick = 25 })!.Cue!;
        Assert.Equal("CRY_MODE_NORMAL", cry.Mode);
        Assert.Equal("res://PokedexOriginal002/cries/355.wav", cry.Resource);
        Assert.Equal(25, cry.SourcePan);
        Assert.Null(b.ObserveSendOut(sample with { Tick = 30 }));
    }

    [Theory]
    [InlineData(0,false,"CRY_MODE_FAINT",-25)]
    [InlineData(1,false,"CRY_MODE_FAINT",25)]
    [InlineData(0,true,"CRY_MODE_NORMAL",25)]
    [InlineData(1,true,"CRY_MODE_FAINT",25)]
    public void FaintCrySelectsTheCorrectControllerAndOnlyPlaysOnce(int actor,bool wally,string mode,int pan)
    {
        var b = new SourceCryBoundary001();
        var view = View() with { CatchTutorial002 = wally, PlayerHp = (ushort)(actor == 0 ? 0 : 20),
            OpponentHp = (ushort)(actor == 1 ? 0 : 14) };
        var clip = new BattleVisualEvent003(7, BattleVisualKind003.Faint, actor, 97, view, view);
        var sample = new BattleVisualSample003(view, clip, 0, true, BattleTransition003.Slice, null, 0);
        var cry = b.ObserveFaint(sample)!.Cue!;
        Assert.Equal(mode, cry.Mode);
        Assert.Equal(pan, cry.SourcePan);
        Assert.Equal(actor==0?SpeciesId.Treecko:SpeciesId.Zigzagoon,cry.Species);
        Assert.Equal(mode=="CRY_MODE_FAINT",cry.VolumeRendered);
        Assert.True(cry.DucksBattleMusic);
        Assert.Equal(120,cry.SourceVolume);
        Assert.Null(b.ObserveFaint(sample with{Tick=64}));
        Assert.Null(b.ObserveFaint(sample with{Tick=66}));
        Assert.Null(b.ObserveSendOut(sample));
    }

    [Fact]
    public void FaintAndMoveClipsNeverEmitSendOutCries()
    {
        var b = new SourceCryBoundary001(); var v = View();
        foreach (var kind in new[] { BattleVisualKind003.Faint, BattleVisualKind003.Move, BattleVisualKind003.Recall, BattleVisualKind003.Return })
        {
            var sample = new BattleVisualSample003(v, new(1, kind, 0, 49, v, v), 40, true, BattleTransition003.Slice, null, 0);
            Assert.Null(b.ObserveSendOut(sample));
        }
        Assert.Null(b.ObserveSendOut(null)); Assert.Null(b.ObserveStarter(null));
    }

    [Theory]
    [InlineData(SpeciesId.Treecko)]
    [InlineData(SpeciesId.Torchic)]
    [InlineData(SpeciesId.Mudkip)]
    [InlineData(SpeciesId.Poochyena)]
    [InlineData(SpeciesId.Zigzagoon)]
    [InlineData(SpeciesId.Wurmple)]
    public void OnlyExplicitOriginalSixSpeciesResolve(SpeciesId species)
    {
        Assert.StartsWith("res://AudioCampaign001/", SourceCryBoundary001.Resource(species)!);
    }
}
