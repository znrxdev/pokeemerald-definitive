using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignPokemonSummary005Tests
{
    // These are explicit unit fixtures, never offered as a legal campaign acquisition.
    private static PartyPokemon Member(uint personality = 0xAABBCCDD) => PartyPokemon.Create(personality,
        new(SpeciesId.Treecko, 5, 136, NatureId.Adamant, default, default, 65),
        [new((int)MoveId.Pound, 7, 35), new((int)MoveId.Leer, 12, 30)]) with
    {
        OriginalTrainerId = 0x12340042,
        Origin005 = new("HOENN", 0, 5, 16, 3, 1, 50, 0, 0, false, false)
    };

    private static CampaignPokemonSummary005 View(PartyPokemon member, uint owner = 0x12340042,
        string name = "HOENN", PlayerAvatar avatar = PlayerAvatar.Brendan)
        => CampaignPokemonSummary005.Create(member, 0, null, null, new(owner), name, avatar);

    [Fact]
    public void SourceMetadataRetainsAllMovesAndTheEffectiveHoennOrder()
    {
        var metadata = CampaignSummaryMetadata005.Instance;
        Assert.Equal(839, metadata.MoveCount);
        Assert.Equal(1, metadata.Dex("SPECIES_TREECKO"));
        Assert.Equal(4, metadata.Dex("SPECIES_TORCHIC"));
        Assert.Equal(7, metadata.Dex("SPECIES_MUDKIP"));
        // P_NEW_EVOS_IN_REGIONAL_DEX and P_GALARIAN_FORMS insert Obstagoon.
        Assert.Equal(30, metadata.Dex("SPECIES_RALTS"));
        Assert.Equal("ROUTE 101", metadata.Location(16)); // region_map_sections.json, unmodified source spelling
        var pound = metadata.Move(1);
        Assert.Equal("Pounds the foe with\nforelegs or tail.", pound.Description);
        Assert.Equal("TOUGH", pound.ContestCategory);
        Assert.Equal(4, pound.Appeal);
        Assert.Equal(0, pound.Jam);
        Assert.Equal("for 4 or 5 turns.", metadata.Move((int)MoveId.Bind).Description.Split('\n').Last());
        Assert.Throws<NotSupportedException>(() => metadata.Move(99999));
    }

    [Fact]
    public void SummaryUsesNativeLowOtidNameAndGenderToSelectItsMemo()
    {
        var member = Member();
        var view = View(member, 0xABCD0042);
        Assert.True(view.OwnerMatches);
        Assert.False(view.CanRename); // same low16 is sufficient for memo, not for renaming.
        Assert.True(View(member).CanRename);
        Assert.Equal("gText_XNatureMetAtYZ", view.MemoTemplate);
        Assert.Equal("ROUTE 101", view.MetLocation);
        Assert.Equal("HOENN", view.Member.Origin005!.TrainerName);
        Assert.False(View(member, name: "OTHER").OwnerMatches);
        Assert.False(View(member, avatar: PlayerAvatar.May).OwnerMatches);
        Assert.False(View(member, owner: 0x12340043).OwnerMatches);
        Assert.Equal("gText_XNatureProbablyMetAt", View(member, name: "OTHER").MemoTemplate);
        Assert.Same(member.Origin005, view.Member.Origin005);
    }

    [Fact]
    public void FixedStatsExperienceGenderAndMovesAreIndependentOfRendering()
    {
        var view = View(Member());
        Assert.Equal(new DerivedStats(19, 9, 8, 12, 9, 10), view.Stats);
        Assert.Equal("Adamant", view.Nature.Name);
        Assert.Equal("STAT_ATK", view.Nature.Up);
        Assert.Equal("STAT_SPATK", view.Nature.Down);
        Assert.Equal("Overgrow", view.Ability.Name);
        Assert.Equal(BattleDisplayGender001.Male, view.Gender);
        Assert.Equal(135u, view.Experience.LevelStart);
        Assert.Equal(179u, view.Experience.NextLevelStart);
        Assert.Equal(1, view.ExperiencePixels); // one EXP is below a pixel; source minimum is 1.
        Assert.Equal(7, view.Moves[0].Pp);
        Assert.Equal(35, view.Moves[0].MaxPp);
        Assert.Equal(40, view.Moves[0].Power);
        Assert.Equal(100, view.Moves[0].Accuracy);
        Assert.Equal(PokemonType.Normal, view.Moves[0].Type);
        Assert.Equal("Physical", view.Moves[0].Category);
    }

    [Fact]
    public void ShinyUsesTheOriginalIdentityXorAndThePersistedModifier()
    {
        var member = Member(0x12340042);
        Assert.True(View(member).Shiny);
        Assert.False(View(member with { Origin005 = member.Origin005! with { ShinyModifier = true } }).Shiny);
        Assert.False(View(member with { Personality = 0x1234004A }).Shiny); // XOR is exactly 8.
        Assert.True(View(member with { Personality = 0x12340045 }).Shiny); // XOR is 7.
    }

    [Fact]
    public void LegacyDataRemainsAbsentRatherThanFabricatingAcquisitionOrShinyModifier()
    {
        var view = View(Member() with { Origin005 = null });
        Assert.False(view.AcquisitionKnown);
        Assert.Null(view.Member.Origin005);
        Assert.Null(view.Shiny);
        Assert.False(view.OwnerMatches);
        Assert.Equal("MISSING_IN_LEGACY_SAVE", view.MemoTemplate);
        Assert.Null(view.MetLocation);
    }

    [Fact]
    public void FourPagesDoNotWrapAndMoveSwapPreservesIdentityPpRngAndSave()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var state = session.GameState;
        var member = Member();
        state.Party.Add(member);
        state.Party.SelectActive(0);
        var random = state.RandomState;
        var menus = new CampaignMenuSession001(state, () => false, playerName: () => "HOENN");
        menus.OpenField();
        Press(menus, CampaignMenuCommand001.Confirm); // Pokémon
        Press(menus, CampaignMenuCommand001.Confirm); // member
        Press(menus, CampaignMenuCommand001.Confirm); // Summary
        Press(menus, CampaignMenuCommand001.Left);
        Assert.Equal(0, menus.Snapshot.Summary!.Page);
        Press(menus, CampaignMenuCommand001.Right);
        Press(menus, CampaignMenuCommand001.Right);
        Press(menus, CampaignMenuCommand001.Right);
        Press(menus, CampaignMenuCommand001.Right);
        Assert.Equal(3, menus.Snapshot.Summary!.Page);
        Press(menus, CampaignMenuCommand001.Left);
        Press(menus, CampaignMenuCommand001.Confirm); // inspect first move
        Press(menus, CampaignMenuCommand001.Confirm); // start swapping
        Press(menus, CampaignMenuCommand001.Down);
        Press(menus, CampaignMenuCommand001.Confirm); // commit swap
        Assert.Equal(member.Moves.Reverse(), state.Party.Active!.Moves);
        Assert.Equal(member.Personality, state.Party.Active.Personality);
        Assert.Equal(member.OriginalTrainerId, state.Party.Active.OriginalTrainerId);
        Assert.Equal(member.Origin005, state.Party.Active.Origin005);
        Assert.Equal(random, state.RandomState);
        Press(menus, CampaignMenuCommand001.Cancel); // close move inspection
        Press(menus, CampaignMenuCommand001.Cancel); // return to Party
        Assert.Equal("Party", menus.Page);
        var folder = Path.Combine(Path.GetTempPath(), "Summary005", Guid.NewGuid().ToString("N"));
        var store = new GameSaveStore(folder);
        Assert.True(store.Save("source-menu.json", session).Success);
        var restored = store.Load("source-menu.json", session);
        Assert.True(restored.Success, restored.Reason);
        Assert.Equal(state.Party.Active.Moves, restored.Candidate!.Party.Active!.Moves);
        Assert.Equal(member.Origin005, restored.Candidate.Party.Active.Origin005);
        Assert.Equal(random, restored.Candidate.GameState.RandomState);
    }

    private static void Press(CampaignMenuSession001 menus, CampaignMenuCommand001 command)
        => Assert.True(menus.Handle(menus.Snapshot.Revision, command));

    [Theory]
    [InlineData(PlayerAvatar.Brendan)]
    [InlineData(PlayerAvatar.May)]
    public void ContinueMenusReadRestoredWorldIdentityRatherThanConstructionTimeDefaults(PlayerAvatar avatar)
    {
        var session = LegalNewGameTests.New(avatar);
        LegalNewGameTests.SettleTruck(session);
        var member = Member() with
        {
            OriginalTrainerId = session.GameState.PlayerIdentity!.OriginalTrainerId,
            Origin005 = Member().Origin005! with { TrainerGender = (byte)avatar }
        };
        session.Party.Add(member);
        session.Party.SelectActive(0);
        var folder = Path.Combine(Path.GetTempPath(), "SummaryContinue005", Guid.NewGuid().ToString("N"));
        var store = new GameSaveStore(folder);
        Assert.True(store.Save("identity.json", session).Success);
        var restored = store.Load("identity.json", session);
        Assert.True(restored.Success, restored.Reason);
        var menus = restored.Candidate!.Events!.Menus001!;
        Assert.Equal(avatar, menus.Snapshot.Avatar);
        menus.OpenField();
        Press(menus, CampaignMenuCommand001.Confirm);
        Press(menus, CampaignMenuCommand001.Confirm);
        Press(menus, CampaignMenuCommand001.Confirm);
        Assert.True(menus.Snapshot.Summary!.OwnerMatches);
        Assert.Equal("gText_XNatureMetAtYZ", menus.Snapshot.Summary.MemoTemplate);
        Assert.Equal(avatar, menus.Snapshot.Avatar);
    }
}
