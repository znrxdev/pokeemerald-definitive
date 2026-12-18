using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class ImportedGiftTests
{
    [Fact]
    public void StandaloneSourcePreservesFailureAndSuccessContinuations()
    {
        var root = Directory.CreateTempSubdirectory("gift-");
        try
        {
            var map = root.CreateSubdirectory("data/maps/Harbor");
            File.WriteAllText(Path.Combine(map.FullName, "scripts.inc"),
                """
                Harbor_Gift::
                    checkitem ITEM_GREAT_BALL
                    giveitem ITEM_GREAT_BALL
                    copyobjectxytoperm LOCALID_GUIDE
                    end
                """);
            var program = NativeSourceScriptCompiler.Compile("Harbor_Gift", root.FullName);
            Assert.True(program.IsSupported, string.Join(", ", program.UnsupportedCommands));
            var ops = program.Operations;
            Assert.Contains(ops, op => op.Argument == "CheckSourceItem002:ITEM_GREAT_BALL:1");
            var gift = Assert.Single(ops, op => op.Code == EventOpCode.AuthoredGiveItem);
            Assert.Equal((int)ItemId.GreatBall, gift.Value);
            Assert.Equal(1, gift.Value2);
            int failure = int.Parse(gift.Target, System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal(new EventOperation(EventOpCode.SetVar, "VAR_RESULT", 0), ops[failure]);
            Assert.Equal(new EventOperation(EventOpCode.SetVar, "VAR_RESULT", 1), ops[failure - 2]);
            Assert.Contains(ops, op => op.Code == EventOpCode.SetObjectPermanentPosition &&
                op.Argument == "current" && op.Target == "LOCALID_GUIDE");
            File.WriteAllText(Path.Combine(map.FullName, "scripts.inc"), "Harbor_Gift::\n giveitem VAR_0x8008\n end\n");
            Assert.Throws<NotSupportedException>(() => NativeSourceScriptCompiler.Compile("Harbor_Gift", root.FullName));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("ITEM_HM_CUT")]
    [InlineData("ITEM_HM_FLASH")]
    [InlineData("ITEM_DEVON_PARTS")]
    [InlineData("ITEM_LETTER")]
    [InlineData("ITEM_GREAT_BALL")]
    public void LiteralGiftUsesTheCampaignInventory(string symbol)
    {
        var world = new WorldState("MAP_ROUTE101", 6, 13, Facing.Left, LegalNewGameTests.Content().Maps);
        var state = ApplicationGameState.Empty(42);
        var service = new AuthoredPartyEvents(state, world, new(state.Party));
        var item = ItemCatalog.ResolveRuntimeId(symbol);
        Assert.True(service.TryGiveItem((ushort)item, 1, bufferGift: true));
        Assert.Equal(1, state.Inventory.Count(item));
        Assert.Equal("1", world.TextVariables["STR_VAR_1"]);
        Assert.NotEmpty(world.TextVariables["STR_VAR_2"]);
        Assert.NotEmpty(world.TextVariables["STR_VAR_3"]);
    }
}
