using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveDewfordClinic()
    {
        const string map = "MAP_DEWFORD_TOWN_POKEMON_CENTER_1F";
        var counter = new MapPosition(map, 7, 4);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle Continue");
        var member = _session.Party.Active ?? throw new InvalidOperationException("No Pokémon in the private clinic fixture.");
        _session.Party.SetSlot(_session.Party.ActiveSlot, member with { CurrentHp = 1 });
        _overworldOwner!.EnableDeveloperAccess();
        try { _session.TravelForDevelopment(counter); }
        finally { _overworldOwner.DisableDeveloperAccess(); }
        await WaitForge(() => _session.SaveBlockedReason is null, "settle in front of the nurse");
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
            await WaitForge(() => events.Fanfare?.Snapshot is { Identity: "MUS_HEAL", TaskActive: true },
                "start the existing healing fanfare");
            if (_session.Party.Active!.CurrentHp != 1 || _session.SaveBlockedReason is null)
                throw new InvalidOperationException("Clinic healed or restored input before the fanfare ended.");
            await ReadClinicDialogue("waiting");
            if (_session.Party.Active!.CurrentHp != member.MaxHp ||
                events.Fanfare?.Snapshot is { TaskActive: true })
                throw new InvalidOperationException("Clinic did not finish healing before confirming recovery.");
            await ReadClinicDialogue("recovery");
            await ReadClinicDialogue("farewell");
            await WaitForge(() => _session.SaveBlockedReason is null, "release after healing");
        }
        await ForgeStep(Facing.Down);
        if (_session.WorldSnapshot.Position != new MapPosition(map, 7, 5))
            throw new InvalidOperationException("Clinic did not return input to the field.");

        async Task ReadClinicDialogue(string phase)
        {
            await WaitForge(() => events.Snapshot.Dialogue is not null, "show clinic " + phase);
            await AcknowledgeForgeDialogue(events.Snapshot.Dialogue!.RawText, "dewford-clinic-" + phase, settle: false);
        }
    }
}
