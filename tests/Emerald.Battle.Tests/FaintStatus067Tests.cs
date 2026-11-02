using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class FaintStatus067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,ushort? hp=null,PersistentStatus status=default)
        =>PartyPokemon.Create(id,new(SpeciesId.Mudkip,30,ExperienceTables.MediumSlow(30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:hp,status:status);
    private static BattleState Single(PartyPokemon user,PartyPokemon target)
    {var s=new BattleState(user.Pokemon,target.Pokemon,user.Moves.Select(m=>(MoveId)m.MoveId),target.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(user);s.SwitchOpponent(target);return s;}
    [Theory][InlineData(PrimaryStatusCondition.Poison)][InlineData(PrimaryStatusCondition.Burn)][InlineData(PrimaryStatusCondition.ToxicPoison)]
    public void DirectKoClearsTargetStatusAndCountersWithoutAddingRandom(PrimaryStatusCondition status)
    {
        var target=Mon(2,hp:1,status:new(status,14));var s=Single(Mon(1,MoveId.QuickAttack),target);var control=Single(Mon(1,MoveId.QuickAttack),target with{Status=default});var rng=new Sfc32Random(40);var other=new Sfc32Random(40);s.ResolveTurn(MoveId.QuickAttack,ref rng,MoveId.Withdraw);control.ResolveTurn(MoveId.QuickAttack,ref other,MoveId.Withdraw);Assert.Equal(0,s.OpponentHp);Assert.Equal(default,s.OpponentPersistentStatus);Assert.Equal(other.Capture(),rng.Capture());Assert.Equal(0,s.OpponentStatus.FreezeChecks);
    }
    [Fact] public void ContactKoCleansUserAfterReactionAndPreservesCause()
    {
        var s=Single(Mon(1,MoveId.QuickAttack,hp:1,status:new(PrimaryStatusCondition.ToxicPoison,14)),Mon(2,ability:24));var rng=new Sfc32Random(40);var t=s.ResolveTurn(MoveId.QuickAttack,ref rng,MoveId.Withdraw);Assert.Equal("Applied",Assert.Single(t.Player.ContactReactions!).Reason);Assert.Equal(0,s.PlayerHp);Assert.Equal(default,s.PlayerPersistentStatus);Assert.Equal(BattleStatus.Lost,t.Status);
    }
    [Fact] public void StruggleRecoilClearsNewContactBurnOnlyAfterAbilityEvent()
    {
        for(uint seed=0;seed<128;seed++)
        {
            var user=Mon(1,MoveId.Tackle,hp:1);user=user with{Moves=[user.Moves[0] with{CurrentPp=0}]};var s=Single(user,Mon(2,ability:49));var rng=new Sfc32Random(seed);var t=s.ResolveTurn(MoveId.Struggle,ref rng,MoveId.Withdraw);var contact=Assert.Single(t.Player.ContactReactions!);if(contact.Reason!="Applied")continue;
            Assert.True(contact.StatusEffect!.Value.Applied);Assert.Equal(PrimaryStatusCondition.Burn,contact.Condition);Assert.Equal(1,t.Player.RecoilHp);Assert.Equal(0,s.PlayerHp);Assert.Equal(default,s.PlayerPersistentStatus);return;
        }
        Assert.Fail("No deterministic Flame Body success before Struggle recoil");
    }
    [Theory][InlineData(PrimaryStatusCondition.Poison)][InlineData(PrimaryStatusCondition.Burn)][InlineData(PrimaryStatusCondition.ToxicPoison)]
    public void ResidualKoUsesSameCleanupInSinglesAndDoublesAndKeepsEventCause(PrimaryStatusCondition status)
    {
        var user=Mon(1,hp:1,status:new(status,14));var s=Single(user,Mon(2));var rng=new Sfc32Random(40);s.ResolveTurn(MoveId.Withdraw,ref rng,MoveId.Withdraw);Assert.Equal(0,s.PlayerHp);Assert.Equal(default,s.PlayerPersistentStatus);
        var d=new BattleState(new[]{user,Mon(2),Mon(3),Mon(4)},playerReserves:[Mon(5)]);var control=new BattleState(new[]{user with{Pokemon=user.Pokemon with{AbilityId=98}},Mon(2),Mon(3),Mon(4)},playerReserves:[Mon(5)]);var other=new Sfc32Random(40);rng=new(40);var choices=Enumerable.Range(0,4).Select(id=>new DoublesMoveChoice067(id,MoveId.Withdraw,id)).ToArray();var t=d.ResolveDoublesTurn(choices,ref rng);control.ResolveDoublesTurn(choices,ref other);
        Assert.Equal(default,t.Participants[0].Member.Status);Assert.Equal(0,t.Participants[0].Member.CurrentHp);Assert.Equal(status,Assert.Single(t.Residuals).Condition);Assert.Equal(new[]{0},d.PendingDoublesReplacementActors());Assert.Equal(other.Capture(),rng.Capture());
    }
    [Fact] public void PoisonThenLethalRockKeepsEntryEvidenceButClearsOwnedStatusWithoutRandom()
    {
        var user=Mon(1,MoveId.ToxicSpikes);user=user with{Moves=[user.Moves[0],new((int)MoveId.StealthRock,20,20)]};var s=Single(user,Mon(2));var rng=new Sfc32Random(40);s.ResolveTurn(MoveId.ToxicSpikes,ref rng,MoveId.Withdraw);s.ResolveTurn(MoveId.StealthRock,ref rng,MoveId.Withdraw);s.SwitchOpponent(Mon(3,ability:22,hp:1));var before=rng.Capture();var entry=s.ResolveEntryEvents067(ref rng)!;
        Assert.Equal(new[]{"ToxicSpikes","StealthRock"},entry.Hazards!.Select(e=>e.Hazard));Assert.True(entry.Hazards![0].StatusEffect!.Value.Applied);Assert.Equal(0,s.OpponentHp);Assert.Equal(default,s.OpponentPersistentStatus);Assert.Empty(entry.Events);Assert.Equal(before,rng.Capture());
    }
    [Fact] public void LivingPoisonedMemberRetainsStatusAndToxicCounter()
    {
        var s=Single(Mon(1,status:new(PrimaryStatusCondition.ToxicPoison,1)),Mon(2));
        // Simulate escalation already accumulated in this field stay. Entry
        // now correctly resets the previous party's battle-local toxic count.
        s.PlayerStatus.Restore(new(PrimaryStatusCondition.ToxicPoison,1));
        var rng=new Sfc32Random(40);s.ResolveTurn(MoveId.Withdraw,ref rng,MoveId.Withdraw);Assert.True(s.PlayerHp>0);Assert.Equal(PrimaryStatusCondition.ToxicPoison,s.PlayerStatus.Condition);Assert.Equal(2,s.PlayerStatus.ToxicCounter);
    }
}
