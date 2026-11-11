using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class TypePowerItems002Tests
{
    private static PersistentPokemon Mon(SpeciesId species, ushort ability = 0) =>
        new(species, 20, ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, 20),
            NatureId.Hardy, IndividualValues.Max, new(), ability);

    [Theory]
    [InlineData(ItemId.MysticWater, 0, 27u)]
    [InlineData(ItemId.PoisonBarb, 0, 22u)]
    [InlineData(ItemId.MysticWater, 103, 22u)]
    [InlineData(ItemId.MysticWater, 101, 39u)]
    [InlineData(ItemId.MysticWater, 178, 39u)]
    public void WaterItemComposesWithTheLateBasePowerPhase(ItemId item, ushort ability, uint expected)
    {
        // Mudkip Lv20 SpAtk31 vs Zigzagoon SpDef27. The reviewed powers
        // 60, 72 and 108 give raw 15, 18 and 26 before 1.5× Water STAB.
        var input = new DamageInput(Mon(SpeciesId.Mudkip, ability), Mon(SpeciesId.Zigzagoon),
            MoveId.WaterPulse, Randomize: false, HeldItem: item);

        Assert.Equal(expected, DamageCalculator.Calculate(input).Damage);
        Assert.Equal(expected, DamageCalculator.Calculate(input, 6, 6).Damage);
    }

    [Theory]
    [InlineData(ItemId.PoisonBarb, 14u)]
    [InlineData(ItemId.MysticWater, 12u)]
    public void PoisonBarbUsesEffectiveTypeAndPowerBeforeDamage(ItemId item, uint expected)
    {
        // Zigzagoon Lv20 Atk23 and Def27, neutral affinity, no STAB.
        // P60 gives 12 damage and P72 gives 14.
        var input = new DamageInput(Mon(SpeciesId.Zigzagoon), Mon(SpeciesId.Zigzagoon),
            MoveId.PoisonSting, Randomize: false, PowerOverride: 60, HeldItem: item);

        Assert.Equal(expected, DamageCalculator.Calculate(input).Damage);
    }

    [Theory]
    [InlineData(ItemId.MysticWater)]
    [InlineData(ItemId.PoisonBarb)]
    public void KlutzKeepsTheRawItemDrawBeforeQuickDrawWithoutGrantingPriority(ItemId item)
    {
        var random = new Sfc32Random(0);
        random.Restore(new Sfc32State(0xffff0000, 0, 0, 0, 1));

        var order = SourceTurnOrderRules067.Prepare(0, 103, item, MoveId.WaterPulse, ref random);

        // First sample 65535 is in the last 20%. The second is 0.
        Assert.Equal((byte)20, order.ItemParameter);
        Assert.Equal((byte)99, order.ItemRoll);
        Assert.True(order.ItemRollPassed);
        Assert.Equal((byte)0, order.AbilityRoll);
        Assert.False(order.Quick);
        Assert.Equal(new Sfc32State(0, 0xfff70000, 0x001fffe1, 2, 1), random.Capture());
    }

    [Fact]
    public void HeldItemParticipatesInLiveTurnAndRemainsEquipped()
    {
        var user = Mon(SpeciesId.Mudkip, 178);
        var battle = new BattleState(user, Mon(SpeciesId.Zigzagoon), [MoveId.WaterPulse], [MoveId.Withdraw]);
        battle.SwitchPlayer(PartyPokemon.Create(1, user, [new((int)MoveId.WaterPulse, 20, 20)],
            heldItem: ItemId.MysticWater));
        var random = new Sfc32Random(127777);

        var result = battle.ResolveTurn(MoveId.WaterPulse, ref random, MoveId.Withdraw);

        // Draws in order: tie, item, two Quick Draws, crit, variance, effect,
        // next tie. Variance is 88%; floor(26*0.88)*1.5 = 33 damage.
        Assert.Equal(33u, result.Player.Damage!.Value.Damage);
        Assert.Equal((ushort)18, battle.OpponentHp);
        Assert.Equal((byte)19, battle.PlayerPp[MoveId.WaterPulse]);
        Assert.Equal(ItemId.MysticWater, battle.PlayerHeldItem);
        Assert.False(Assert.Single(result.Player.SecondaryEffects!).Applied);
        Assert.Equal(new Sfc32State(2507548747, 777470050, 3612791604, 25, 1), random.Capture());
    }
}
