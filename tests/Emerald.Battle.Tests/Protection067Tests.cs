using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class Protection067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,SpeciesId species=SpeciesId.Mudkip,MoveId? second=null)
    {var moves=second is{} other?new[]{move,other}:new[]{move};return PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),moves.Select(m=>new MoveState((int)m,MoveCatalog.Get(m).Pp,MoveCatalog.Get(m).Pp)));}
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Theory][InlineData(MoveId.Protect,10)][InlineData(MoveId.Detect,5)]
    public void OrdinaryProtectionPrecedesDamageAndAccuracyButKeepsPpBoundary(MoveId move,byte pp)
    {
        var s=Single(Mon(1,move,species:SpeciesId.Treecko),Mon(2,MoveId.Tackle));var r=new Sfc32Random(1);var t=s.ResolveTurn(move,ref r,MoveId.Tackle);
        Assert.True(t.Player.Protection!.Success);Assert.Equal(1,t.Player.Protection.Denominator);Assert.Null(t.Player.Protection.Sample);Assert.True(t.Opponent.BlockedByProtection);Assert.Null(t.Opponent.Damage);Assert.Null(t.Opponent.Accuracy);Assert.Equal(73,s.PlayerHp);Assert.Equal(pp-1,s.PlayerPp[move]);Assert.Equal(34,s.OpponentPp[MoveId.Tackle]);Assert.Equal(21u,r.Capture().Counter);Assert.False(s.PlayerVolatile.Protected);Assert.Equal(1,s.PlayerVolatile.ConsecutiveProtectUses);Assert.Equal(4,BattleSourceRules.Priority(move));Assert.Equal(0,MoveCatalog.Get(move).Accuracy);Assert.Equal(move==MoveId.Detect?PokemonType.Fighting:PokemonType.Normal,MoveCatalog.Get(move).Type);
    }
    [Fact] public void ProtectAndDetectShareChainAndNonProtectionActionResetsIt()
    {
        var s=Single(Mon(1,MoveId.Protect,species:SpeciesId.Treecko,second:MoveId.Detect),Mon(2));var r=new Sfc32Random(1);s.ResolveTurn(MoveId.Protect,ref r,MoveId.Withdraw);var t=s.ResolveTurn(MoveId.Detect,ref r,MoveId.Withdraw);Assert.Equal(3,t.Player.Protection!.Denominator);Assert.NotNull(t.Player.Protection.Sample);Assert.Equal(t.Player.Protection.Before.Counter+1,t.Player.Protection.After.Counter);
        s=Single(Mon(1,MoveId.Protect,species:SpeciesId.Treecko,second:MoveId.Tackle),Mon(2));r=new(1);s.ResolveTurn(MoveId.Protect,ref r,MoveId.Withdraw);s.ResolveTurn(MoveId.Tackle,ref r,MoveId.Withdraw);t=s.ResolveTurn(MoveId.Protect,ref r,MoveId.Withdraw);Assert.Equal(0,t.Player.Protection!.UsesBefore);Assert.Null(t.Player.Protection.Sample);Assert.True(t.Player.Protection.Success);
    }
    [Fact] public void LastCombatantFailsWithoutRandomSampleEvenOnItsFirstAttempt()
    {
        var s=Single(Mon(1,MoveId.Protect),Mon(2,MoveId.Detect,species:SpeciesId.Treecko));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.Protect,ref r,MoveId.Detect);Assert.True(t.Opponent.Protection!.Success);Assert.False(t.Player.Protection!.Success);Assert.Equal("LastToMove",t.Player.Protection.Reason);Assert.Null(t.Player.Protection.Sample);Assert.Equal(9,s.PlayerPp[MoveId.Protect]);Assert.Equal(0,s.PlayerVolatile.ConsecutiveProtectUses);
    }
    [Fact] public void ChanceDenominatorsClampAfterThirdConsecutiveSuccess()
    {Assert.Equal(new[]{1,3,9,27,27},new byte[]{0,1,2,3,255}.Select(SourceProtectionRules067.Denominator));}
    [Fact] public void ProtectionExpiresAndNewEnemyAttackUsesTheNormalDamagePath()
    {
        var s=Single(Mon(1,MoveId.Protect,species:SpeciesId.Treecko,second:MoveId.Withdraw),Mon(2,MoveId.Tackle));var r=new Sfc32Random(1);s.ResolveTurn(MoveId.Protect,ref r,MoveId.Tackle);var t=s.ResolveTurn(MoveId.Withdraw,ref r,MoveId.Tackle);Assert.False(t.Opponent.BlockedByProtection);Assert.NotNull(t.Opponent.Damage);Assert.True(s.PlayerHp<73);Assert.Equal(0,s.PlayerVolatile.ConsecutiveProtectUses);
    }
    [Theory][InlineData(MoveId.Toxic)][InlineData(MoveId.DoubleKick)]
    public void ProtectedTargetSkipsStatusOrMultistrikeCountAndPressureStillConsumesPp(MoveId attack)
    {
        var s=Single(Mon(1,MoveId.Protect,46,species:SpeciesId.Treecko),Mon(2,attack,99));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.Protect,ref r,attack);Assert.True(t.Opponent.BlockedByProtection);Assert.Null(t.Opponent.StrikeCount);Assert.Null(t.Opponent.FixedStrikes);Assert.Equal(PrimaryStatusCondition.None,s.PlayerStatus.Condition);Assert.Equal(MoveCatalog.Get(attack).Pp-2,s.OpponentPp[attack]);Assert.Equal(21u,r.Capture().Counter);
    }
    [Fact] public void SharedMoveEndPreservesStaticEarlyDrawForProtectedFailure()
    {
        var s=Single(Mon(1,MoveId.Protect,9,species:SpeciesId.Treecko),Mon(2,MoveId.Tackle));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.Protect,ref r,MoveId.Tackle);Assert.Single(t.Player.ContactReactions!);Assert.Contains(Assert.Single(t.Opponent.ContactReactions!).Reason,new[]{"ChanceFailed","UnableToMove"});Assert.Equal(23u,r.Capture().Counter);Assert.Equal(PrimaryStatusCondition.None,s.OpponentStatus.Condition);
    }
    [Fact] public void OneProtectedRecipientDoesNotBlockSpreadDamageToItsPartner()
    {
        var s=new BattleState(new[]{Mon(1,MoveId.Protect,species:SpeciesId.Treecko),Mon(2,MoveId.Swift),Mon(3),Mon(4)});var r=new Sfc32Random(1);var t=s.ResolveDoublesTurn([new(0,MoveId.Protect,0),new(1,MoveId.Swift,0),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref r);var a=t.Actions.Single(a=>a.Actor==1).Result;Assert.True(a.SpreadTargets!.Single(h=>h.Target==0).Protected);Assert.Null(a.SpreadTargets!.Single(h=>h.Target==0).Accuracy);Assert.Equal(73,t.Participants[0].Member.CurrentHp);Assert.True(t.Participants[2].Member.CurrentHp<79);
    }
    [Fact] public void ProtectionStopsOnlyOneGroupStatTargetAndIgnoreFlagRetainsItsSourceMeaning()
    {
        var s=new BattleState(new[]{Mon(1,MoveId.Protect,species:SpeciesId.Treecko),Mon(2,MoveId.Growl),Mon(3),Mon(4)});var r=new Sfc32Random(1);var t=s.ResolveDoublesTurn([new(0,MoveId.Protect,0),new(1,MoveId.Growl,0),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref r);var a=t.Actions.Single(a=>a.Actor==1).Result;Assert.True(a.PrimaryStatTargets!.Single(h=>h.Target==0).Protected);Assert.Equal(6,t.Participants[0].Stages[Stat.Attack]);Assert.Equal(5,t.Participants[2].Stages[Stat.Attack]);Assert.True(SourceProtectionRules067.Ignores(MoveId.Howl));
    }
    [Theory][InlineData(MoveId.Growl)][InlineData(MoveId.Swift)]
    public void BothProtectedRecipientsExposeFailedGroupActionWithoutInventingAccuracy(MoveId move)
    {
        var s=new BattleState(new[]{Mon(1,MoveId.Protect,species:SpeciesId.Treecko),Mon(2,move),Mon(3,MoveId.Detect),Mon(4)});var r=new Sfc32Random(1);var turn=s.ResolveDoublesTurn([new(0,MoveId.Protect,0),new(1,move,0),new(2,MoveId.Detect,2),new(3,MoveId.Withdraw,3)],ref r);var a=turn.Actions.Single(a=>a.Actor==1).Result;Assert.False(a.Hit);Assert.True(a.BlockedByProtection);Assert.Equal(23u,r.Capture().Counter);Assert.Equal(6,turn.Participants[0].Stages[Stat.Attack]);Assert.Equal(6,turn.Participants[2].Stages[Stat.Attack]);
    }
    [Theory][InlineData(158)][InlineData(260)][InlineData(311)]
    public void UnreviewedPriorityOrContactBypassRejectsBeforeCommit(ushort ability)
    {var s=Single(Mon(1,MoveId.Protect,species:SpeciesId.Treecko),Mon(2,MoveId.Tackle,ability));var r=new Sfc32Random(1);var before=r.Capture();var state=JsonSerializer.Serialize(s.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>s.ResolveTurn(MoveId.Protect,ref r,MoveId.Tackle));Assert.Equal(before,r.Capture());Assert.Equal(state,JsonSerializer.Serialize(s.ParticipantSnapshots()));}
}
