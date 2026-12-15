using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PursuitPlaybackTests
{
    private static readonly Sfc32State Random = new(11, 22, 33, 44, 1);
    private static readonly ActionResult Idle = new(false, false, null, null, null);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PursuitShowsTheDepartingIdentityAndOnlyRecallsASurvivingTarget(bool knockout)
    {
        var before = new CampaignBattleSnapshot("pursuit", 1, "Actions", 0, true, 0, 0, "",
            SpeciesId.Mudkip, SpeciesId.Treecko, 16, 16, 30, 30, 35, 35, [], null, Random)
        {
            PlayerIdentity = 1, OpponentIdentity = 2, PlayerName = "Mudkip", OpponentName = "Treecko"
        };
        var after = knockout ? before with { PlayerHp = 0, Phase = "ForcedSwitch" }
            : before with { Player = SpeciesId.Torchic, PlayerIdentity = 3, PlayerName = "Torchic", PlayerHp = 37,
                PlayerEntryHp = 37, PlayerMaxHp = 37 };
        ushort hp = (ushort)(knockout ? 0 : 9);
        var intercept = new ActionResult(true, true, MoveId.Pursuit, new((uint)(30 - hp), 100, false, 1, (11, 22, 33, 44)), null)
        {
            SwitchInterception = new(0, hp, 35)
        };
        var visual = new BattleVisualPlayback();
        visual.Observe(before, false);
        visual.CompleteForTest();
        visual.Commit(before, after, new(Idle, intercept, knockout ? BattleStatus.Lost : BattleStatus.AwaitingAction,
            after.PlayerHp, after.OpponentHp, (11, 22, 33, 44)));

        var clips = visual.Pending.ToArray();
        Assert.Equal("PursuitWithdrawal", clips[0].MessageTag);
        var impact = Assert.Single(clips, clip => clip.AnimatesPursuit);
        Assert.True(impact.PursuitOnSwitch);
        Assert.Equal(PursuitPresentation.ImpactSound, impact.Sound.Cue);
        Assert.Equal(before.PlayerIdentity, impact.Before.PlayerIdentity);
        var damaged = Assert.Single(clips, clip => clip.Kind == BattleVisualKind.Hp);
        Assert.Equal(before.PlayerIdentity, damaged.After.PlayerIdentity);
        Assert.Equal(hp, damaged.After.PlayerHp);
        Assert.True(Array.IndexOf(clips, damaged) > Array.IndexOf(clips, impact));
        if (knockout)
        {
            Assert.DoesNotContain(clips, clip => clip.Kind is BattleVisualKind.Recall or BattleVisualKind.SendOut);
            Assert.Contains(clips, clip => clip.MessageTag == "Faint");
        }
        else
        {
            var recall = Assert.Single(clips, clip => clip.Kind == BattleVisualKind.Recall);
            var sendOut = Assert.Single(clips, clip => clip.Kind == BattleVisualKind.SendOut);
            Assert.True(Array.IndexOf(clips, recall) > Array.IndexOf(clips, damaged));
            Assert.Equal(after.PlayerIdentity, sendOut.After.PlayerIdentity);
        }
    }
}
