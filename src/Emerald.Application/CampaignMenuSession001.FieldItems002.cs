using Emerald.Core;

namespace Emerald.Application;

public enum KeyItemFieldPhase002 { BagOut, RestoringField, FieldIn }
public sealed record KeyItemFieldTransitionView002(KeyItemFieldPhase002 Phase, int Tick, int BackgroundFade, int SpriteFade);

public sealed partial class CampaignMenuSession001
{
    private SourceTextPlayback? _fieldNoticeText002;

    private void FieldItemNotice002(string text)
    {
        Notice(text,"Bag");
        _fieldNoticeText002=new();
        _fieldNoticeText002.Load(text);
    }

    private string VisibleNotice002()
    {
        if(_fieldNoticeText002 is not {} playback || _page!="Notice")return _notice;
        // Original \l continues by scrolling the two-line bag message window.
        // Reuse the source text clock; never draw a third row over the frame.
        string[] lines=playback.Text[..playback.VisibleCharacters].Split('\n');
        return string.Join('\n',lines.Skip(Math.Max(0,lines.Length-2)));
    }

    internal Func<ItemId, EventCommandResult>? PrepareKeyItemUse002 { get; set; }
    internal Func<EventCommandResult>? FinishKeyItemUse002 { get; set; }
    private KeyItemFieldPhase002? _keyItemPhase002;
    private SourcePaletteFade005? _keyItemFade002;
    private int _keyItemTick002;
    private KeyItemFieldTransitionView002? KeyItemFieldTransition002 => _keyItemPhase002 is { } phase
        ? new(phase, _keyItemTick002, _keyItemFade002?.Background ?? 16, _keyItemFade002?.Sprites ?? 16) : null;

    private void UseBagKeyItem002()
    {
        var result = PrepareKeyItemUse002?.Invoke(_item) ?? new(false, "FieldOwnerUnavailable");
        if (!result.Accepted)
        {
            if (result.Reason == "CannotUseHere") FieldItemNotice002(SourceFieldItemText002.DadsAdvice(playerName?.Invoke() ?? ""));
            else Notice("Field use unavailable: " + result.Reason, "Bag");
            return;
        }
        _keyItemPhase002 = KeyItemFieldPhase002.BagOut;
        _keyItemTick002 = 0;
        _keyItemFade002 = new(0, 16);
        _keyItemFade002.Tick();
        _revision++;
    }

    private bool TickKeyItemField002()
    {
        if (_keyItemPhase002 is not { } phase) return false;
        _keyItemTick002++;
        if (phase == KeyItemFieldPhase002.RestoringField)
        {
            // The existing host retains the map resources. Rebind them under
            // black, then wait for the shared field fade before the callback.
            _keyItemPhase002 = KeyItemFieldPhase002.FieldIn;
            _keyItemFade002 = new(16, 0, simultaneous: PokedexNaturalLight002?.Invoke() == true);
            _keyItemFade002.Tick();
        }
        else if (_keyItemFade002!.Active) _keyItemFade002.Tick();
        else if (phase == KeyItemFieldPhase002.BagOut)
        {
            Set("KeyItemField002");
            _keyItemPhase002 = KeyItemFieldPhase002.RestoringField;
            _keyItemFade002 = null;
        }
        else
        {
            _keyItemPhase002 = null;
            _keyItemFade002 = null;
            Close();
            _ = (FinishKeyItemUse002 ?? throw new InvalidOperationException("Missing prepared field callback."))();
        }
        _revision++;
        return true;
    }
}
