#if DEBUG
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private bool _megaPlaytestStarted;

    private async void DriveMegaPlaytest()
    {
        if (_megaPlaytestStarted || _developerFieldProof != "mega") return;
        _megaPlaytestStarted = true;
        try
        {
            if (_developerScenario?.Id != DeveloperScenarioId.General || _evidence is null ||
                !Path.GetFileName(_saveDirectory).Equals("developer", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The Mega playtest requires the private general scenario.");
            var rule = _battleForms?.Rules.SingleOrDefault() ?? throw new InvalidOperationException("The temporary battle-form art pack was not loaded.");
            await WaitDeveloperFrame(() => _session.SaveBlockedReason is null, "Mega scenario ready");
            OpenDeveloperTool(DeveloperText.Battle, DeveloperText.PrepareMega);
            TrainerProofKey(Key.Z);
            if (_session.Party.Active is not { } lead || lead.Pokemon.Species != rule.BaseSpecies ||
                lead.HeldItem != rule.RequiredItem || _session.GameState.Inventory.Count(ItemId.MegaRing) == 0)
                throw new InvalidOperationException("F10 did not prepare the equipped lead and Mega Ring.");
            CloseDeveloperField();
            OpenDeveloperTool(DeveloperText.Battle, DeveloperText.StartBattle);
            TrainerProofKey(Key.Z);
            await WaitDeveloperFrame(() => !_battleVisual003.Busy && _session.WildMenu?.Snapshot.Phase == "Actions", "open Mega battle", 1500);

            TrainerProofKey(Key.Z);
            TrainerProofKey(Key.Shift);
            if (_session.WildMenu?.Snapshot is not { Phase: "Moves", MegaAvailable: true, MegaSelected: true })
                throw new InvalidOperationException("SELECT did not arm Mega Evolution in the move menu.");
            await CaptureDeveloperViewport("mega-selected");
            TrainerProofKey(Key.Z);
            await WaitDeveloperFrame(() => _battleVisual003.Sample is { Event.MessageTag008: "MegaEvolution" } sample &&
                sample.Snapshot?.Player == rule.FormSpecies, "show transformed battler");
            await CaptureDeveloperViewport("mega-transformed");
            if (LastResolvedBattleTurn()?.PlayerFormChange?.FormSpecies != rule.FormSpecies || _session.Party.Active?.Pokemon.Species != rule.BaseSpecies)
                throw new InvalidOperationException("The move turn did not preserve the battle-only form boundary.");

            await WaitDeveloperFrame(() => !_battleVisual003.Busy, "finish transformed turn", 1500);
            for (int confirmation = 0; confirmation < 2 && _session.WildMenu?.Snapshot.Phase is "Message" or "Result"; confirmation++)
                TrainerProofKey(Key.Z);
            if (_session.WildMenu?.Snapshot.Phase == "Actions")
            {
                TrainerProofKey(Key.Down);
                TrainerProofKey(Key.Right);
                TrainerProofKey(Key.Z);
            }
            await WaitDeveloperFrame(() => _session.SaveBlockedReason is null && !_battleVisual003.Busy, "return from Mega battle", 1500);
            if (_session.Party.Active is not { } returned || returned.Personality != lead.Personality ||
                returned.Pokemon.Species != rule.BaseSpecies || returned.Pokemon.AbilityId != lead.Pokemon.AbilityId ||
                returned.HeldItem != lead.HeldItem)
                throw new InvalidOperationException("The persistent member did not return as its original form.");
            GD.Print("MEGA_BATTLE PASS");
            GetTree().Quit();
        }
        catch (Exception error) { Fail(error); }
    }
}
#endif
