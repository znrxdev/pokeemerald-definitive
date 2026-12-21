using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private static readonly (string Name, string Map, ushort X, ushort Y, Facing Facing)[] TrainerContactCases =
    [
        ("CALVIN", "MAP_ROUTE102", 32, 14, Facing.Right),
        ("HALEY", "MAP_ROUTE104", 31, 23, Facing.Down),
        ("WINSTON", "MAP_ROUTE104", 20, 25, Facing.Right),
        ("CINDY", "MAP_ROUTE104", 10, 44, Facing.Right),
        ("JAMES", "MAP_PETALBURG_WOODS", 5, 14, Facing.Left),
        ("JERRY", "MAP_ROUTE116", 28, 7, Facing.Down),
        ("KAREN", "MAP_ROUTE116", 21, 16, Facing.Right)
    ];

    private async Task ProveTrainerContact(string phase)
    {
        string name = phase["pokenav-trainer-".Length..].Replace("-reload", "").ToUpperInvariant();
        bool reload = phase.EndsWith("-reload", StringComparison.Ordinal);
        var fixture = TrainerContactCases.Single(item => item.Name == name);
        string flag = "FLAG_POKENAV_CONTACT_" + name;
        var events = _session.Events!;
        var menus = events.Menus!;
        if (!_session.WorldSnapshot.Flags.Contains("FLAG_HAS_MATCH_CALL"))
            throw new InvalidOperationException("The real Match Call tutorial must be completed before this proof.");

        if (!reload)
        {
            if (_session.WorldSnapshot.Flags.Contains(flag))
                throw new InvalidOperationException("Use a private fixture before the trainer is registered.");

            // Prepare a high-level lead in this private session. This does not
            // write battle outcomes, trainer flags, or the contact receipt.
            var lead = _session.Party.Active ?? throw new InvalidOperationException("Fixture needs a Pokémon.");
            var species = SpeciesCatalog.Get(SpeciesId.Grovyle);
            var pokemon = new PersistentPokemon(species.Id, 100, ExperienceTables.For(species.GrowthRate, 100),
                NatureId.Hardy, IndividualValues.Max, new(), (ushort)species.Abilities[0]);
            var prepared = PartyPokemon.Create(lead.Personality, pokemon, [new((int)MoveId.Pound, 35, 35)])
                with { OriginalTrainerId = lead.OriginalTrainerId, Origin005 = lead.Origin005, Pokerus = 0, Nickname = lead.Nickname };
            _session.Party.SetSlot(_session.Party.ActiveSlot, prepared);
            await PreparePokenavPosition(new(fixture.Map, fixture.X, fixture.Y));

            // Turn towards the source actor and accept the normal interaction.
            Inject(fixture.Facing.ToString());
            await WaitForge(() => _session.Snapshot.Facing == fixture.Facing || events.IsActive, "face " + name);
            Inject(null);
            if (!events.IsActive)
                await WaitForge(() => _session.SaveBlockedReason is null, "settle before " + name);
            bool started = events.IsActive;
            if (!started) TrainerProofKey(Key.Z);
            bool sawBattle = false, executedMove = false;
            bool previouslyDefeated = name == "CALVIN" && _session.WorldSnapshot.Flags.Contains("FLAG_NATIVE_BIT_1598");
            for (int frame = 0; frame < 9000; frame++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                var view = CurrentBattleSnapshot();
                executedMove |= events.TrainerBattles?.ActiveSession?.LastResolvedTurn?.Player is { Executed: true, Move: MoveId.Pound };
                if (view?.Phase is "Actions" or "Moves" && !sawBattle)
                {
                    sawBattle = true;
                    await CaptureForgeViewport("trainer-" + name.ToLowerInvariant() + "-battle");
                }
                started |= events.IsActive || view is not null;
                if (events.Snapshot.LastResult.StartsWith("EventFailed", StringComparison.Ordinal))
                    throw new InvalidOperationException(events.Snapshot.LastResult);
                if (started && _session.SaveBlockedReason is null)
                    break;
                if (frame % 6 != 0) continue;
                if (_battleVisual.WaitingForConfirmation) TrainerProofKey(Key.Z);
                else if (_session.CurrentEvolution is { WaitingForConfirmation: true }) TrainerProofKey(Key.Z);
                else if (!_battleVisual.Busy && (view?.Phase is "Actions" or "Moves" or "Message" or "Result" ||
                    events.CanConfirmDialogue))
                {
                    TrainerProofKey(Key.Z);
                }
            }
            if ((!previouslyDefeated && (!sawBattle || !executedMove || events.TrainerBattles?.Phase != TrainerCampaignPhase.Completed)) ||
                _session.SaveBlockedReason is not null)
                throw new InvalidOperationException($"{name}: the real trainer battle did not complete. " +
                    $"Battle seen: {sawBattle}; move executed: {executedMove}; phase: {events.TrainerBattles?.Phase}; {events.Snapshot.LastResult}.");
            // Older routes register on the first conversation after victory.
            if (!_session.WorldSnapshot.Flags.Contains(flag))
                await AcknowledgeDewfordInteriorInteraction("trainer-" + name.ToLowerInvariant() + "-register");
            if (!_session.WorldSnapshot.Flags.Contains(flag))
                throw new InvalidOperationException($"The defeated trainer {name} did not register.");
            await AcknowledgeDewfordInteriorInteraction("trainer-" + name.ToLowerInvariant() + "-repeat");
            await SaveForgeCampaignProof(overwrite: true);
        }
        if (!_session.WorldSnapshot.Flags.Contains(flag))
            throw new InvalidOperationException($"Continue omitted the contact {name}.");
        TrainerProofKey(Key.Enter);
        await ChoosePokenavEntry(menus, "POKéNAV");
        await ChoosePokenavEntry(menus, "MATCH CALL");
        if (menus.Snapshot.Entries.Count(entry => entry == name) != 1)
            throw new InvalidOperationException($"Contact {name} was missing or duplicated.");
        await ChoosePokenavEntry(menus, name);
        await ChoosePokenavEntry(menus, "CALL");
        await WaitForge(() => menus.Page == "MatchCallMessage", "make the individual Match Call");
        await CaptureForgeViewport("trainer-" + name.ToLowerInvariant() + "-call");
    }
}
