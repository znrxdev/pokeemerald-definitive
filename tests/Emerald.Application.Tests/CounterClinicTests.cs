using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CounterClinicTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NurseAcrossCounterCanBeDeclinedOrRestoreTheParty(bool cancel)
    {
        var street = new NativeMap("MAP_STREET", "Street", 5, 5, "tiles", new(2, 3), new NativeTerrain[25], [])
        {
            Warps = [new("entrance", new(2, 2), "MAP_CLINIC", "exit")]
        };
        var clinic = street with
        {
            Id = "MAP_CLINIC", Name = "Clinic", Terrain = new NativeTerrain[25],
            Actors = [new("nurse", new(2, 1), NativeFacing.Down, "npc", "talk")],
            Events = [new("talk", [new ChoiceAction("Treat the party?",
                [new("yes", "Yes", [new HealPartyAction()]), new("no", "No", [])], "no")])],
            Warps = [new("exit", new(2, 4), street.Id, "entrance")]
        };
        street.Terrain[street.Index(new(2, 2))] = NativeTerrain.Portal;
        clinic.Terrain[clinic.Index(new(2, 4))] = NativeTerrain.Portal;
        clinic.Terrain[clinic.Index(new(2, 2))] = NativeTerrain.Counter;
        Assert.False(NativeContentValidation.IsWalkable(clinic, new(2, 2)));
        var project = new NativeProject(1, "clinic", "Clinic", [], [street, clinic]);
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        Assert.Equal(NativeTerrain.Counter, NativeWorldAdapter.ProjectTerrain(content.Maps.Find(clinic.Id)!.Cell(2, 2)!));
        var game = new TraversalSession(content.Maps, clinic.Id, 2, 3, Facing.Up,
            eventContent: content.Events, warpResources: _ => WarpResourceStatus.Available);
        var creature = new PersistentPokemon(SpeciesId.Zigzagoon, 5, 125, NatureId.Hardy, new(), new(), 0);
        var partner = PartyPokemon.Create(23, creature, [new(33, 1, 35)]) with
        { CurrentHp = 1, Status = new(PrimaryStatusCondition.Poison) };
        game.Party.Add(partner);
        for (int tick = 0; tick < 6; tick++) game.Tick(null);
        var events = game.Events!;
        Assert.True(EventProductCommands.Activate(game).Accepted, events.Snapshot.LastResult);
        bool answered = false;
        for (int i = 0; i < 240 && events.IsActive; i++)
        {
            if (events.AuthoredChoice is { } prompt)
            {
                Assert.True(events.SelectAuthoredChoice(prompt.ExecutionId, prompt.Revision, cancel: cancel).Accepted);
                answered = true;
            }
            else if (events.CanConfirmDialogue)
                Assert.True(EventProductCommands.Activate(game).Accepted);
            game.Tick(null);
        }
        Assert.True(answered);
        Assert.False(events.IsActive);
        game.Tick(null);
        Assert.Null(game.SaveBlockedReason);
        var patient = game.Party.Slots[0]!;
        Assert.Equal(cancel ? 1 : partner.MaxHp, patient.CurrentHp);
        Assert.Equal(cancel ? 1 : 35, Assert.Single(patient.Moves).CurrentPp);
        Assert.Equal(cancel ? PrimaryStatusCondition.Poison : PrimaryStatusCondition.None, patient.Status.Condition);
        for (int tick = 0; tick < 200 && game.Snapshot.Map == clinic.Id; tick++) game.Tick(Facing.Down);
        Assert.Equal(street.Id, game.Snapshot.Map);
    }
}
