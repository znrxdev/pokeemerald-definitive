using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private async Task VerifySlakothBattle()
    {
        var position = _session.WorldSnapshot.Position;
        _session.AddDeveloperPokemon(new(SpeciesId.Slakoth, 17) { Moves = [MoveId.Yawn, MoveId.Headbutt] });
        int slot = _session.Party.Slots.ToList().FindIndex(member => member?.Pokemon.Species == SpeciesId.Slakoth);
        _session.SelectDeveloperLead(slot);
        uint threshold = ExperienceTables.For(GrowthRate.Slow, 18);
        _session.Party.UpdateSlot(slot, member => member with
        {
            Pokemon = member.Pokemon with { Experience = threshold - 1 }
        });

        await BeginDeveloperBattleFromPause("slakoth");
        AssertBattlerFrame(player: true, "slakoth-back.png");
        if (_session.WildMenu?.Phase == "Actions") TrainerProofKey(Key.Z);
        TrainerProofKey(Key.Z);
        if (LastResolvedBattleTurn()?.Player.YawnStarted != true)
            throw new InvalidOperationException("Yawn did not make the opponent drowsy.");
        await ConfirmSlakothTurn("YawnDrowsy");
        TrainerProofKey(Key.Z);
        TrainerProofKey(Key.Right);
        TrainerProofKey(Key.Z);
        if (LastResolvedBattleTurn() is not { Player.LoafedAround: true, YawnSleepTargets: [1] })
            throw new InvalidOperationException("The next turn should show Truant and resolve Yawn.");
        await ConfirmSlakothTurn("TruantLoafing", "YawnSleep");
        await PlayDeveloperBattleToField("slakoth-evolution", "Won", MoveId.Headbutt);
        if (_session.Party.Active?.Pokemon is not { Species: SpeciesId.Vigoroth, AbilityId: SourceTruantRules.VitalSpirit } ||
            _session.WorldSnapshot.Position != position)
            throw new InvalidOperationException("The evolution lost its species, ability or original field position.");

        _session.StartDeveloperEncounter(new DeveloperPokemonSetup(SpeciesId.Slakoth, 5) { Moves = [MoveId.Scratch, MoveId.Yawn] });
        await WaitDeveloperFrame(() => _battleVisual003.Sample.Event?.Kind == BattleVisualKind003.WildEntrance ||
            !_battleVisual003.Busy && _session.WildMenu?.Phase == "Actions", "see wild Slakoth", 1500);
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => !_battleVisual003.Busy && _session.WildMenu?.Phase is "Actions" or "Moves",
            "open commands against Slakoth", 1500);
        AssertBattlerFrame(player: true, "vigoroth-back.png");
        AssertBattlerFrame(player: false, "species/287.png");
        await CaptureDeveloperViewport("vigoroth-and-slakoth-battle");
        await PlayDeveloperBattleToField("slakoth-escape", "Escaped");
    }

    private async Task ConfirmSlakothTurn(params string[] expectedMessages)
    {
        var seen = new List<string>();
        for (int frame = 0; frame < 2400; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (_battleVisual003.WaitingForConfirmation)
            {
                if (_battleVisual003.Sample.Event?.MessageTag008 is { } message)
                {
                    seen.Add(message);
                    if (expectedMessages.Contains(message))
                        await CaptureDeveloperViewport($"slakoth-{message}");
                }
                TrainerProofKey(Key.Z);
            }
            else if (!_battleVisual003.Busy && _session.WildMenu?.Phase == "Message")
                TrainerProofKey(Key.Z);
            else if (!_battleVisual003.Busy && _session.WildMenu?.Phase == "Actions")
            {
                if (!expectedMessages.All(seen.Contains))
                    throw new InvalidOperationException("Missing Slakoth battle messages: " + string.Join(", ", seen));
                return;
            }
        }
        throw new InvalidOperationException("Slakoth did not return to the battle commands.");
    }

    private void AssertBattlerFrame(bool player, string resourceSuffix)
    {
        var frame = JsonSerializer.SerializeToElement(_trainerOverlay!.Geometry).EnumerateArray()
            .SingleOrDefault(entry => entry.TryGetProperty("player", out var side) && side.GetBoolean() == player &&
                entry.GetProperty("kind").GetString() is "battler" or "battler-sprite-unavailable");
        if (frame.ValueKind == JsonValueKind.Undefined || !frame.TryGetProperty("resource", out var resource) ||
            resource.GetString()?.Replace('\\', '/').EndsWith(resourceSuffix, StringComparison.Ordinal) != true)
            throw new InvalidOperationException($"The battle viewport did not load {resourceSuffix}.");
    }
}
