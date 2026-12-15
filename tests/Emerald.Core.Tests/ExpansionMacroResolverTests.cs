using Emerald.BattleImport;
using Emerald.Core;

namespace Emerald.Core.Tests;

public sealed class ExpansionMacroResolverTests
{
    private static ExpansionMacroResolver Resolver() => new(new Dictionary<string, long>
    {
        ["SPECIES_CASTFORM_NORMAL"] = 351,
        ["TYPE_FIRE"] = 10,
        ["BASE_OFFSET"] = 4,
        ["P_UPDATED_STATS"] = 9,
        ["GEN_2"] = 2,
    });

    [Theory]
    [InlineData("1 + 2 * 3", 7)]
    [InlineData("(TYPE_FIRE + BASE_OFFSET) * 2", 28)]
    [InlineData("0x10 - 3", 13)]
    [InlineData("351u + 1UL", 352)]
    [InlineData("(1 << 4) | 3", 19)]
    [InlineData("0xF0 & 0x0F", 0)]
    [InlineData("64 >> 3", 8)]
    [InlineData("P_UPDATED_STATS >= GEN_2 ? 100 : 65", 100)]
    [InlineData("P_UPDATED_STATS == 1 || GEN_2 == 2", 1)]
    [InlineData("-BASE_OFFSET + 9", 5)]
    public void ResolvesSupportedExpansionIntegerExpressions(string expression, long expected)
        => Assert.Equal(expected, Resolver().Resolve(expression));

    [Theory]
    [InlineData("UNKNOWN_SYMBOL")]
    [InlineData("FUNC(1)")]
    [InlineData("A ? B : C")]
    [InlineData("1 / 0")]
    public void RejectsUnsupportedOrAmbiguousExpressions(string expression)
    {
        var ok = Resolver().TryResolve(expression, out _, out var rejection);
        Assert.False(ok);
        Assert.False(string.IsNullOrWhiteSpace(rejection));
    }
}
