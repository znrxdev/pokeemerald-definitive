using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PokemonCenterNurse005Tests
{
    private const string Map = "MAP_OLDALE_TOWN_POKEMON_CENTER_1F";
    private const string Entry = "OldaleTown_PokemonCenter_1F_EventScript_Nurse";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceNurseChoiceAndHealingWaitUseTheActualParty(bool accept)
    {
        var maps = LegalNewGameTests.Content().Maps;
        var bundle = JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(
            Path.Combine(LegalNewGameTests.Root, "Events", "oldale-healing-005.json")), EventContentCatalog.JsonOptions)!;
        var content = new EventContentCatalog(bundle, movementEnabled: true, sourceObjectsEnabled: true,
            sceneServicesEnabled: true);
        var world = new WorldState(Map, 7, 4, Facing.Up, maps);
        world.MarkFreshNewGame();
        world.SetPlayerIdentity("HOENN", 1);
        var objects = new NativeObjectRegistry();
        var nurse = maps.Find(Map)!.Objects.Single(actor => actor.LocalId == "LOCALID_OLDALE_NURSE");
        objects.EnterMap(Map, world,
            [new(Map, nurse.LocalId, nurse.GraphicsId, nurse.X, nurse.Y, Facing.Down,
                nurse.MovementType, Entry, "", "source", nurse.Flag)]);

        var generator = new Sfc32Random(7);
        var member = CampaignBattleRules066.Create(SpeciesId.Mudkip, 5, ref generator) with
        {
            CurrentHp = 0,
            Status = new(PrimaryStatusCondition.Poison),
            OriginalTrainerId = 75
        };
        member = member with { Moves = member.Moves.Select(move => move with { CurrentPp = 0 }).ToArray() };
        var party = new PartyState([member]);
        var owner = new ApplicationGameState(party, generator.Capture());
        var before = owner.RandomState;
        var events = new WorldEventSession(world, objects, content, owner, options: new(TextSpeed.Instant));

        var start = events.Interact(avatarBusy: false);
        Assert.True(start.Accepted, start.Reason);
        int? firstBall = null, fanfareStart = null, healed = null;
        bool selected = false, sawBow = false;
        for (int tick = 1; tick <= 900 && events.IsActive; tick++)
        {
            events.Tick(tick, null);
            Assert.False(events.Snapshot.LastResult.StartsWith("EventFailed", StringComparison.Ordinal),
                events.Snapshot.LastResult);
            if (events.PokemonCenterHeal005?.Balls.Count > 0) firstBall ??= tick;
            if (events.Fanfare?.Snapshot?.Identity == "MUS_HEAL") fanfareStart ??= tick;
            if (party.Slots[0]!.CurrentHp > 0) healed ??= tick;
            sawBow |= events.MovementPoses.Any(pose => pose.Command == "nurse_joy_bow");
            if (events.Choice is { } choice)
            {
                // Acknowledge each printed intro page before submitting the source choice.
                if (events.Snapshot.Dialogue is { } text && (!text.TextComplete || text.Page < text.PageCount))
                    events.Confirm(text.ExecutionId, text.Revision);
                else
                {
                    var result = events.SelectChoice(choice.ExecutionId, choice.Revision, accept);
                    Assert.True(result.Accepted, result.Reason + " " + JsonSerializer.Serialize(events.Snapshot.Trace));
                    selected = true;
                }
            }
            else if (events.Snapshot is { Dialogue: { } text } snapshot &&
                snapshot.Phase is "SuspendedForChoice" or "SuspendedForText")
                events.Confirm(text.ExecutionId, text.Revision);
        }

        Assert.True(selected);
        Assert.False(events.IsActive, events.Snapshot.LastResult);
        Assert.Equal("EventCompleted", events.Snapshot.LastResult);
        Assert.Equal(owner.RandomState, before);
        Assert.Equal(member.Personality, party.Slots[0]!.Personality);
        Assert.Equal(member.OriginalTrainerId, party.Slots[0]!.OriginalTrainerId);
        Assert.Equal(accept ? 1 : 0, world.GetVar("GAME_STAT_GAME_STAT_USED_POKECENTER"));

        if (!accept)
        {
            Assert.Same(member, party.Slots[0]);
            Assert.Null(firstBall);
            Assert.Null(fanfareStart);
            Assert.Null(healed);
            Assert.False(sawBow);
            return;
        }

        Assert.Equal(32, fanfareStart - firstBall);
        Assert.True(healed - fanfareStart >= 161);
        Assert.True(sawBow);
        var restored = party.Slots[0]!;
        Assert.Equal(restored.MaxHp, restored.CurrentHp);
        Assert.Equal(PrimaryStatusCondition.None, restored.Status.Condition);
        Assert.All(restored.Moves, move => Assert.Equal(move.MaxPp, move.CurrentPp));
        Assert.Single(events.Sounds!.Requests, cue => cue.Identity == "SE_BALL");
    }
}