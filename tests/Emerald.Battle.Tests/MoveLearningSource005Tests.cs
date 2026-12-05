using Emerald.Core;
using Xunit;

namespace Emerald.Battle.Tests;

public sealed class MoveLearningSource005Tests
{
    [Fact]
    public void EffectiveHiddenMoveRuleProtectsAllEightHmsWithoutChangingGeneration()
    {
        Assert.Equal(9,BattleSourceRules.Generation);
        // FOREACH_HM and constants/moves.h, independent native ids.
        foreach(int id in new[]{15,19,57,70,148,249,127,291})
            Assert.False(SourceMoveLearningRules005.CanForget((MoveId)id));
        Assert.True(SourceMoveLearningRules005.CanForget(MoveId.Tackle));
        Assert.True(SourceMoveLearningRules005.CanForget(MoveId.Growl));
    }

    [Fact]
    public void LevelUpAndReminderShareAtomicHiddenMoveRejection()
    {
        MoveId[] current=[MoveId.RockSmash,MoveId.Tackle,MoveId.Growl,MoveId.WaterGun];
        var levelUp=new MoveLearningSession(8,9,current,[new(9,MoveId.RockThrow)]);
        var reminder=MoveLearningSession.ForReminder(current,MoveId.RockThrow);
        foreach(var learning in new[]{levelUp,reminder})
        {
            Assert.False(learning.CanReplace(0));
            Assert.Throws<InvalidOperationException>(()=>learning.Resolve(0));
            Assert.Equal(current,learning.Moves);
            Assert.Equal(MoveId.RockThrow,learning.PendingMove);
            Assert.Equal(MoveLearningStatus.Pending,learning.Status);
            Assert.True(learning.CanReplace(1));
            Assert.Equal(MoveLearningStatus.Completed,learning.Resolve(1));
            Assert.Equal(new[]{MoveId.RockSmash,MoveId.RockThrow,MoveId.Growl,MoveId.WaterGun},learning.Moves);
        }
    }

    [Fact]
    public void ReminderUsesExistingPpPersistenceForFreeSlotsAndReplacement()
    {
        MoveState[] previous=[new((int)MoveId.Tackle,3,56),new((int)MoveId.Growl,7,40)];
        var reminder=MoveLearningSession.ForReminder(previous.Select(move=>(MoveId)move.MoveId),MoveId.WaterGun);
        Assert.Equal(MoveLearningStatus.Completed,reminder.Resolve());
        var actual=MovePpPersistence.Learn(previous,reminder.Moves);
        Assert.Equal(previous,actual.Take(2));
        Assert.Equal(new MoveState((int)MoveId.WaterGun,25,25),actual[2]);
        Assert.Throws<ArgumentException>(()=>MoveLearningSession.ForReminder(reminder.Moves,MoveId.WaterGun));
        Assert.Throws<ArgumentException>(()=>MoveLearningSession.ForReminder([],0));
    }

    [Fact]
    public void ARepeatedMoveInAMultiLevelAwardIsOnlyOfferedAgainWhenUnknown()
    {
        LevelUpMove[] moves = [new(7, MoveId.Pound), new(8, MoveId.Pound), new(9, MoveId.Growl)];
        var accepted = new MoveLearningSession(6, 9, [], moves);
        Assert.Equal(MoveLearningStatus.Pending, accepted.Resolve());
        Assert.Equal(MoveId.Growl, accepted.PendingMove);
        Assert.Equal(MoveLearningStatus.Completed, accepted.Resolve());
        Assert.Equal(new[] { MoveId.Pound, MoveId.Growl }, accepted.Moves);

        var declined = new MoveLearningSession(6, 9, [], moves);
        Assert.Equal(MoveLearningStatus.Pending, declined.CancelPendingMove());
        Assert.Equal(MoveId.Pound, declined.PendingMove);
    }
}
