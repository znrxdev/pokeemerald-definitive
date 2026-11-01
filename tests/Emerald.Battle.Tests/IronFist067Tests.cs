using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class IronFist067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move,ushort ability=0,ItemId? item=null,SpeciesId species=SpeciesId.Mudkip)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item);
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Fact] public void PunchFlagUsesRoundedBasePowerAndCannotMutateCatalog()
    {
        var data=MoveCatalog.Get(MoveId.CometPunch);Assert.Equal((ushort)18,data.Power);Assert.Equal((ushort)22,SourcePowerRules067.Apply(data,89).Power);Assert.Equal((ushort)18,MoveCatalog.Get(MoveId.CometPunch).Power);Assert.Equal((ushort)40,SourcePowerRules067.Apply(MoveCatalog.Get(MoveId.Tackle),89).Power);
    }
    [Fact] public void PerHitAlwaysCriticalUsesSamePowerModifierWithoutExtraDraws()
    {
        var s=Single(Mon(1,MoveId.SurgingStrikes,89,species:SpeciesId.Treecko),Mon(2,MoveId.Withdraw));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.SurgingStrikes,ref r,MoveId.Withdraw);Assert.Equal(3,t.Player.FixedStrikes!.Applied);Assert.All(t.Player.FixedStrikes.Strikes,h=>{Assert.True(h.Result.Critical!.Value.IsCritical);Assert.Equal(h.Before.Counter+1,h.After.Counter);});Assert.Equal(24u,r.Capture().Counter);Assert.Equal(4,s.PlayerPp[MoveId.SurgingStrikes]);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void UnreviewedHeldItemRejectsWholeSingleOrDoubleTurnBeforeMutation(bool doubles)
    {
        var a=Mon(1,MoveId.CometPunch,89,ItemId.LoadedDice,SpeciesId.Treecko);var b=Mon(2,MoveId.Withdraw);var s=doubles?new BattleState(new[]{a,b,Mon(3,MoveId.Withdraw),Mon(4,MoveId.Withdraw)}):Single(a,b);var r=new Sfc32Random(1);var before=r.Capture();
        Assert.Throws<NotSupportedException>(()=>{if(doubles)s.ResolveDoublesTurn([new(0,MoveId.CometPunch,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref r);else s.ResolveTurn(MoveId.CometPunch,ref r,MoveId.Withdraw);});Assert.Equal(before,r.Capture());Assert.Equal(15,s.ParticipantSnapshots()[0].Member.Moves[0].CurrentPp);Assert.Equal(73,s.ParticipantSnapshots()[0].Member.CurrentHp);
    }
    [Fact] public void SuppressionGuardAlsoCoversOrdinaryPunchWithoutMultihit()
    {
        var s=Single(Mon(1,MoveId.MegaPunch,89,species:SpeciesId.Treecko),Mon(2,MoveId.Withdraw,256));var r=new Sfc32Random(1);var before=r.Capture();Assert.Throws<NotSupportedException>(()=>s.ResolveTurn(MoveId.MegaPunch,ref r,MoveId.Withdraw));Assert.Equal(before,r.Capture());Assert.Equal(20,s.PlayerPp[MoveId.MegaPunch]);
    }
    [Fact] public void NonPunchMultihitHasNoPowerBoostOrNewRandomDraw()
    {
        BattleState Create(ushort ability)=>Single(Mon(1,MoveId.TripleKick,ability,species:SpeciesId.Treecko),Mon(2,MoveId.Withdraw));var a=Create(0);var b=Create(89);var r=new Sfc32Random(1);var first=a.ResolveTurn(MoveId.TripleKick,ref r,MoveId.Withdraw);r=new(1);var second=b.ResolveTurn(MoveId.TripleKick,ref r,MoveId.Withdraw);Assert.Equal(first.RandomState,second.RandomState);Assert.Equal(a.OpponentHp,b.OpponentHp);Assert.Equal(first.Player.FixedStrikes!.HpDamage,second.Player.FixedStrikes!.HpDamage);
    }
}
