using Emerald.Core;

namespace Emerald.Application;

public enum KeyItemFieldPhase { BagOut, RestoringField, FieldIn }
public sealed record KeyItemFieldTransitionView(KeyItemFieldPhase Phase, int Tick, int BackgroundFade, int SpriteFade);

public sealed partial class CampaignMenuSession
{
    private SourceTextPlayback? _fieldNoticeText;

    private void FieldItemNotice(string text)
    {
        Notice(text,"Bag");
        _fieldNoticeText=new();
        _fieldNoticeText.Load(text);
    }

    private string VisibleNotice()
    {
        if(_fieldNoticeText is not {} playback || _page!="Notice")return _notice;
        // Original \l continues by scrolling the two-line bag message window.
        // Reuse the source text clock; never draw a third row over the frame.
        string[] lines=playback.Text[..playback.VisibleCharacters].Split('\n');
        return string.Join('\n',lines.Skip(Math.Max(0,lines.Length-2)));
    }

    internal Func<ItemId, EventCommandResult>? PrepareKeyItemUse { get; set; }
    internal Func<EventCommandResult>? FinishKeyItemUse { get; set; }
    private KeyItemFieldPhase? _keyItemPhase;
    private SourcePaletteFade? _keyItemFade;
    private int _keyItemTick;
    private KeyItemFieldTransitionView? KeyItemFieldTransition => _keyItemPhase is { } phase
        ? new(phase, _keyItemTick, _keyItemFade?.Background ?? 16, _keyItemFade?.Sprites ?? 16) : null;

    private void UseBagKeyItem()
    {
        var result = PrepareKeyItemUse?.Invoke(_item) ?? new(false, "FieldOwnerUnavailable");
        if (!result.Accepted)
        {
            if (result.Reason == "CannotUseHere") FieldItemNotice(SourceFieldItemText.DadsAdvice(playerName?.Invoke() ?? ""));
            else Notice("Field use unavailable: " + result.Reason, "Bag");
            return;
        }
        _keyItemPhase = KeyItemFieldPhase.BagOut;
        _keyItemTick = 0;
        _keyItemFade = new(0, 16);
        _keyItemFade.Tick();
        _revision++;
    }

    private bool TickKeyItemField()
    {
        if (_keyItemPhase is not { } phase) return false;
        _keyItemTick++;
        if (phase == KeyItemFieldPhase.RestoringField)
        {
            // The existing host retains the map resources. Rebind them under
            // black, then wait for the shared field fade before the callback.
            _keyItemPhase = KeyItemFieldPhase.FieldIn;
            _keyItemFade = new(16, 0, simultaneous: PokedexNaturalLight?.Invoke() == true);
            _keyItemFade.Tick();
        }
        else if (_keyItemFade!.Active) _keyItemFade.Tick();
        else if (phase == KeyItemFieldPhase.BagOut)
        {
            Set("KeyItemField002");
            _keyItemPhase = KeyItemFieldPhase.RestoringField;
            _keyItemFade = null;
        }
        else
        {
            _keyItemPhase = null;
            _keyItemFade = null;
            Close();
            _ = (FinishKeyItemUse ?? throw new InvalidOperationException("Missing prepared field callback."))();
        }
        _revision++;
        return true;
    }
}
