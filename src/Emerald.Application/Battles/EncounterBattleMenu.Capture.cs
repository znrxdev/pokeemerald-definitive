using Emerald.Core;
using Emerald.Battle;

namespace Emerald.Application;

public sealed partial class EncounterBattleMenu
{
    private CapturePresentation? _capture;
    private bool _captureCallbacksStarted;
    private BattlePartyMenu? _captureParty;
    public PokemonNicknameEditor? CaptureNicknameEditor { get; private set; }
    private string CaughtName => battle.CaughtPokemon?.Nickname ??
        SpeciesCatalog.Get(_capture!.Species).Name;

    private string CaptureOutcomeMessage(ActiveCaptureResult result)
    {
        if (result.Success) return $"Gotcha! {CaughtName} was caught!";
        return (result.CriticalRoll ? 3 : result.Checks) switch
        {
            0 => "Oh no! The Pokémon broke free!",
            1 => "Aww! It appeared to be caught!",
            2 => "Aargh! Almost had it!",
            _ => "Gah! It was so close, too!"
        };
    }

    private string? CaptureMessage() => _phase switch
    {
        "CaptureDexNotice" => $"{CaughtName}'s data has been added to the Pokédex!",
        "CaptureNameQuestion" => $"Would you like to give {CaughtName} a nickname?",
        "CapturePlacement" => $"Add {CaughtName} to your party?",
        _ => null
    };

    private void BeginCaptureCallbacks()
    {
        if (_captureCallbacksStarted) { _phase = "Result"; return; }
        _captureCallbacksStarted = true; _selection = 0;
        _phase = _capture!.PreviouslyCaught ? "CaptureNameQuestion" : "CaptureDexNotice";
    }

    // This transient flow borrows the confirmed capture. It neither repeats the
    // catch calculation nor changes its flags/EXP. The pre-capture flag travels
    // with the result; looking up the now-mutated Pokédex would skip every page.
    private bool? HandleCapture(CampaignBattleCommand command)
    {
        if (_phase is "CaptureDexNotice" or "CaptureDex")
        {
            if (command != CampaignBattleCommand.Confirm &&
                !(_phase == "CaptureDex" && command == CampaignBattleCommand.Cancel)) return false;
            _phase = _phase == "CaptureDexNotice" ? "CaptureDex" : "CaptureNameQuestion";
            return true;
        }
        if (_phase is "CaptureNameQuestion" or "CapturePlacement")
        {
            if (command == CampaignBattleCommand.Up && _selection != 0) _selection = 0;
            else if (command == CampaignBattleCommand.Down && _selection != 1) _selection = 1;
            else if (command == CampaignBattleCommand.Cancel || command == CampaignBattleCommand.Confirm)
            {
                bool yes = command == CampaignBattleCommand.Confirm && _selection == 0;
                if (_phase == "CaptureNameQuestion")
                {
                    if (yes) { CaptureNicknameEditor = new(); _phase = "CaptureNaming"; }
                    else AfterCaptureNaming();
                }
                else if (yes)
                {
                    _captureParty = new(battle.Party, false, ownerIdentity, playerName, avatar, sendToBox: true);
                    _phase = "CaptureParty";
                }
                else Execute(EncounterActionKind.SendCapturedToPc);
            }
            else return false;
            return true;
        }
        if (_phase == "CaptureNaming") return false; // Existing naming editor owns input.
        if (_phase == "CaptureParty")
        {
            var decision = _captureParty!.Handle(command);
            if (decision.Closed) Execute(EncounterActionKind.SendCapturedToPc);
            else if (decision.SwitchSlot is {} slot)
            {
                var party = _captureParty;
                Execute(EncounterActionKind.SwapCapturedIntoParty, slot: slot);
                if (_results.LastOrDefault() is not { Accepted: true })
                { _phase = "CaptureParty"; party.RejectSwitch(_message); }
            }
            return true;
        }
        return null;
    }

    public bool SubmitCaptureNickname(string owner, long revision)
    {
        if (owner != battle.Id || revision != _revision || battle.Revision != _battleRevision ||
            _phase != "CaptureNaming" || CaptureNicknameEditor is not { Complete: true } editor) return false;
        if (!battle.RenameCaptured(owner, _battleRevision, editor.Result)) return false;
        _battleRevision = battle.Revision; CaptureNicknameEditor = null;
        AfterCaptureNaming(); _revision++; return true;
    }

    private void AfterCaptureNaming()
    {
        _selection = 0; _phase = battle.CapturePlacementPending ? "CapturePlacement" : "Result";
    }
}
