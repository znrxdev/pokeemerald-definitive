using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class Soak002Tests
{
    private static PartyPokemon Member(uint id, byte level, MoveId[] moves,
        SpeciesId species=SpeciesId.Zigzagoon, ushort ability=0, ushort? hp=null)
    {
        var mon=new PersistentPokemon(species,level,
            ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),
            NatureId.Hardy,new(29,31,31,31,31,31),new(),ability);
        return PartyPokemon.Create(id,mon,moves.Select(m=>
            new MoveState((int)m,MoveCatalog.Get(m).Pp,MoveCatalog.Get(m).Pp)),currentHp:hp);
    }
    private static BattleState Singles(PartyPokemon player,PartyPokemon foe)
    {
        var battle=new BattleState(player.Pokemon,foe.Pokemon,
            player.Moves.Select(m=>(MoveId)m.MoveId),foe.Moves.Select(m=>(MoveId)m.MoveId),deferVictoryRewards:true);
        battle.SwitchPlayer(player);battle.SwitchOpponent(foe);return battle;
    }

    [Fact]
    public void SourceMetadataRetainsAccuracyPressureAndOrdinaryProtection()
    {
        var move=MoveCatalog.Get(MoveId.Soak);
        Assert.Equal((ushort)0,move.Power);Assert.Equal((byte)100,move.Accuracy);
        Assert.Equal((byte)20,move.Pp);Assert.Equal(PokemonType.Water,move.Type);
        Assert.Equal(MoveCategory.Status,move.Category);
        Assert.Equal("TARGET_SELECTED",BattleSourceRules.Target(move.Id));
        Assert.Equal(2,SourcePpRules067.Cost(move.Id,46));
        Assert.False(SourceContactRules067.MoveFlags(move.Id).MakesContact);
    }

    [Theory]
    [InlineData(263)]
    [InlineData(278)]
    [InlineData(355)]
    public void PureWaterReplacesEveryOriginalTypeAndRetainsIndependentRng(ushort species)
    {
        var target=Member(2,58,[MoveId.FocusEnergy],species:(SpeciesId)species);
        var battle=Singles(Member(1,58,[MoveId.Soak]),target);
        var random=new Sfc32Random(2);
        var turn=battle.ResolveTurn(MoveId.Soak,ref random,MoveId.FocusEnergy);
        Assert.True(turn.Player.SoakApplied);Assert.True(turn.Player.Accuracy!.Value.Hit);
        Assert.Equal(new[]{PokemonType.Water},battle.OpponentTypes);
        Assert.Equal((byte)19,battle.PlayerPp[MoveId.Soak]);
        // STREAM1 seed 2: tie, two preparation checks, next tie. Effective 100% draws no RNG.
        // Independent modulo-2^32 Python recurrence, not a Battle result oracle.
        Assert.Equal(new Sfc32State(624650126,2128936094,3870792716,21,1),random.Capture());
        Assert.Equal(target.Pokemon,battle.ParticipantSnapshots()[1].Member.Pokemon);
        Assert.Equal(target.Personality,battle.ParticipantSnapshots()[1].Member.Personality);
    }

    [Theory]
    [InlineData(0,true,4)]
    [InlineData(121,false,4)]
    [InlineData(225,false,4)]
    [InlineData(283,false,4)]
    [InlineData(11,false,4)]
    public void SourceAbilityFailuresAndAbsorptionKeepTheirOwnPhase(ushort ability,bool applied,int draws)
    {
        var battle=Singles(Member(1,58,[MoveId.Soak]),
            Member(2,58,[MoveId.FocusEnergy],ability:ability,hp:20));
        var random=new Sfc32Random(2);
        var turn=battle.ResolveTurn(MoveId.Soak,ref random,MoveId.FocusEnergy);
        Assert.Equal(applied,turn.Player.SoakApplied==true);
        Assert.Equal(applied?PokemonType.Water:PokemonType.Normal,battle.OpponentTypes.Single());
        Assert.Equal((uint)(17+draws),random.Capture().Counter);
        Assert.Equal(ability==11?(ushort)52:(ushort)20,turn.OpponentHp); // max 128 / 4
        Assert.Equal((byte)19,battle.PlayerPp[MoveId.Soak]);
        if(ability is 121 or 225)Assert.False(turn.Player.SoakApplied);
        if(ability is 283 or 11)Assert.Null(turn.Player.Accuracy);
    }

    [Theory]
    [InlineData(0,true)]
    [InlineData(121,false)]
    [InlineData(225,false)]
    public void AbilitySpecificFailureComesAfterTheSharedAccuracyPhase(ushort ability,bool applied)
    {
        var target=Member(2,58,[MoveId.FocusEnergy],ability:ability) with { HeldItem=ItemId.BrightPowder };
        var battle=Singles(Member(1,58,[MoveId.Soak]),target);
        var random=new Sfc32Random(2);
        var turn=battle.ResolveTurn(MoveId.Soak,ref random,MoveId.FocusEnergy);
        Assert.Equal(applied,turn.Player.SoakApplied);
        Assert.Equal((byte)90,turn.Player.Accuracy!.Value.EffectiveAccuracy);
        // Bright Powder also has a 10% hold parameter sampled by source action
        // preparation before Quick Draw, plus the actual 90% accuracy draw.
        Assert.Equal(new Sfc32State(477775442,1403458772,30720777,23,1),random.Capture());
    }

    [Fact]
    public void AlreadyWaterStillConsumesPpAndAccuracyWithoutChangingTheOwnedPokemon()
    {
        var battle=Singles(Member(1,58,[MoveId.Soak]),
            Member(2,58,[MoveId.FocusEnergy],species:SpeciesId.Mudkip));
        var random=new Sfc32Random(2);
        var turn=battle.ResolveTurn(MoveId.Soak,ref random,MoveId.FocusEnergy);
        Assert.False(turn.Player.SoakApplied);Assert.False(turn.Player.Hit);
        Assert.True(turn.Player.Accuracy!.Value.Hit);
        Assert.Equal(21u,random.Capture().Counter);
        Assert.Equal((byte)19,battle.PlayerPp[MoveId.Soak]);
    }

    [Fact]
    public void ProtectAndMissLeaveTypesUntouchedWithoutPartialChanges()
    {
        var battle=Singles(Member(1,58,[MoveId.Soak]),
            Member(2,58,[MoveId.Protect,MoveId.FocusEnergy]));
        var random=new Sfc32Random(2);
        var protectedTurn=battle.ResolveTurn(MoveId.Soak,ref random,MoveId.Protect);
        Assert.True(protectedTurn.Player.BlockedByProtection);
        Assert.Null(protectedTurn.Player.SoakApplied);
        Assert.Equal(PokemonType.Normal,battle.OpponentTypes.Single());
        battle.PlayerAccuracyStages[AccuracyStat.Accuracy]=0;
        battle.OpponentAccuracyStages[AccuracyStat.Evasion]=12;
        var miss=battle.ResolveTurn(MoveId.Soak,ref random,MoveId.FocusEnergy);
        Assert.False(miss.Player.Accuracy!.Value.Hit);Assert.Null(miss.Player.SoakApplied);
        Assert.Equal(PokemonType.Normal,battle.OpponentTypes.Single());
        Assert.Equal((byte)18,battle.PlayerPp[MoveId.Soak]);
    }

    [Fact]
    public void ChangingTheUserRemovesItsOriginalStabAndAddsWaterStab()
    {
        var player=Member(1,20,[MoveId.Tackle,MoveId.WaterGun],ability:99);
        var battle=Singles(player,Member(2,58,[MoveId.Soak,MoveId.FocusEnergy]));
        var random=new Sfc32Random(2);
        battle.ResolveTurn(MoveId.WaterGun,ref random,MoveId.Soak);
        Assert.Equal(PokemonType.Water,battle.PlayerTypes.Single());
        Assert.Equal(PokemonType.Normal,SpeciesCatalog.Get(battle.Player.Species).Types.Single());
        var tackle=battle.ResolveTurn(MoveId.Tackle,ref random,MoveId.FocusEnergy).Player.Damage!.Value;
        var gun=battle.ResolveTurn(MoveId.WaterGun,ref random,MoveId.FocusEnergy).Player.Damage!.Value;
        // Target at level 58: Attack 23 vs Def 63 gives base 4; SpAtk23 vs
        // SpDef70 gives base 4. Variance floors before STAB. Normal has no STAB.
        Assert.Equal((uint)(4*tackle.RollPercent/100),tackle.Damage);
        Assert.Equal((uint)((4*gun.RollPercent/100)*3/2),gun.Damage);
    }

    [Theory]
    [InlineData(252,MoveId.SleepPowder,PrimaryStatusCondition.Sleep)]
    [InlineData(309,MoveId.ThunderWave,PrimaryStatusCondition.Paralysis)]
    [InlineData(72,MoveId.PoisonPowder,PrimaryStatusCondition.Poison)]
    public void TypeStatusAndPowderChecksUseWaterAfterSoak(ushort species,MoveId move,PrimaryStatusCondition status)
    {
        var battle=Singles(Member(1,58,[MoveId.Soak,move],ability:99),
            Member(2,58,[MoveId.FocusEnergy],species:(SpeciesId)species));
        var random=new Sfc32Random(2);
        battle.ResolveTurn(MoveId.Soak,ref random,MoveId.FocusEnergy);
        var turn=battle.ResolveTurn(move,ref random,MoveId.FocusEnergy);
        Assert.True(turn.Player.StatusEffect!.Value.Applied);
        Assert.Equal(status,battle.OpponentStatus.Condition);
    }

    [Fact]
    public void NormalDamageAndBindingLoseTheGhostExemptionAfterSoak()
    {
        var battle=Singles(Member(1,40,[MoveId.Bind,MoveId.Soak],ability:99),
            Member(2,58,[MoveId.FocusEnergy],species:(SpeciesId)355));
        var random=new Sfc32Random(2);
        var immune=battle.ResolveTurn(MoveId.Bind,ref random,MoveId.FocusEnergy);
        Assert.Equal(0.0,immune.Player.Damage!.Value.TypeMultiplier);
        battle.ResolveTurn(MoveId.Soak,ref random,MoveId.FocusEnergy);
        var bound=battle.ResolveTurn(MoveId.Bind,ref random,MoveId.FocusEnergy);
        Assert.Equal(1.0,bound.Player.Damage!.Value.TypeMultiplier);
        Assert.True(Assert.Single(bound.Player.SecondaryEffects!).Applied);
        Assert.Throws<InvalidOperationException>(()=>battle.ValidateVoluntarySwitch002(false));
    }

    [Fact]
    public void ASoakedGhostCannotUseItsFormerTypeToEscapeBindingAndSwitchClearsWater()
    {
        var original=Member(1,58,[MoveId.FocusEnergy],species:(SpeciesId)355);
        var battle=Singles(original,Member(2,40,[MoveId.Soak,MoveId.Wrap],ability:99));
        var random=new Sfc32Random(2);
        battle.ResolveTurn(MoveId.FocusEnergy,ref random,MoveId.Soak);
        battle.ResolveTurn(MoveId.FocusEnergy,ref random,MoveId.Wrap);
        var before=random.Capture();
        var escape=EscapeMechanics.Attempt(battle,0,true,ref random);
        Assert.False(escape.Success);Assert.False(escape.ConsumedTurn);
        Assert.Equal(before,random.Capture());
        var exported=battle.ParticipantSnapshots()[0].Member;
        Assert.Equal(PokemonType.Ghost,SpeciesCatalog.Get(exported.Pokemon.Species).Types.Single());
        // Administrative forced load is not a legal in-game escape action.
        var fresh=Singles(exported,Member(3,40,[MoveId.FocusEnergy]));
        Assert.Equal(PokemonType.Ghost,fresh.PlayerTypes.Single());
        battle.SwitchOpponent(Member(4,40,[MoveId.FocusEnergy],species:SpeciesId.Treecko));
        Assert.Equal(PokemonType.Grass,battle.OpponentTypes.Single());
    }

    [Theory]
    [InlineData(87)]
    [InlineData(114)]
    [InlineData(156)]
    [InlineData(256)]
    [InlineData(209)]
    public void UnmodeledCallbacksRejectBeforePpHpOrRngChange(ushort ability)
    {
        var battle=Singles(Member(1,58,[MoveId.Soak]),
            Member(2,58,[MoveId.FocusEnergy],ability:ability));
        var random=new Sfc32Random(2);var before=random.Capture();
        Assert.Throws<NotSupportedException>(()=>battle.ResolveTurn(MoveId.Soak,ref random,MoveId.FocusEnergy));
        Assert.Equal(before,random.Capture());
        Assert.Equal((byte)20,battle.PlayerPp[MoveId.Soak]);
        Assert.Equal(PokemonType.Normal,battle.OpponentTypes.Single());
        Assert.Equal(BattleStatus.AwaitingAction,battle.Status);
    }

    [Fact]
    public void ExistingAiDamageEstimateUsesCurrentTypesWithoutConsumingRng()
    {
        var battle=Singles(Member(1,58,[MoveId.FocusEnergy],species:SpeciesId.Treecko),
            Member(2,58,[MoveId.Soak,MoveId.Ember,MoveId.Thunderbolt]));
        var ai=new SourceBackedTrainerActionPolicy();
        Assert.Equal(MoveId.Ember,ai.SelectMove(battle));
        var random=new Sfc32Random(2);
        battle.ResolveTurn(MoveId.FocusEnergy,ref random,MoveId.Soak);
        var before=random.Capture();
        Assert.Equal(MoveId.Thunderbolt,ai.SelectMove(battle));
        Assert.Equal(before,random.Capture());
    }

    [Fact]
    public void AllFourActiveOwnersReceiveOnlyTheirTargetedChangeAndDuplicatesFail()
    {
        var members=Enumerable.Range(1,4).Select(i=>Member((uint)i,58,[MoveId.Soak])).ToArray();
        var battle=new BattleState(members);var random=new Sfc32Random(2);
        DoublesMoveChoice067[] moves=[new(0,MoveId.Soak,1),new(1,MoveId.Soak,2),
            new(2,MoveId.Soak,3),new(3,MoveId.Soak,0)];
        var turn=battle.ResolveDoublesTurn(moves,ref random);
        Assert.All(turn.Actions,a=>Assert.True(a.Result.SoakApplied));
        Assert.All(turn.Participants,p=>Assert.Equal(PokemonType.Normal,SpeciesCatalog.Get(p.Member.Pokemon.Species).Types.Single()));
        var repeat=battle.ResolveDoublesTurn(moves,ref random);
        Assert.All(repeat.Actions,a=>Assert.False(a.Result.SoakApplied));
        Assert.All(repeat.Participants,p=>Assert.Equal((byte)18,p.Member.Moves.Single().CurrentPp));
    }
}
