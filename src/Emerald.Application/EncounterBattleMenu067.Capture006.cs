using Emerald.Core;
using Emerald.Battle;

namespace Emerald.Application;

public sealed partial class EncounterBattleMenu067
{
    private CapturePresentation006? _capture006;
    private bool _captureCallbacksStarted006;
    private BattlePartyMenu005? _captureParty006;
    public PokemonNicknameEditor005? NicknameEditor006 { get; private set; }
    private string CaughtName006 => battle.CaughtPokemon006?.Nickname ??
        SpeciesCatalog.Get(_capture006!.Species).Name;

    private string CaptureOutcomeMessage006(ActiveCaptureResult result)
    {
        if (result.Success) return $"Gotcha! {CaughtName006} was caught!";
        return (result.CriticalRoll ? 3 : result.Checks) switch
        {
            0 => "Oh no! The Pokémon broke free!",
            1 => "Aww! It appeared to be caught!",
            2 => "Aargh! Almost had it!",
            _ => "Gah! It was so close, too!"
        };
    }

    private string? CaptureMessage006() => _phase switch
    {
        "CaptureDexNotice" => $"{CaughtName006}'s data has been added to the Pokédex!",
        "CaptureNameQuestion" => $"Would you like to give {CaughtName006} a nickname?",
        "CapturePlacement" => $"Add {CaughtName006} to your party?",
        _ => null
    };

    private void BeginCaptureCallbacks006()
    {
        if (_captureCallbacksStarted006) { _phase = "Result"; return; }
        _captureCallbacksStarted006 = true; _selection = 0;
        _phase = _capture006!.PreviouslyCaught ? "CaptureNameQuestion" : "CaptureDexNotice";
    }

    // This transient flow borrows the confirmed capture. It neither repeats the
    // catch calculation nor changes its flags/EXP. The pre-capture flag travels
    // with the result; looking up the now-mutated Pokédex would skip every page.
    private bool? HandleCapture006(CampaignBattleCommand command)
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
                    if (yes) { NicknameEditor006 = new(); _phase = "CaptureNaming"; }
                    else AfterCaptureNaming006();
                }
                else if (yes)
                {
                    _captureParty006 = new(battle.Party, false, ownerIdentity, playerName, avatar, sendToBox006: true);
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
            var decision = _captureParty006!.Handle(command);
            if (decision.Closed) Execute(EncounterActionKind.SendCapturedToPc);
            else if (decision.SwitchSlot is {} slot)
            {
                var party = _captureParty006;
                Execute(EncounterActionKind.SwapCapturedIntoParty, slot: slot);
                if (_results.LastOrDefault() is not { Accepted: true })
                { _phase = "CaptureParty"; party.RejectSwitch(_message); }
            }
            return true;
        }
        return null;
    }

    public bool SubmitCaptureNickname006(string owner, long revision)
    {
        if (owner != battle.Id || revision != _revision || battle.Revision != _battleRevision ||
            _phase != "CaptureNaming" || NicknameEditor006 is not { Complete: true } editor) return false;
        if (!battle.RenameCaptured006(owner, _battleRevision, editor.Result)) return false;
        _battleRevision = battle.Revision; NicknameEditor006 = null;
        AfterCaptureNaming006(); _revision++; return true;
    }

    private void AfterCaptureNaming006()
    {
        _selection = 0; _phase = battle.CapturePlacementPending ? "CapturePlacement" : "Result";
    }
}
