using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class EscalatingStrikes067Tests
{
    private static BattleState Create(MoveId move,ushort ability=0,ItemId? item=null,ushort foeAbility=0)
    {
        PersistentPokemon Mon(SpeciesId species,ushort a)=>new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),a);
        var p=Mon(SpeciesId.Treecko,ability);var foe=Mon(SpeciesId.Mudkip,foeAbility);var s=new BattleState(p,foe,[move],[MoveId.Withdraw]);s.SwitchPlayer(PartyPokemon.Create(1,p,[new((int)move,10,10)],heldItem:item));return s;
    }
    [Theory][InlineData(MoveId.TripleKick,10)][InlineData(MoveId.TripleAxel,20)]
    public void PerHitPowerIsLocalAndCannotMutateCatalogOrSpendExtraPp(MoveId move,ushort power)
    {
        var s=Create(move,99,foeAbility:46);var r=new Sfc32Random(1);var t=s.ResolveTurn(move,ref r,MoveId.Withdraw);var sequence=t.Player.FixedStrikes!;
        Assert.Equal(new ushort?[]{power,(ushort)(power*2),(ushort)(power*3)},sequence.Strikes.Select(h=>h.Power));Assert.Equal(3,sequence.Applied);Assert.Equal(power,MoveCatalog.Get(move).Power);Assert.Equal(8,s.PlayerPp[move]);Assert.Equal(27u,r.Capture().Counter);
        Assert.All(sequence.Strikes,h=>Assert.True(h.Result.Accuracy!.Value.Hit));Assert.Null(sequence.MissedAccuracy);
    }
    [Theory][InlineData(0,false,1,25)][InlineData(0,true,3,28)][InlineData(103,true,1,25)][InlineData(92,false,3,28)]
    public void DiceOrSkillLinkSkipsLaterAccuracyButKlutzRetainsTheFailedAttempt(ushort ability,bool dice,int count,uint counter)
    {
        var s=Create(MoveId.TripleKick,ability,dice?ItemId.LoadedDice:null);var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.TripleKick,ref r,MoveId.Withdraw);var sequence=t.Player.FixedStrikes!;
        Assert.Equal(3,sequence.Planned);Assert.Equal(count,sequence.Applied);Assert.Equal(counter,r.Capture().Counter);Assert.Equal(9,s.PlayerPp[MoveId.TripleKick]);
        if(count==1){Assert.Equal("Miss",sequence.StopReason);Assert.False(sequence.MissedAccuracy!.Value.Hit);Assert.Equal(sequence.Strikes[0].After.Counter+1,sequence.MissedAccuracy.Value.RandomState.Counter);}else Assert.Null(sequence.MissedAccuracy);
    }
    [Fact] public void UnreviewedMultihitReactionIsRejectedBeforeSelectionAndPp()
    {
        var s=Create(MoveId.TripleAxel,foeAbility:130);var r=new Sfc32Random(1);var before=r.Capture();Assert.Throws<NotSupportedException>(()=>s.ResolveTurn(MoveId.TripleAxel,ref r,MoveId.Withdraw));Assert.Equal(before,r.Capture());Assert.Equal(10,s.PlayerPp[MoveId.TripleAxel]);Assert.Equal(73,s.PlayerHp);Assert.Equal(79,s.OpponentHp);
    }
}
