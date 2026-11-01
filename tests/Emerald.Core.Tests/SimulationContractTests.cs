using Emerald.Core;

namespace Emerald.Core.Tests;

public sealed class SimulationContractTests
{
    [Fact]
    public void ClockAdvancesOnlyWhenExplicitlyTicked()
    {
        var clock = new DeterministicClock();
        Assert.Equal(0, clock.Frame);
        var tick = clock.Advance(new InputSnapshot(InputButtons.Up, InputButtons.Up));
        Assert.Equal(1, tick.Frame);
        Assert.True(tick.Input.WasPressed(InputButtons.Up));
        Assert.Equal(1, clock.Frame);
    }

    [Fact]
    public void PokemonContractRejectsInvalidHpAndLevels()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PokemonState(258, 0, 0, 1, 10, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PokemonState(258, 5, 0, 11, 10, []));
        var mudkip = new PokemonState(258, 5, 125, 20, 20, [new MoveState(33, 35, 35)]);
        Assert.Equal(258, mudkip.SpeciesId);
    }
}
