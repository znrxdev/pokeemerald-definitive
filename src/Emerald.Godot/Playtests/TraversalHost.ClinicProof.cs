using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveCampaignClinic(bool mauville)
    {
        string map = mauville ? "MAP_MAUVILLE_CITY_POKEMON_CENTER_1F" : "MAP_DEWFORD_TOWN_POKEMON_CENTER_1F";
        string proof = mauville ? "mauville-clinic" : "dewford-clinic";
        var counter = new MapPosition(map, 7, 4);
        var doorway = mauville ? new MapPosition("MAP_MAUVILLE_CITY", 22, 6) : new MapPosition("MAP_DEWFORD_TOWN", 2, 11);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle Continue");
        var member = _session.Party.Active ?? throw new InvalidOperationException("No Pokémon in the private clinic fixture.");
        _session.Party.SetSlot(_session.Party.ActiveSlot, member with { CurrentHp = 1 });
        _overworldOwner!.EnableDeveloperAccess();
        try { _session.TravelForDevelopment(doorway); }
        finally { _overworldOwner.DisableDeveloperAccess(); }
        await ForgeStep(Facing.Up);
        if (_session.WorldSnapshot.Position.Map != map)
            throw new InvalidOperationException($"The {doorway.Map} door did not open the clinic.");
        var clinic = _session.Catalogue.Find(map)!;
        if (mauville && _session.Respawn != "HEAL_LOCATION_MAUVILLE_CITY")
            throw new InvalidOperationException("Entering the Center did not update the recovery location.");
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
            if (mauville)
                await AdvanceMuseumUntil(() => events.Choice is not null, "show the shared nurse choice");
            else
            {
                await ReadClinicDialogue("greeting");
                await ReadClinicDialogue("service");
                await ReadClinicDialogue("prompt");
                await WaitForge(() => events.AuthoredChoice is not null, "show the clinic choice");
            }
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
            if (!mauville) await ReadClinicDialogue("accepted");
            await WaitForge(() => events.PokemonCenterHeal is { Active: true, Balls.Count: > 0 },
                "place a ball on the clinic counter", frameLimit: 600);
            MapPosition? expectedAnchor = mauville ? null : counter;
            if (events.PokemonCenterHeal!.Counter != expectedAnchor || _centerHeal is not { Visible: true })
                throw new InvalidOperationException("The healing animation was not anchored at the clinic counter.");
            await CaptureForgeViewport(proof + "-balls");
            await WaitForge(() => events.PokemonCenterHeal is { MonitorVisible: true } &&
                events.Fanfare?.Snapshot is { Identity: "MUS_HEAL", TaskActive: true }, "flash the clinic monitor");
            await CaptureForgeViewport(proof + "-monitor");
            if (_session.Party.Active!.CurrentHp != 1 || _session.SaveBlockedReason is null)
                throw new InvalidOperationException("Clinic healed or restored input before the fanfare ended.");
            if (mauville)
                await WaitForge(() => _session.Party.Active!.CurrentHp == member.MaxHp, "restore party health", frameLimit: 600);
            else
                await ReadClinicDialogue("waiting");
            if (_session.Party.Active!.CurrentHp != member.MaxHp ||
                events.Fanfare?.Snapshot is { TaskActive: true } || _centerHeal is { Visible: true })
                throw new InvalidOperationException("Clinic did not finish healing and clear the presentation before confirming recovery.");
            if (mauville)
                await AdvanceMuseumUntil(() => _session.SaveBlockedReason is null && !events.RequiresNeutralInput,
                    "release after shared nurse healing");
            else
            {
                await ReadClinicDialogue("recovery");
                await ReadClinicDialogue("farewell");
                await WaitForge(() => _session.SaveBlockedReason is null, "release after healing");
            }
        }
        await ForgeStep(Facing.Down);
        if (_session.WorldSnapshot.Position != new MapPosition(map, 7, 5))
            throw new InvalidOperationException("Clinic did not return input to the field.");
        if (mauville)
        {
            var stairs = clinic.Warps.Single(warp => warp.DestinationMap == "MAP_MAUVILLE_CITY_POKEMON_CENTER_2F");
            if (_session.Catalogue.Find(stairs.DestinationMap) is not null)
                throw new InvalidOperationException("The offline campaign mounted the connectivity floor.");
            if (!clinic.Objects.Any(actor => actor.LocalId == Emerald.Application.PokemonCenterMaintenance.LocalId &&
                actor.X == stairs.X && actor.Y == stairs.Y))
                throw new InvalidOperationException("The shared scientist is missing from the stair.");
            await WalkForgeRoute(clinic, stairs.X + 1, stairs.Y);
            var approach = _session.WorldSnapshot.Position;
            Inject(nameof(Facing.Left));
            await WaitForge(() => _session.Snapshot.Phase == "Blocked", "block the upstairs approach");
            Inject(null);
            await WaitForge(() => _session.SaveBlockedReason is null, "settle in front of the scientist");
            if (_session.WorldSnapshot.Position != approach)
                throw new InvalidOperationException("The upstairs approach moved the player.");
            await AcknowledgeDewfordInteriorInteraction(proof + "-blocked-stairs");
        }
        await WalkForgeRoute(clinic, 7, 7);
        await CrossInteriorPortal(Facing.Down, doorway.Map);
        if (_session.WorldSnapshot.Position.Map != doorway.Map || _centerHeal is { Visible: true })
            throw new InvalidOperationException($"The clinic did not return to {doorway.Map} after healing.");

        async Task ReadClinicDialogue(string phase)
        {
            await WaitForge(() => events.Snapshot.Dialogue is not null, "show clinic " + phase);
            await AcknowledgeForgeDialogue(events.Snapshot.Dialogue!.RawText, proof + "-" + phase, settle: false);
        }
    }
}
