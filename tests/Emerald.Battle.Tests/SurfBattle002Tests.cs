using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class SurfBattle002Tests
{
    private const MoveId Surf = MoveId.Surf;
    private static PersistentPokemon Pokemon(SpeciesId species, byte level = 20, ushort ability = 0) =>
        new(species, level, ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, level),
            NatureId.Hardy, IndividualValues.Max, new(), ability);
    private static PartyPokemon Member(uint identity, SpeciesId species, MoveId move, byte level = 20, ushort ability = 0) =>
        PartyPokemon.Create(identity, Pokemon(species, level, ability),
            [new((int)move, MoveCatalog.Get(move).Pp, MoveCatalog.Get(move).Pp)]);

    [Fact]
    public void SurfUsesTheEffectiveSourceDefinitionAndSharedSpecialDamage()
    {
        var move = MoveCatalog.Get(Surf);
        Assert.Equal((90, 100, 15, PokemonType.Water, MoveCategory.Special),
            ((int)move.Power, (int)move.Accuracy, (int)move.Pp, move.Type, move.Category));
        Assert.Equal("TARGET_FOES_AND_ALLY", BattleSourceRules.Target(Surf));
        Assert.Equal(0, BattleSourceRules.Priority(Surf));
        var input = new DamageInput(Pokemon(SpeciesId.Mudkip), Pokemon(SpeciesId.Zigzagoon), Surf, Randomize: false);
        // Source Lv20 SpAtk31 / SpDef27 gives floor(10*90*31/27/50)+2=22, then STAB=33.
        Assert.Equal(33u, DamageCalculator.Calculate(input).Damage);
        Assert.Equal(39u, DamageCalculator.Calculate(input with { HeldItem = ItemId.MysticWater }).Damage);
        Assert.Equal(33u, DamageCalculator.Calculate(input, 6, 6).Damage);
    }

    [Fact]
    public void WaterAbsorbAndProtectKeepTheirSharedConsumptionAndHpRules()
    {
        var player = Member(1, SpeciesId.Mudkip, Surf);
        var defender = Member(2, SpeciesId.Zigzagoon, MoveId.Withdraw, ability: 11) with { CurrentHp = 1 };
        var party = new PartyState([player]);
        party.SelectActive(0);
        var battle = new PartyBattleSession(party, defender.Pokemon, [MoveId.Withdraw]);
        battle.Battle.SwitchOpponent(defender);
        var random = new Sfc32Random(3);
        var turn = battle.ResolveTurn(Surf, ref random, MoveId.Withdraw);
        Assert.NotNull(turn.Player.TargetAbilities);
        Assert.Null(turn.Player.Damage);
        Assert.Equal((ushort)13, battle.Battle.OpponentHp);
        Assert.Equal((byte)14, party.Active!.Moves[0].CurrentPp);

        var shield = new BattleState(player.Pokemon, Pokemon(SpeciesId.Zigzagoon), [Surf], [MoveId.Protect]);
        var hp = shield.OpponentHp;
        turn = shield.ResolveTurn(Surf, ref random, MoveId.Protect);
        Assert.True(turn.Player.BlockedByProtection);
        Assert.Equal(hp, shield.OpponentHp);
        Assert.Equal((byte)14, shield.PlayerPp[Surf]);
    }

    [Fact]
    public void TheSharedSpreadResolverHitsThePartnerAndBothOpponentsWithOnePpCharge()
    {
        var battle = new BattleState(new[]
        {
            Member(1,SpeciesId.Mudkip,Surf),
            Member(2,SpeciesId.Zigzagoon,MoveId.WorkUp,100),
            Member(3,SpeciesId.Zigzagoon,MoveId.WorkUp,100),
            Member(4,SpeciesId.Zigzagoon,MoveId.WorkUp,100)
        });
        var random = new Sfc32Random(39);
        var turn = battle.ResolveDoublesTurn([
            new(0,Surf,1), new(1,MoveId.WorkUp,1), new(2,MoveId.WorkUp,2), new(3,MoveId.WorkUp,3)
        ], ref random);
        var action = turn.Actions.Single(row => row.Actor == 0).Result;
        Assert.Equal(new[] { 2, 1, 3 }, action.SpreadTargets!.Select(row => row.Target));
        Assert.All(action.SpreadTargets!, row =>
        {
            Assert.True(row.Accuracy!.Value.Hit);
            var damage = row.Damage!.Value;
            // SpDef118 gives raw6, spread half-down4. Critical is applied before variance and STAB.
            uint raw = row.Critical!.Value.IsCritical ? 6u : 4u;
            uint expected = Math.Max(1, raw * damage.RollPercent / 100 * 3 / 2);
            Assert.Equal(expected, damage.Damage);
            Assert.Equal(row.HpBefore - expected, row.HpAfter);
        });
        Assert.Equal((byte)14, turn.Participants[0].Member.Moves[0].CurrentPp);
        Assert.Empty(action.SecondaryEffects!);
    }
}
