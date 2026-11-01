using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class SpreadHitStats067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,ItemId? item=null,ushort? hp=null,SpeciesId species=SpeciesId.Mudkip)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item,currentHp:hp);
    private static DoublesMoveChoice067[] Choices(MoveId move,int target=1)=>[new(0,move,target),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)];
    [Fact] public void SpreadStatsUseSelectedFirstRecipientOrderAndSeparateItems()
    {
        var s=new BattleState(new[]{Mon(1,MoveId.BrutalSwing,species:SpeciesId.Treecko),Mon(2,ability:133,item:ItemId.WhiteHerb),Mon(3,ability:192),Mon(4,ability:155)});var r=new Sfc32Random(1);var t=s.ResolveDoublesTurn(Choices(MoveId.BrutalSwing),ref r);var a=t.Actions.Single(a=>a.Actor==0).Result;
        Assert.Equal(new[]{1,2,3},a.HitStats!.Select(e=>e.Target));Assert.Equal(1,Assert.Single(a.StatItems!).Actor);Assert.Null(t.Participants[1].Member.HeldItem);Assert.Equal(7,t.Participants[1].Stages[Stat.Defense]);Assert.Equal(8,t.Participants[2].Stages[Stat.Defense]);Assert.Equal(7,t.Participants[3].Stages[Stat.Speed]);Assert.Equal(19,t.Participants[0].Member.Moves[0].CurrentPp);
    }
    [Fact] public void FoeOnlySpecialSpreadDoesNotAffectPartnersStaminaOrTargetsWeakArmor()
    {
        var s=new BattleState(new[]{Mon(1,MoveId.Swift,species:SpeciesId.Treecko),Mon(2,ability:192),Mon(3,ability:192),Mon(4,ability:133)});var r=new Sfc32Random(1);var t=s.ResolveDoublesTurn(Choices(MoveId.Swift),ref r);var a=t.Actions.Single(a=>a.Actor==0).Result;
        Assert.Equal(1,Assert.Single(a.HitStats!).Target);Assert.Equal(79,t.Participants[2].Member.CurrentHp);Assert.Equal(7,t.Participants[2].Stages[Stat.Defense]);Assert.Equal(6,t.Participants[3].Stages[Stat.Speed]);
    }
    [Fact] public void FaintedOrMissedRecipientsDoNotActivateOrConsumeHerb()
    {
        var s=new BattleState(new[]{Mon(1,MoveId.Swift,species:SpeciesId.Treecko),Mon(2,ability:192,hp:1),Mon(3),Mon(4,ability:192)});var r=new Sfc32Random(1);var t=s.ResolveDoublesTurn(Choices(MoveId.Swift),ref r);var a=t.Actions.Single(a=>a.Actor==0).Result;Assert.Equal(3,Assert.Single(a.HitStats!).Target);Assert.Equal(6,t.Participants[1].Stages[Stat.Defense]);
        s=new(new[]{Mon(1,MoveId.RazorLeaf,species:SpeciesId.Treecko),Mon(2,ability:133,item:ItemId.WhiteHerb),Mon(3),Mon(4,ability:133,item:ItemId.WhiteHerb)});s.PlayerAccuracyStages[AccuracyStat.Accuracy]=0;r=new(1);t=s.ResolveDoublesTurn(Choices(MoveId.RazorLeaf),ref r);foreach(var miss in t.Actions.Single(a=>a.Actor==0).Result.SpreadTargets!.Where(h=>h.Accuracy?.Hit==false))Assert.Equal(ItemId.WhiteHerb,t.Participants[miss.Target].Member.HeldItem);
    }
}
