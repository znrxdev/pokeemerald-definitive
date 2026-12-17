using Emerald.BattleImport;
using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class ComposedRecoil067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move,SpeciesId species=SpeciesId.Mudkip,PrimaryStatusCondition status=PrimaryStatusCondition.None,ushort? hp=null,ushort ability=0)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:hp) with{Status=new(status,0,0)};
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Theory][InlineData(MoveId.VoltTackle,SecondaryEffectKind.Paralysis)][InlineData(MoveId.FlareBlitz,SecondaryEffectKind.Burn)]
    public void AdditionalChanceAndRecoilComposeOnExistingDamage(MoveId move,SecondaryEffectKind kind)
    {
        var s=Single(Mon(1,move,SpeciesId.Treecko),Mon(2,MoveId.Withdraw));var r=new Sfc32Random(1);var t=s.ResolveTurn(move,ref r,MoveId.Withdraw);
        Assert.Equal(kind,Assert.Single(t.Player.SecondaryEffects!).Kind);Assert.Equal(33,t.Player.MoveRecoil!.Percent);Assert.Equal(79-s.OpponentHp-(s.OpponentStatus.Condition==PrimaryStatusCondition.Burn?4:0),t.Player.MoveRecoil.DamageBasis);Assert.Equal(24u,r.Capture().Counter);
    }
    [Fact] public void FlareBlitzBypassesFreezeSampleAndThawsBeforePpEvenWhenProtected()
    {
        var s=Single(Mon(1,MoveId.FlareBlitz,SpeciesId.Treecko,PrimaryStatusCondition.Freeze),Mon(2,MoveId.Protect));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.FlareBlitz,ref r,MoveId.Protect);
        Assert.True(t.Player.ThawedUser);Assert.True(t.Player.BlockedByProtection);Assert.Equal(PrimaryStatusCondition.None,s.PlayerStatus.Condition);Assert.Equal(14,s.PlayerPp[MoveId.FlareBlitz]);Assert.Equal(21u,r.Capture().Counter);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void FlinchOrDisablePrecedesSelfThawAndPreservesPp(bool disabled)
    {
        var foe=disabled?MoveId.Disable:MoveId.Withdraw;
        var s=Single(Mon(1,MoveId.FlareBlitz,disabled?SpeciesId.Mudkip:SpeciesId.Treecko,PrimaryStatusCondition.Freeze),Mon(2,foe,disabled?SpeciesId.Treecko:SpeciesId.Mudkip));
        if(disabled)s.PlayerVolatile.RecordMove(MoveId.FlareBlitz);else Assert.True(s.PlayerVolatile.TryApplyFlinch(false));
        var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.FlareBlitz,ref r,foe);
        Assert.False(t.Player.Executed);Assert.False(t.Player.ThawedUser);Assert.Equal(PrimaryStatusCondition.Freeze,s.PlayerStatus.Condition);Assert.Equal(15,s.PlayerPp[MoveId.FlareBlitz]);Assert.Equal(21u,r.Capture().Counter);
    }
    [Fact] public void FireThawsFrozenTargetAfterAdditionalEffectEvenWhenContactFaintsUser()
    {
        var s=Single(Mon(1,MoveId.FlareBlitz,SpeciesId.Treecko,hp:1),Mon(2,MoveId.Withdraw,status:PrimaryStatusCondition.Freeze,ability:24));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.FlareBlitz,ref r,MoveId.Withdraw);
        Assert.Equal(new[]{1},t.Player.ThawedTargets);Assert.Equal(PrimaryStatusCondition.None,s.OpponentStatus.Condition);Assert.Equal("ActorFainted",t.Player.MoveRecoil!.Reason);Assert.Equal(BattleStatus.Lost,s.Status);
    }
    [Fact] public void ElectricHitDoesNotThawTargetAndOrdinaryFireUsesSamePhase()
    {
        var s=Single(Mon(1,MoveId.VoltTackle,SpeciesId.Treecko),Mon(2,MoveId.Withdraw,status:PrimaryStatusCondition.Freeze));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.VoltTackle,ref r,MoveId.Withdraw);Assert.Null(t.Player.ThawedTargets);
        s=Single(Mon(1,MoveId.Ember,SpeciesId.Treecko),Mon(2,MoveId.Withdraw,status:PrimaryStatusCondition.Freeze));r=new(1);t=s.ResolveTurn(MoveId.Ember,ref r,MoveId.Withdraw);Assert.Equal(new[]{1},t.Player.ThawedTargets);Assert.True(t.Opponent.Executed);Assert.Equal(PrimaryStatusCondition.None,s.OpponentStatus.Condition);
    }
    [Fact] public void SpreadFireThawsOnlySuccessfullyHitLivingTargetsAfterAllTargetReactions()
    {
        var s=new BattleState(new[]{Mon(1,MoveId.HeatWave,SpeciesId.Treecko),Mon(2,MoveId.Withdraw,status:PrimaryStatusCondition.Freeze),Mon(3,MoveId.Withdraw),Mon(4,MoveId.Withdraw,status:PrimaryStatusCondition.Freeze)});var r=new Sfc32Random(1);
        var t=s.ResolveDoublesTurn([new(0,MoveId.HeatWave,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref r);var a=t.Actions.Single(x=>x.Actor==0).Result;
        Assert.Equal(new[]{1},a.ThawedTargets);Assert.True(a.SpreadTargets!.Single(h=>h.Target==1).Accuracy!.Value.Hit);Assert.False(a.SpreadTargets!.Single(h=>h.Target==3).Accuracy!.Value.Hit);Assert.Equal(PrimaryStatusCondition.None,t.Participants[1].Member.Status.Condition);
    }
    private static DirectMoveImporter.Result Import(string argument,bool optIn=true,string extra="")
    {
        string text="[MOVE_TEST] = {\n.name = COMPOUND_STRING(\"Test\"),\n.effect = EFFECT_RECOIL,\n.power = 120,\n.type = TYPE_FIRE,\n.accuracy = 100,\n.pp = 15,\n.target = TARGET_SELECTED,\n.priority = 0,\n.category = DAMAGE_CATEGORY_PHYSICAL,\n.argument = {"+argument+"},\n.thawsUser = TRUE,\n.makesContact = TRUE,\n.additionalEffects = ADDITIONAL_EFFECTS({\n.moveEffect = MOVE_EFFECT_BURN,\n.chance = 10,\n}),\n"+extra+"\n},";
        return DirectMoveImporter.Import(text,"MOVE_TEST = 123,","#define B_UPDATED_MOVE_DATA GEN_LATEST\n#define B_UPDATED_MOVE_TYPES GEN_LATEST\n#define B_UPDATED_MOVE_FLAGS GEN_LATEST\n#define B_USE_FROSTBITE FALSE",new Dictionary<string,long>{{"GEN_LATEST",9},{"GEN_4",4},{"TRUE",1},{"FALSE",0}},composed:true,recoilEffects:optIn);
    }
    [Fact] public void ImportRequiresExplicitRecoilFamilyAndSingleReviewedPercentage()
    {
        var row=Assert.Single(Import(".recoilPercentage = B_UPDATED_MOVE_DATA >= GEN_4 ? 33 : 25,").Moves);Assert.Equal(33,row.RecoilPercent);Assert.True(row.ThawsUser);Assert.Equal(SecondaryEffectKind.Burn,Assert.Single(row.SecondaryEffects!).Kind);
        Assert.Empty(Import(".recoilPercentage = 33,",false).Moves);Assert.Empty(Import(".recoilPercentage = 33, .other = 1,").Moves);Assert.Empty(Import(".recoilPercentage = 20,").Moves);Assert.Empty(Import(".recoilPercentage = 33,",extra:".strikes = 2,").Moves);
    }
}
