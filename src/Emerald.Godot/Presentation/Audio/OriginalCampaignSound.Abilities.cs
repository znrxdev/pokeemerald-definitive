using Emerald.Application;

public partial class OriginalCampaignSound
{
    private string? _abilitySoundOwner;
    private readonly HashSet<long> _abilitySounds = [];
    internal Action<object>? AbilityCueObserved { get; set; }
    private void ObserveAbilityAudio(BattleVisualSample sample, int ticks, bool mono)
    {
        if (_abilitySoundOwner != sample.Snapshot?.ExecutionId)
        {
            _abilitySoundOwner = sample.Snapshot?.ExecutionId;
            _abilitySounds.Clear();
        }
        if (sample.AbilityPopups is not { } views) return;
        foreach (var view in views)
        {
            if (view.Tick > 3 || view.Tick + ticks <= 3 || !_abilitySounds.Add(view.Sequence)) continue;
            Play(SourceAbilityPopup.Sound);
            AbilityCueObserved?.Invoke(new { view.Sequence, view.Actor, Tick = 3,
                Identity = SourceAbilityPopup.Sound, SourcePan = 0, Mono = mono, Playing = _se1.Playing });
        }
    }
}
