using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class NativeLifecycleBindingTests
{
    private const string Map = "MAP_LAB";
    private const string Frame = "MAP_SCRIPT_ON_FRAME_TABLE";
    private const string Warp = "MAP_SCRIPT_ON_WARP_INTO_MAP_TABLE";

    private static SourceMapScriptDefinition Scripts(params SourceMapConditional[] entries) =>
        new(Map, "fixture", new string('0', 64), [new("MAP_SCRIPT_ON_TRANSITION", "enter")], entries);

    private static WorldMapCatalogue Maps(SourceMapScriptDefinition scripts) =>
        new([new WorldMap(Map, "Lab", 1, 1, [], [], [], [], [], "{}", "{}", "{}") { AuthoredLifecycle = scripts }]);

    [Fact]
    public void OverridesReplaceOnlyTheirLabelsInPlaceAndDoNotMutateSource()
    {
        var source = Scripts(new(Warp, "VAR_STATE", 1, "first"),
            new(Frame, "VAR_STATE", 2, "second"), new(Frame, "VAR_STATE", 3, "third"));
        var authored = Scripts(new(Frame, "VAR_NEW", 2, "second"),
            new(Warp, "VAR_STATE", 2, "arrival"));
        var bound = Assert.Single(MapLifecycleSession.Bind(Maps(authored), [source])!);
        Assert.Equal(source.Callbacks, bound.Callbacks);
        Assert.Equal(new[] { source.Conditions[0], authored.Conditions[0], source.Conditions[2],
            authored.Conditions[1] }, bound.Conditions);
        Assert.Equal("VAR_STATE", source.Conditions[1].Variable);
        Assert.Equal(3, source.Conditions.Length);
        Assert.Same(authored, Assert.Single(MapLifecycleSession.Bind(Maps(authored), null)!));
    }

    [Fact]
    public void RejectsAnActivationShadowingAnUnrelatedCampaignEvent()
    {
        var source = Scripts(new SourceMapConditional(Frame, "VAR_STATE", 2, "other"));
        var authored = Scripts(new SourceMapConditional(Frame, "VAR_STATE", 2, "new"));
        Assert.Throws<InvalidDataException>(() => MapLifecycleSession.Bind(Maps(authored), [source]));
    }
}
