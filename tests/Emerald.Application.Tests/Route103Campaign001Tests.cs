using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using System.Text.Json;
using Xunit;
namespace Emerald.Application.Tests;

public sealed class Route103Campaign001Tests
{
    [Theory]
    [InlineData(PlayerAvatar.Brendan, 0)]
    [InlineData(PlayerAvatar.Brendan, 1)]
    [InlineData(PlayerAvatar.Brendan, 2)]
    [InlineData(PlayerAvatar.May, 0)]
    [InlineData(PlayerAvatar.May, 1)]
    [InlineData(PlayerAvatar.May, 2)]
    public void LegalOpeningOrdinaryWildMotherHealSourceConnectionsAndActualRivalPersist(PlayerAvatar avatar, int starter)
    {
        var s = LegalNewGameTests.New(avatar);
        var plan = new CampaignRoute103AcceptanceReplay002(avatar, starter);
        var menu = new TrainerBattleMenu098(s.Events!);
        var stages = new HashSet<string>();
        bool battle = false;
        for (int tick = 0; tick < 150000 && !plan.Complete(s); tick++)
        {
            var d = plan.Decide(s, menu.Snapshot);
            stages.Add(d.Stage);
            var e = s.Events!;
            if (d.SourceAnswer is { } answer && e.Choice is { } c)
                e.SelectChoice(c.ExecutionId, c.Revision, answer);
            else if (d.CancelNickname && e.Nickname is { } n)
                e.SubmitNickname(n.ExecutionId, null);
            else if (d.BattleCommand is { } command)
            {
                if (s.WildMenu?.Snapshot is { } v)
                    Assert.True(s.SubmitWildCommand(v.ExecutionId, v.Revision, command));
                else if (menu.Snapshot is { } t)
                {
                    battle = true;
                    Assert.True(menu.Handle(t.ExecutionId, t.Revision, command));
                }
                else if (e.StarterBattle?.Snapshot is { } starterView)
                    e.SubmitStarterCommand(starterView.ExecutionId, starterView.Revision, command);
            }
            else if (d.Confirm && e.Clock.Snapshot is not null)
                e.Clock.Confirm();
            else if (d.Confirm || d.Interact)
                EventProductCommands.Activate(s);
            s.Tick(d.Direction);
            Assert.Null(s.WildFailure);
            Assert.NotEqual("Blocked", s.Lifecycle?.Phase);
            Assert.False(e.Snapshot.LastResult.StartsWith("EventFailed"), e.Snapshot.LastResult + " stage=" + plan.Stage + " " + JsonSerializer.Serialize(s.Snapshot));
        }
        Assert.True(plan.Complete(s), "stage=" + plan.Stage + " " + JsonSerializer.Serialize(s.Snapshot) + " " + s.Events!.Snapshot.LastResult);
        Assert.True(battle);
        Assert.Contains(s.Signals, x => x.Kind == "WildBattleReturned" && x.Detail == "Won");
        Assert.Equal("MAP_ROUTE103", s.Snapshot.Map);
        Assert.Equal(4, s.WorldSnapshot.Vars["VAR_BIRCH_LAB_STATE"]);
        Assert.Equal(1, s.WorldSnapshot.Vars["VAR_OLDALE_RIVAL_STATE"]);
        Assert.Contains("FLAG_HIDE_ROUTE_103_RIVAL", s.WorldSnapshot.Flags);
        Assert.DoesNotContain(s.Actors, a => a.LocalId == "LOCALID_ROUTE103_RIVAL");
        Assert.Equal(3300u, s.GameState.Wallet.Money);
        Assert.Empty(s.GameState.Inventory.Snapshot());
        Assert.Equal(s.GameState.PlayerIdentity!.OriginalTrainerId, s.Party.Active!.OriginalTrainerId);
        var request = s.Events!.TrainerBattles!.Request!;
        Assert.True(request.NoIntroContinue131);
        Assert.Equal("TRAINER_" + (avatar == PlayerAvatar.Brendan ? "MAY" : "BRENDAN") + "_ROUTE_103_" + new[] { "TREECKO", "TORCHIC", "MUDKIP" }[starter], request.TrainerSymbol);
        Assert.True(s.Party.Active.Pokemon.Level >= 8);
        string dir = Path.Combine(Path.GetTempPath(), "Route103001", Guid.NewGuid().ToString("N"));
        var store = new GameSaveStore(dir);
        var saved = store.Save("campaign.json", s);
        Assert.True(saved.Success, saved.Reason);
        var loaded = store.Load("campaign.json", s);
        Assert.True(loaded.Success, loaded.Reason);
        Assert.Equal(s.GameState.RandomState, loaded.Candidate!.GameState.RandomState);
        Assert.Equal(JsonSerializer.Serialize(s.CaptureCampaignState()), JsonSerializer.Serialize(loaded.Candidate.CaptureCampaignState()));
        Assert.Equal(JsonSerializer.Serialize(s.CaptureGameSave()), JsonSerializer.Serialize(loaded.Candidate.CaptureGameSave()));
        var copy = loaded.Candidate;
        var rng = copy.GameState.RandomState;
        uint money = copy.GameState.Wallet.Money;
        for (int i = 0; i < 20; i++)
            copy.Tick(null);
        copy.Interact();
        Assert.Equal(money, copy.GameState.Wallet.Money);
        Assert.Equal(rng, copy.GameState.RandomState);
        Assert.DoesNotContain(copy.Actors, a => a.LocalId == "LOCALID_ROUTE103_RIVAL");
    }
    [Theory]
    [InlineData("TREECKO", 255)]
    [InlineData("TORCHIC", 258)]
    [InlineData("MUDKIP", 252)]
    public void SixSourceRivalTeamsUseOneAppropriateStarterLevelFiveIvZeroAndExactAiFlags(string player, int species)
    {
        foreach (string gender in new[] { "MAY", "BRENDAN" })
        {
            string id = "TRAINER_" + gender + "_ROUTE_103_" + player;
            var team = SourceTrainerParties099.GenerateFromVerifiedLocalState(id, new Sfc32Random(0).Capture());
            var member = team.Party.Active!;
            Assert.Single(team.Party.Slots.OfType<PartyPokemon>());
            Assert.Equal(species, (int)member.Pokemon.Species);
            Assert.Equal(5, member.Pokemon.Level);
            Assert.Equal(NatureId.Hardy, member.Pokemon.Nature);
            Assert.Equal(new IndividualValues(0, 0, 0, 0, 0, 0), member.Pokemon.IVs);
            Assert.Null(member.HeldItem);
            Assert.Equal(gender == "BRENDAN" && player == "TREECKO" ? (TrainerAiFlags)11 : TrainerAiFlags.BasicTrainer, SourceTrainerParties099.CampaignAiFlags(id));
        }
    }
    [Fact]
    public void FarJumpUsesTwoTilesThirtyTwoTicksAndSourceHighArc()
    {
        var i = NativeSourceMovementCompiler.DecodeTimed("jump_2_down");
        Assert.True(i.Supported);
        Assert.Equal(SourceMovementKind.JumpFar, i.Kind);
        Assert.Equal(Facing.Down, i.Direction);
        Assert.Equal(32, i.DurationTicks);
        Assert.Equal(-4, SourceMovementRules.FarJumpOffsetY(1));
        Assert.Equal(-12, SourceMovementRules.FarJumpOffsetY(14));
        Assert.Equal(0, SourceMovementRules.FarJumpOffsetY(32));
    }
    [Fact]
    public void SixRivalGenerationProfilesMatchIndependentSemanticCrcPersonalityAndWorldRngVectors()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Corpus/route103-semantic-oracle-001.json")));
        foreach (var v in doc.RootElement.GetProperty("Vectors").EnumerateArray())
        {
            var r = new Sfc32Random(v.GetProperty("WorldSeed").GetUInt32());
            var (party, trace) = TrainerSeedContractV1.Generate(v.GetProperty("Symbol").GetString()!, v.GetProperty("PlayerOtid").GetUInt32(), ref r);
            var mon = party.Party.Active!;
            Assert.Equal(v.GetProperty("ProfileCrc32").GetUInt32(), trace.ProfileCrc32);
            Assert.Equal(v.GetProperty("ProfileSha256").GetString(), trace.ProfileSha256);
            Assert.Equal(v.GetProperty("LocalSeed").GetUInt32(), trace.LocalSeed);
            Assert.Equal(v.GetProperty("Personality").GetUInt32(), mon.Personality);
            Assert.Equal(v.GetProperty("EnemyOtid").GetUInt32(), Assert.Single(trace.EnemyOtidDraws));
            var after = v.GetProperty("WorldAfter");
            Assert.Equal(new Sfc32State(after[0].GetUInt32(), after[1].GetUInt32(), after[2].GetUInt32(), after[3].GetUInt32(), after[4].GetUInt32()), r.Capture());
            Assert.Equal(v.GetProperty("NextWorld").GetUInt32(), r.Next32());
            Assert.Equal(v.GetProperty("Species").GetUInt16(), (ushort)mon.Pokemon.Species);
            Assert.Equal(v.GetProperty("Ability").GetUInt16(), mon.Pokemon.AbilityId);
            // The retained GEN9 vectors still govern identity and RNG. The opening now uses the separate Emerald move table.
            int[] emeraldMoves = mon.Pokemon.Species switch
            {
                SpeciesId.Treecko => [1, 43],
                SpeciesId.Torchic => [10, 45],
                SpeciesId.Mudkip => [33, 45],
                _ => throw new InvalidDataException()
            };
            Assert.Equal(emeraldMoves, mon.Moves.Select(m => m.MoveId));
            var stats = mon.Pokemon.CalculateStats();
            Assert.Equal(v.GetProperty("Stats").EnumerateArray().Select(e => e.GetInt32()), new[] { (int)stats.Hp, stats.Attack, stats.Defense, stats.Speed, stats.SpecialAttack, stats.SpecialDefense });
        }
    }

    [Fact]
    public void FlagGuardProfileHasExplicitSchemaAndRejectsWritesBeforeAnyEffects()
    {
        string root = Path.Combine(Path.GetTempPath(), "Route103Guards001", Guid.NewGuid().ToString("N"));
        string dir = Path.Combine(root, "data/maps/LittlerootTown");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "scripts.inc");
        File.WriteAllText(path, "Entry::\n goto_if_set FLAG_LATER, Later\n setvar VAR_EARLY, 1\n end\nLater::\n missing_native_capability\n end\n");
        var program = NativeSourceScriptCompiler.Compile("Entry", root, entryConditions: new Dictionary<string, int> { { "FLAG_LATER", 0 } });
        Assert.True(program.IsSupported);
        var data = DataDrivenEventProgramCodec.FromCompiled(program);
        Assert.Equal(3, data.SchemaVersion);
        Assert.Equal("control-flow-constraints-v2", data.Backend);
        Assert.Throws<NotSupportedException>(() => DataDrivenEventProgramCodec.ToCompiled(data with { SchemaVersion = 2 }));
        var content = new EventContentCatalog(new(1, [new("Entry", data, null)], [], new string('a', 64)));
        var maps = LegalNewGameTests.Content().Maps;
        var world = new WorldState("MAP_INSIDE_OF_TRUCK", 2, 2, Facing.Down, maps);
        Assert.Equal(2, content.GetExecutable("Entry", world).Operations.Count);
        world.SetFlag("FLAG_LATER");
        Assert.Throws<NotSupportedException>(() => content.GetExecutable("Entry", world));
        Assert.Equal(0, world.GetVar("VAR_EARLY"));
        File.WriteAllText(path, "Entry::\n setflag FLAG_LATER\n end\n");
        Assert.Throws<NotSupportedException>(() => NativeSourceScriptCompiler.Compile("Entry", root, entryConditions: new Dictionary<string, int> { { "FLAG_LATER", 0 } }));
        File.WriteAllText(path, "Entry::\n switch VAR_STORY\n end\n");
        Assert.Throws<NotSupportedException>(() => NativeSourceScriptCompiler.Compile("Entry", root, entryConditions: new Dictionary<string, int> { { "VAR_0x8000", 0 } }));
    }

}
