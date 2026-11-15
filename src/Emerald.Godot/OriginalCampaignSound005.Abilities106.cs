using Emerald.Application;

public partial class OriginalCampaignSound005
{
    private string? _abilitySoundOwner106;
    private readonly HashSet<long> _abilitySounds106 = [];
    internal Action<object>? AbilityCueObserved106 { get; set; }
    private void ObserveAbilityAudio106(BattleVisualSample003 sample, int ticks, bool mono)
    {
        if (_abilitySoundOwner106 != sample.Snapshot?.ExecutionId)
        {
            _abilitySoundOwner106 = sample.Snapshot?.ExecutionId;
            _abilitySounds106.Clear();
        }
        if (sample.AbilityPopups106 is not { } views) return;
        foreach (var view in views)
        {
            if (view.Tick > 3 || view.Tick + ticks <= 3 || !_abilitySounds106.Add(view.Sequence)) continue;
            Play(SourceAbilityPopup106.Sound);
            AbilityCueObserved106?.Invoke(new { view.Sequence, view.Actor, Tick = 3,
                Identity = SourceAbilityPopup106.Sound, SourcePan = 0, Mono = mono, Playing = _se1.Playing });
        }
    }
}
