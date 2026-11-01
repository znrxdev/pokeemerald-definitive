using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class ContactReaction067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,ushort? hp=null,ItemId? item=null,SpeciesId species=SpeciesId.Mudkip)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),new[]{move,MoveId.Withdraw}.Distinct().Select(m=>new MoveState((int)m,MoveCatalog.Get(m).Pp,MoveCatalog.Get(m).Pp)),heldItem:item,currentHp:hp);
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Fact] public void CurrentCatalogFlagsAreSourceBoundedAndAncientPowerIsNotContactInGen9()
    {foreach(var move in Enum.GetValues<MoveId>())_=SourceContactRules067.MoveFlags(move);Assert.False(SourceContactRules067.MoveFlags(MoveId.AncientPower).MakesContact);Assert.True(SourceContactRules067.MoveFlags(MoveId.RapidSpin).MakesContact);Assert.True(SourceContactRules067.MoveFlags(MoveId.FirePunch).PunchingMove);Assert.Equal(1,SourceContactRules067.Damage(1));Assert.Equal(10,SourceContactRules067.Damage(87));}
    [Theory] [InlineData(24)] [InlineData(160)]
    public void OriginalRetaliationUsesUserMaxHpAndConsumesNoExtraRng(ushort ability)
    {
        var player=Mon(1,MoveId.Tackle);var s=Single(player,Mon(2,ability:ability));var control=Single(player,Mon(2));var rng=new Sfc32Random(40);var other=new Sfc32Random(40);var t=s.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Withdraw);var plain=control.ResolveTurn(MoveId.Tackle,ref other,MoveId.Withdraw);var e=Assert.Single(t.Player.ContactReactions!);
        Assert.Equal(player.MaxHp-Math.Max(1,player.MaxHp/8),s.PlayerHp);Assert.Equal(ability,e.Ability);Assert.Equal("Applied",e.Reason);Assert.Equal(plain.Player.Damage,t.Player.Damage);Assert.Equal(other.Capture(),rng.Capture());
    }
    [Theory] [InlineData(98,null,"MagicGuard")] [InlineData(203,null,"LongReach")] [InlineData(0,ItemId.ProtectivePads,"ProtectivePads")] [InlineData(103,ItemId.ProtectivePads,"Applied")]
    public void SourceProtectionsAndKlutzDeterminePassiveDamage(ushort ability,ItemId? item,string reason)
    {
        var player=Mon(1,MoveId.Tackle,ability,item:item);var s=Single(player,Mon(2,ability:24));var rng=new Sfc32Random(40);var t=s.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Withdraw);Assert.Equal(reason,Assert.Single(t.Player.ContactReactions!).Reason);Assert.Equal(item,s.PlayerHeldItem);Assert.Equal(reason=="Applied"?player.MaxHp-player.MaxHp/8:player.MaxHp,s.PlayerHp);
    }
    [Theory] [InlineData(MoveId.WaterGun)] [InlineData(MoveId.AncientPower)]
    public void NonContactDoesNotTriggerDespitePhysicalOrRawFlagPresence(MoveId move)
    {var s=Single(Mon(1,move),Mon(2,ability:24));var rng=new Sfc32Random(40);var t=s.ResolveTurn(move,ref rng,MoveId.Withdraw);Assert.Null(t.Player.ContactReactions);Assert.Equal(s.Player.CalculateStats().Hp,s.PlayerHp);}
    [Fact] public void TargetMayFaintButSturdyOnUserDoesNotProtectAgainstPassiveContactKo()
    {
        var s=Single(Mon(1,MoveId.Tackle,5,1),Mon(2,ability:24,hp:1));var rng=new Sfc32Random(40);var t=s.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Withdraw);Assert.Equal(0,s.PlayerHp);Assert.Equal(0,s.OpponentHp);Assert.Equal(BattleStatus.Draw,t.Status);Assert.Equal(0,Assert.Single(t.Player.ContactReactions!).HpAfter);Assert.False(t.Opponent.Executed);
    }
    [Fact] public void DrainHealsBeforeContactRetaliationAndKeepsLowHpUserAlive()
    {
        var s=Single(Mon(1,MoveId.LeechLife,hp:1,species:SpeciesId.Torchic),Mon(2,ability:24));var rng=new Sfc32Random(40);var t=s.ResolveTurn(MoveId.LeechLife,ref rng,MoveId.Withdraw);var e=Assert.Single(t.Player.ContactReactions!);Assert.True(t.Player.DrainHealHp>0);Assert.Equal(1+t.Player.DrainHealHp,e.HpBefore);Assert.Equal(Math.Max(0,e.HpBefore-s.Player.CalculateStats().Hp/8),s.PlayerHp);Assert.True(s.PlayerHp>0);
    }
    [Fact] public void RapidSpinBoostPrecedesContactKoButGen9CleanupRequiresLivingUser()
    {
        var s=Single(Mon(1,MoveId.RapidSpin,hp:1),Mon(2,MoveId.Spikes,24));var rng=new Sfc32Random(40);s.ResolveTurn(MoveId.Withdraw,ref rng,MoveId.Spikes);var t=s.ResolveTurn(MoveId.RapidSpin,ref rng,MoveId.Spikes);Assert.Equal(7,s.PlayerStages[Stat.Speed]);Assert.Equal(0,s.PlayerHp);Assert.Null(t.Player.RemovedHazards);Assert.True(s.SpikesLayers067(0)>0);Assert.Equal("Applied",Assert.Single(t.Player.ContactReactions!).Reason);Assert.Equal(39,s.PlayerPp[MoveId.RapidSpin]);
    }
    [Theory] [InlineData(false)] [InlineData(true)]
    public void ContactSpreadVisitsAutomaticGroupTargetsAndStopsRetaliatingAfterUserKo(bool tiny)
    {
        var s=new BattleState(new[]{Mon(1,MoveId.BreakingSwipe,hp:tiny?(ushort)1:null),Mon(2,ability:24),Mon(3),Mon(4,ability:160)});var rng=new Sfc32Random(40);var t=s.ResolveDoublesTurn([new(0,MoveId.BreakingSwipe,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng);var a=t.Actions.Single(a=>a.Actor==0).Result;
        Assert.Equal(tiny?new[]{1}:new[]{1,3},a.ContactReactions!.Select(e=>e.Target));Assert.All(a.SpreadTargets!,hit=>Assert.True(hit.HpAfter<hit.HpBefore));Assert.Equal(tiny?0:s.Player.CalculateStats().Hp-2*(s.Player.CalculateStats().Hp/8),t.Participants[0].Member.CurrentHp);Assert.Equal(5,t.Participants[1].Stages[Stat.Attack]);Assert.Equal(5,t.Participants[3].Stages[Stat.Attack]);
    }
    [Fact] public void SleepCancellationCannotRetaliateAndDoesNotSpendPp()
    {
        var s=Single(Mon(1,MoveId.Tackle),Mon(2,ability:24));s.PlayerStatus.Restore(new(PrimaryStatusCondition.Sleep,SleepTurns:3));var rng=new Sfc32Random(40);var t=s.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Withdraw);Assert.Null(t.Player.ContactReactions);Assert.Equal(35,s.PlayerPp[MoveId.Tackle]);Assert.Equal(s.Player.CalculateStats().Hp,s.PlayerHp);
    }
    [Fact] public void SuppressionRejectsCompleteDoublesChoicesBeforeMutationOrRandom()
    {
        var s=new BattleState(new[]{Mon(1,MoveId.Tackle),Mon(2,ability:24),Mon(3),Mon(4,ability:256)});var rng=new Sfc32Random(40);var before=rng.Capture();var json=JsonSerializer.Serialize(s.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>s.ResolveDoublesTurn([new(0,MoveId.Tackle,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng));Assert.Equal(before,rng.Capture());Assert.Equal(json,JsonSerializer.Serialize(s.ParticipantSnapshots()));
    }
}
