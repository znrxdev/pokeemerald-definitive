using System.Text.Json;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignServiceCompiler001Tests
{
    [Theory]
    [InlineData("Entry::\n call First\n end\nFirst::\n call Second\nTail:\n setvar VAR_RESULT, 42\n return\nSecond::\n return\n")]
    [InlineData("Entry::\n call First\n end\nFirst::\nAlias:\n setvar VAR_RESULT, 42\n return\n")]
    public void SourceFallthroughSurvivesReachabilityOrderAndEmptyAliases(string source)
    {
        var program=NativeSourceControlFlowCompiler.Compile("Entry",Fixture(source));
        Assert.True(program.IsSupported,string.Join(",",program.UnsupportedCommands));
        var executor=new EventScriptExecutor(program.Operations);
        executor.RunUntilSuspendedOrComplete(()=>null);
        Assert.Equal(WorldEventPhase.Completed,executor.Context.Phase);
        Assert.Equal(42,executor.Context.Vars["VAR_RESULT"]);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("[\"ITEM_POTION\",\"ITEM_POTION\"]")]
    [InlineData("[\"ITEM_POTION\",\"ITEM_ANTIDOTE\",\"ITEM_AWAKENING\",\"ITEM_PARALYZE_HEAL\"]")]
    public void PublishedShopConsumerMismatchIsRejectedBeforeAnyPrefixFlag(string json)
    {
        var program=new UnifiedSourceProgram("Entry","linear-event","test/shop",1,new('a',64),
            [new(EventOpCode.LockAll),new(EventOpCode.SetFlag,"FLAG_BAD_PREFIX"),new(EventOpCode.Special,"Pokemart:OldaleTown_Mart_Pokemart_Basic",Argument2:json),new(EventOpCode.ReleaseAll),new(EventOpCode.End)],[]);
        var content=new EventContentCatalog(new(1,[new("Entry",DataDrivenEventProgramCodec.FromCompiled(program),null)],[],new('a',64)),sceneServicesEnabled:true);
        var world=new WorldState("MAP_INSIDE_OF_TRUCK",2,2,Facing.Down,LegalNewGameTests.Content().Maps);
        var state=ApplicationGameState.Empty(1);var rng=state.RandomState;
        var events=new WorldEventSession(world,new(),content,state);
        Assert.False(events.RunMapCallback(world.CurrentMap,"Entry").Accepted);
        Assert.False(world.HasFlag("FLAG_BAD_PREFIX"));Assert.Equal(rng,state.RandomState);Assert.Empty(state.Inventory.Snapshot());
    }
    private static string Fixture(string scripts)
    {
        string root = Path.Combine(Path.GetTempPath(), "campaign-service-source001-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "data/maps/LittlerootTown"));
        Directory.CreateDirectory(Path.Combine(root, "include/constants"));
        File.WriteAllText(Path.Combine(root, "data/maps/LittlerootTown/scripts.inc"), scripts);
        File.WriteAllText(Path.Combine(root, "include/constants/field_specials.h"),
            "enum PCLocation { PC_LOCATION_OTHER, PC_LOCATION_BRENDANS_HOUSE, PC_LOCATION_MAYS_HOUSE, PC_LOCATION_PLAYER_HOUSE_FRLG };\n");
        return root;
    }

    private const string Stocks = "\nStockBasic:\n .2byte ITEM_POTION\n .2byte ITEM_ANTIDOTE\n pokemartlistend\nStockExpanded:\n .2byte ITEM_POKE_BALL\n .2byte ITEM_POTION\n .2byte ITEM_ANTIDOTE\n pokemartlistend\n";

    [Fact]
    public void SourcePokemartKeepsFlagBranchAndVerifiedOrderedStock()
    {
        string root = Fixture("Entry::\n lock\n goto_if_set FLAG_ADVENTURE_STARTED, Expanded\n pokemart StockBasic\n release\n end\nExpanded::\n pokemart StockExpanded\n release\n end\n" + Stocks);
        var compiled = NativeSourceScriptCompiler.Compile("Entry", root);
        Assert.True(compiled.IsSupported, string.Join(",", compiled.UnsupportedCommands));
        Assert.Contains(compiled.Operations, op => op.Code == EventOpCode.BranchIfFlagSet && op.Argument == "FLAG_ADVENTURE_STARTED");
        var stock = compiled.Operations.Where(op => op.Code == EventOpCode.Special).ToArray();
        Assert.Equal(new[] { "Pokemart:StockBasic", "Pokemart:StockExpanded" }, stock.Select(op => op.Argument));
        Assert.Equal(new[] { "ITEM_POTION", "ITEM_ANTIDOTE" }, JsonSerializer.Deserialize<string[]>(stock[0].Argument2));
        Assert.Equal(new[] { "ITEM_POKE_BALL", "ITEM_POTION", "ITEM_ANTIDOTE" }, JsonSerializer.Deserialize<string[]>(stock[1].Argument2));
    }

    [Fact]
    public void LinearPokemartUsesTheSameValidatedServiceBoundary()
    {
        string root = Fixture("Entry::\n pokemart StockBasic\n end\n" + Stocks);
        var compiled = NativeSourceEventCompiler.Compile("Entry", root);
        Assert.True(compiled.IsSupported);
        Assert.Equal(EventOpCode.Special, compiled.Operations[0].Code);
        Assert.Equal("Pokemart:StockBasic", compiled.Operations[0].Argument);
    }

    [Theory]
    [InlineData("StockBasic:\n .2byte ITEM_POTION\n")]
    [InlineData("StockBasic:\n .2byte ITEM_POTION\n .2byte ITEM_POTION\n pokemartlistend\n")]
    [InlineData("StockBasic:\n .if UNKNOWN_CONFIG\n .2byte ITEM_POTION\n .endif\n pokemartlistend\n")]
    [InlineData("#if UNKNOWN_CONFIG\nStockBasic:\n .2byte ITEM_POTION\n pokemartlistend\n#endif\n")]
    [InlineData("StockBasic:\n .2byte ITEM_POTION + 1\n pokemartlistend\n")]
    public void MissingAmbiguousOrUnresolvedListsFailBeforeServiceEmission(string stock)
    {
        string root = Fixture("Entry::\n pokemart StockBasic\n end\n" + stock);
        Assert.ThrowsAny<Exception>(() => SourceCampaignServiceLowering001.Pokemart(root, "StockBasic"));
    }

    [Theory]
    [InlineData("../StockBasic")]
    [InlineData("StockBasic, StockExpanded")]
    [InlineData("StockBasic:evil")]
    public void StockLabelCannotBeAPathOrAmbiguousArgument(string name)
    {
        string root = Fixture("Entry::\n end\n" + Stocks);
        Assert.Throws<NotSupportedException>(() => SourceCampaignServiceLowering001.Pokemart(root, name));
    }

    [Fact]
    public void BedroomPcLocationComesFromVerifiedSourceEnum()
    {
        string root = Fixture("Entry::\n setvar VAR_0x8004, PC_LOCATION_BRENDANS_HOUSE\n special BedroomPC\n return\n");
        var compiled = NativeSourceControlFlowCompiler.Compile("Entry", root);
        Assert.True(compiled.IsSupported);
        Assert.Contains(compiled.Operations, op => op.Code == EventOpCode.SetVar && op.Argument == "VAR_0x8004" && op.Value == 1);
        File.WriteAllText(Path.Combine(root, "include/constants/field_specials.h"),
            "enum PCLocation { PC_LOCATION_OTHER=2, PC_LOCATION_BRENDANS_HOUSE };\n");
        Assert.Throws<NotSupportedException>(() => NativeSourceControlFlowCompiler.Compile("Entry", root));
    }

    [Theory]
    [InlineData("Entry::\n .if UNKNOWN_CONFIG\n setvar VAR_RESULT, 1\n .endif\n end\n")]
    [InlineData("#if UNKNOWN_CONFIG\nEntry::\n setvar VAR_RESULT, 1\n end\n#else\nOther::\n end\n#endif\n")]
    public void UnresolvedSourceConditionsAreNotSilentlyExecuted(string source)
    {
        string root = Fixture(source);
        Assert.False(NativeSourceEventCompiler.Compile("Entry", root).IsSupported);
        Assert.False(NativeSourceControlFlowCompiler.Compile("Entry", root).IsSupported);
    }

    [Theory]
    [InlineData("data/event_scripts.s")]
    [InlineData("data/scripts/mart_clerk.inc")]
    [InlineData("data/text/pc.inc")]
    public void SharedAssemblyDialogueImportsWithoutCopyingOrRewritingItsText(string relative)
    {
        string root = Fixture("Entry::\n end\n");
        string path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "SourceText::\n .string \"{PLAYER} booted up\\n\"\n .string \"the PC.$\"\n");
        var dialogue = SourceDialogueImporter.Import("SourceText", root);
        Assert.Equal(relative, dialogue.SourcePath);
        Assert.Equal("{PLAYER} booted up\\nthe PC.", dialogue.RawText);
        Assert.Equal("{PLAYER} booted up\nthe PC.", dialogue.DisplayText);
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))), dialogue.SourceSha256);
    }

    [Fact]
    public void AmbiguousUnterminatedAndConditionalDialogueDefinitionsAreRejected()
    {
        string root = Fixture("Text::\n .string \"Original.$\"\n");
        Directory.CreateDirectory(Path.Combine(root, "data/text"));
        string path = Path.Combine(root, "data/text/pc.inc");
        File.WriteAllText(path, "Text::\n .string \"Conflicting.$\"\n");
        Assert.Throws<InvalidDataException>(() => SourceDialogueImporter.Import("Text", root));
        File.WriteAllText(path, "Other::\n .string \"Missing terminator\"\n");
        Assert.Throws<InvalidDataException>(() => SourceDialogueImporter.Import("Other", root));
        File.WriteAllText(path, "#if UNKNOWN_CONFIG\nOther::\n .string \"Conditional.$\"\n#endif\n");
        Assert.Throws<NotSupportedException>(() => SourceDialogueImporter.Import("Other", root));
    }
}
