using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveDewfordClinic()
    {
        const string map = "MAP_DEWFORD_TOWN_POKEMON_CENTER_1F";
        var counter = new MapPosition(map, 7, 4);
        var doorway = new MapPosition("MAP_DEWFORD_TOWN", 2, 11);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle Continue");
        var member = _session.Party.Active ?? throw new InvalidOperationException("No Pokémon in the private clinic fixture.");
        _session.Party.SetSlot(_session.Party.ActiveSlot, member with { CurrentHp = 1 });
        _overworldOwner!.EnableDeveloperAccess();
        try { _session.TravelForDevelopment(doorway); }
        finally { _overworldOwner.DisableDeveloperAccess(); }
        await ForgeStep(Facing.Up);
        if (_session.WorldSnapshot.Position.Map != map)
            throw new InvalidOperationException("The Dewford door did not open the clinic.");
        var clinic = _session.Catalogue.Find(map)!;
        // Imported directional exit tiles are legal arrival cells, but the
        // ordinary walking route helper excludes their source behavior.
        await ForgeStep(Facing.Up);
        await WalkForgeRoute(clinic, counter.X, counter.Y);
        Inject(nameof(Facing.Up));
        await WaitForge(() => _session.Snapshot.Facing == Facing.Up, "face the nurse");
        Inject(null);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle the clinic turn");

        var events = _session.Events!;
        for (int visit = 0; visit < 2; visit++)
        {
            TrainerProofKey(Key.Z);
            await ReadClinicDialogue("greeting");
            await ReadClinicDialogue("service");
            await ReadClinicDialogue("prompt");
            await WaitForge(() => events.AuthoredChoice is not null, "show the clinic choice");
            if (visit == 0)
            {
                TrainerProofKey(Key.X);
                await ReadClinicDialogue("declined");
                await WaitForge(() => _session.SaveBlockedReason is null, "release after declining");
                if (_session.Party.Active!.CurrentHp != 1 || events.Fanfare?.Snapshot is { TaskActive: true })
                    throw new InvalidOperationException("Declining clinic care healed or started the fanfare.");
                continue;
            }

            TrainerProofKey(Key.Z);
            await ReadClinicDialogue("accepted");
            await WaitForge(() => events.PokemonCenterHeal is { Active: true, Balls.Count: > 0 },
                "place a ball on the clinic counter");
            if (events.PokemonCenterHeal!.Counter != counter || _centerHeal is not { Visible: true })
                throw new InvalidOperationException("The healing animation was not anchored at the clinic counter.");
            await CaptureForgeViewport("dewford-clinic-balls");
            await WaitForge(() => events.PokemonCenterHeal is { MonitorVisible: true } &&
                events.Fanfare?.Snapshot is { Identity: "MUS_HEAL", TaskActive: true }, "flash the clinic monitor");
            await CaptureForgeViewport("dewford-clinic-monitor");
            if (_session.Party.Active!.CurrentHp != 1 || _session.SaveBlockedReason is null)
                throw new InvalidOperationException("Clinic healed or restored input before the fanfare ended.");
            await ReadClinicDialogue("waiting");
            if (_session.Party.Active!.CurrentHp != member.MaxHp ||
                events.Fanfare?.Snapshot is { TaskActive: true } || _centerHeal is { Visible: true })
                throw new InvalidOperationException("Clinic did not finish healing and clear the presentation before confirming recovery.");
            await ReadClinicDialogue("recovery");
            await ReadClinicDialogue("farewell");
            await WaitForge(() => _session.SaveBlockedReason is null, "release after healing");
        }
        await ForgeStep(Facing.Down);
        if (_session.WorldSnapshot.Position != new MapPosition(map, 7, 5))
            throw new InvalidOperationException("Clinic did not return input to the field.");
        await WalkForgeRoute(clinic, 7, 7);
        await CrossInteriorPortal(Facing.Down, doorway.Map);
        if (_session.WorldSnapshot.Position.Map != doorway.Map || _centerHeal is { Visible: true })
            throw new InvalidOperationException("The clinic did not return to Dewford after healing.");

        async Task ReadClinicDialogue(string phase)
        {
            await WaitForge(() => events.Snapshot.Dialogue is not null, "show clinic " + phase);
            await AcknowledgeForgeDialogue(events.Snapshot.Dialogue!.RawText, "dewford-clinic-" + phase, settle: false);
        }
    }
}
