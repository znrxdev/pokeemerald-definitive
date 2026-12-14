using Emerald.Core;
using Emerald.World;
using Godot;
using MapPosition = Emerald.World.MapPosition;

public partial class TraversalHost
{
    private async Task ProveCourier(bool reload)
    {
        const string zigzagoon = "practice-zigzagoon";
        const string girl = "LOCALID_1";
        var events = _session.Events!;
        var party = _session.GameState.Party;
        var practice = new MapPosition("MAP_OLDALE_TOWN", 5, 11);
        int initialCount = party.Count;
        int expectedCount = reload ? initialCount : initialCount + 1;
        int NamedPartners() => party.Slots.Count(mon => mon is { Pokemon.Species: SpeciesId.Zigzagoon, Nickname: "Scout" });

        if (reload)
        {
            if (_session.WorldSnapshot.Position != practice || NamedPartners() != 1)
                throw new InvalidOperationException("The isolated save did not restore the gift or position.");
            await ForgeStep(Facing.Up);
        }
        Inject(nameof(Facing.Down));
        await WaitForge(() => events.IsActive, "activate courier practice");
        Inject(null);
        await AcknowledgeForgeDialogue("Ready for courier practice? Watch my partner take the lead.", "courier-opening", settle: false);
        await WaitForge(() => events.CameraPoint() is { X: > 8 and < 12 }, "pan across Oldale");
        await CaptureForgeViewport("courier-pan");
        await WaitForge(() => events.MovementPoses.Any(pose => pose.ObjectId == zigzagoon && pose.DurationTicks == 4) &&
            events.MovementPoses.Any(pose => pose.ObjectId == girl && pose.DurationTicks == 8), "stage and run the actors at their own speeds");
        if (_session.WorldSnapshot.Position != practice || events.CameraPoint() is not { X: >= 7 } ||
            !_npcs.TryGetValue($"{practice.Map}:{zigzagoon}", out var sprite) || !sprite.Visible ||
            !_campaignActorDefinitions.TryGetValue(sprite, out var art) || art.GraphicsId != "OBJ_EVENT_GFX_ZIGZAGOON_1")
            throw new InvalidOperationException("Camera tracking moved the player or the real Pokémon sprite was missing.");
        await CaptureForgeViewport("courier-chase");
        await WaitForge(() => events.Snapshot.Dialogue?.RawText == "Look at that pace! That is our fastest delivery yet.",
            "hold the camera after coordinated movement");
        if (events.CameraPoint() is not { X: 14, Y: 10 })
            throw new InvalidOperationException("The camera did not follow the Pokémon to the end of its path.");
        await AcknowledgeForgeDialogue("Look at that pace! That is our fastest delivery yet.", "courier-finish", settle: false);
        await WaitForge(() => events.CameraPoint() is null, "restore the player camera");

        if (reload)
            await AcknowledgeForgeDialogue("Keep practicing with your new partner. I will be here.", "courier-repeat");
        else
        {
            await AcknowledgeForgeDialogue("Would you like a Zigzagoon of your own?", "courier-offer", settle: false);
            await WaitForge(() => events.AuthoredChoice is not null, "show the gift options");
            TrainerProofKey(Key.Z);
            await AcknowledgeForgeDialogue("Zigzagoon joined your party!", "courier-gift", settle: false);
            await AcknowledgeForgeDialogue("Would you like to give it a nickname?", "courier-name-offer", settle: false);
            await WaitForge(() => events.AuthoredChoice is not null, "show the nickname options");
            TrainerProofKey(Key.Z);
            await WaitForge(() => events.Nickname is not null, "open the regular naming screen");
            await CaptureForgeViewport("courier-naming");
            foreach (char letter in "Scout")
                Input.ParseInputEvent(new InputEventKey
                {
                    Keycode = (Key)char.ToUpperInvariant(letter), Unicode = letter, Pressed = true
                });
            Input.FlushBufferedEvents();
            NicknamePhysicalKey005(Key.Enter);
            await AcknowledgeForgeDialogue("Take good care of your new partner.", "courier-named");
            await SaveForgeCampaignProof();
        }

        if (_session.WorldSnapshot.Position != practice || events.IsActive)
            throw new InvalidOperationException("Courier practice did not return control at the same field position.");
        if (party.Count != expectedCount || NamedPartners() != 1)
            throw new InvalidOperationException("Courier practice did not preserve exactly one gift named Scout.");
        if (_session.Actors.Any(actor => actor.LocalId == zigzagoon && !actor.IsInvisible))
            throw new InvalidOperationException("The field actor remained visible after the scene.");
        await ForgeStep(Facing.Left);
        await CaptureForgeViewport("courier-field");
        GD.Print($"FORGE_COURIER PASS reload={reload}");
        _sourceSounds005?.PrepareProcessShutdown005();
        GetTree().Quit();
    }
}
