using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class EarlyFamilyBattle111Tests
{
    private static PartyPokemon Mon(uint identity, SpeciesId species, MoveId move, byte level,
        ushort ability = 0, PrimaryStatusCondition status = PrimaryStatusCondition.None,
        ItemId? heldItem = null)
    {
        var pokemon = new PersistentPokemon(species, level,
            ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, level), NatureId.Hardy,
            IndividualValues.Max, new(), ability);
        var pp = MoveCatalog.Get(move).Pp;
        return PartyPokemon.Create(identity, pokemon, [new((int)move, pp, pp)], status: new(status), heldItem: heldItem);
    }

    private static BattleState Duel(PartyPokemon user, PartyPokemon foe, MoveId playerMove, MoveId foeMove)
    {
        var battle = new BattleState(user.Pokemon, foe.Pokemon, [playerMove], [foeMove], deferVictoryRewards: true);
        battle.SwitchPlayer(user);
        battle.SwitchOpponent(foe);
        return battle;
    }

    [Fact]
    public void SnarlUsesTheSourceMoveAndPpDefinitions()
    {
        var move = MoveCatalog.Get(MoveId.Snarl);
        Assert.Equal(PokemonType.Dark, move.Type);
        Assert.Equal(MoveCategory.Special, move.Category);
        Assert.Equal((ushort)55, move.Power);
        Assert.Equal((byte)95, move.Accuracy);
        Assert.Equal((byte)15, move.Pp);
        Assert.True(move.SoundBased);
        Assert.False(SourceContactRules067.MoveFlags(move.Id).MakesContact);
        Assert.Equal("TARGET_BOTH", BattleSourceRules.Target(move.Id));
        Assert.Equal((sbyte)0, BattleSourceRules.Priority(move.Id));
        Assert.Equal(0, SourceCriticalRules.Move(move.Id).Stage);
        Assert.Equal((byte)2, SourcePpRules067.Cost(move.Id, 46));
        Assert.True(BattleState.HasPrimaryHandler(move.Id));
    }

    [Theory]
    [InlineData(0, null, SecondaryEffectFailure.None)]
    [InlineData(19, null, SecondaryEffectFailure.AbilityBlocked)]
    [InlineData(0, ItemId.CovertCloak, SecondaryEffectFailure.ItemBlocked)]
    public void OrdinarySnarlDealsDamageAndAppliesOnlyThePermittedStatDrop(ushort ability,
        ItemId? heldItem, SecondaryEffectFailure failure)
    {
        var user = Mon(1, (SpeciesId)262, MoveId.Snarl, 30, ability: 99);
        var foe = Mon(2, SpeciesId.Mudkip, MoveId.Withdraw, 45, ability, heldItem: heldItem);
        var battle = Duel(user, foe, MoveId.Snarl, MoveId.Withdraw);
        var random = new Sfc32Random(40);
        var turn = battle.ResolveTurn(MoveId.Snarl, ref random, MoveId.Withdraw);
        Assert.True(turn.Player.Hit);
        Assert.True(turn.OpponentHp < foe.CurrentHp);
        var effect = Assert.Single(turn.Player.SecondaryEffects!);
        Assert.Equal(failure, effect.Failure);
        Assert.Equal(failure == SecondaryEffectFailure.None ? 5 : 6, battle.OpponentStages[Stat.SpecialAttack]);
        Assert.Equal(6, battle.OpponentStages[Stat.Attack]);
        Assert.Equal((byte)14, battle.PlayerPp[MoveId.Snarl]);
    }

    [Fact]
    public void DoubleSnarlHitsOnlyFoesAndHonorsSoundproofBeforeAccuracy()
    {
        var participants = new[] {
            Mon(1, (SpeciesId)262, MoveId.Snarl, 30, ability: 99),
            Mon(2, SpeciesId.Mudkip, MoveId.Withdraw, 45, ability: 43),
            Mon(3, SpeciesId.Zigzagoon, MoveId.Withdraw, 35),
            Mon(4, SpeciesId.Mudkip, MoveId.Withdraw, 45)
        };
        var battle = new BattleState(participants);
        var random = new Sfc32Random(40);
        var turn = battle.ResolveDoublesTurn([new(0, MoveId.Snarl, 1), new(1, MoveId.Withdraw, 1),
            new(2, MoveId.Withdraw, 2), new(3, MoveId.Withdraw, 3)], ref random);
        var attack = turn.Actions.Single(step => step.Actor == 0).Result;
        Assert.Equal(1, Assert.Single(attack.TargetAbilities!).Target);
        Assert.Equal(new[] { 1, 3 }, attack.SpreadTargets!.Select(row => row.Target).Order().ToArray());
        Assert.Null(attack.SpreadTargets!.Single(row => row.Target == 1).Accuracy);
        var effect = Assert.Single(attack.SpreadEffects!);
        Assert.Equal(3, effect.Target);
        Assert.Equal(effect.Before, effect.After);
        Assert.True(Assert.Single(effect.Effects).Applied);
        Assert.Equal(6, turn.Participants[1].Stages[Stat.SpecialAttack]);
        Assert.Equal(6, turn.Participants[2].Stages[Stat.SpecialAttack]);
        Assert.Equal(5, turn.Participants[3].Stages[Stat.SpecialAttack]);
        Assert.Equal((byte)14, turn.Participants[0].Member.Moves[0].CurrentPp);
    }

    [Theory]
    [InlineData(PrimaryStatusCondition.None, 95, false)]
    [InlineData(PrimaryStatusCondition.Burn, 95, true)]
    [InlineData(PrimaryStatusCondition.Poison, 95, true)]
    [InlineData(PrimaryStatusCondition.Paralysis, 95, true)]
    [InlineData(PrimaryStatusCondition.Paralysis, 0, false)]
    public void QuickFeetChangesEntryAndActionOrderOnlyWithStatus(PrimaryStatusCondition status,
        ushort ability, bool faster)
    {
        var user = Mon(1, (SpeciesId)264, MoveId.Harden, 30, ability, status);
        var foe = Mon(2, SpeciesId.Taillow, MoveId.Harden, 40);
        Assert.True(user.Pokemon.CalculateStats().Speed < foe.Pokemon.CalculateStats().Speed);
        var battle = Duel(user, foe, MoveId.Harden, MoveId.Harden);
        var random = new Sfc32Random(35);
        var entry = battle.ResolveEntryEvents067(ref random);
        Assert.NotNull(entry);
        Assert.Equal(faster ? 0 : 1, entry.SpeedOrder[0]);
        var turn = battle.ResolveTurn(MoveId.Harden, ref random, MoveId.Harden);
        Assert.Equal(faster, turn.PlayerActionOrder003![0]);
    }
}
