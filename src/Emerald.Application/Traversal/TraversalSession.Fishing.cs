using Emerald.World;

namespace Emerald.Application;

public enum FishingPhase { Casting, Waiting, Bite, NoBite, Escaped }

public sealed record FishingView(FishingPhase Phase, int ElapsedTicks, Facing Facing);

public sealed partial class TraversalSession
{
    private const int CastingTicks = 18;
    private const int WaitingTicks = 60;
    private const int BiteTicks = 30;
    private sealed record FishingCast(WorldEncounterTable Table, CampaignBattleTerrain Terrain, ushort Region);

    private FishingCast? _fishingCast;
    private FishingView? _fishing;

    public bool FishingOwnsInput => _fishing is not null;
    public FishingView? Fishing => _fishing;

    private void TickFishing()
    {
        if (_fishing is not { } fishing) return;
        _fishing = fishing with { ElapsedTicks = fishing.ElapsedTicks + 1 };
        switch (_fishing)
        {
            case { Phase: FishingPhase.Casting, ElapsedTicks: >= CastingTicks }:
                SetFishingPhase(FishingPhase.Waiting);
                break;
            case { Phase: FishingPhase.Waiting, ElapsedTicks: >= WaitingTicks }:
                var random = GameState.Random;
                bool bite = random.Next16() % 100 < _fishingCast!.Table.Rate;
                GameState.Random = random;
                SetFishingPhase(bite ? FishingPhase.Bite : FishingPhase.NoBite);
                break;
            case { Phase: FishingPhase.Bite, ElapsedTicks: >= BiteTicks }:
                SetFishingPhase(FishingPhase.Escaped);
                break;
        }
    }

    public bool SubmitFishingCommand(bool cancel)
    {
        if (_fishing is not { } fishing) return false;
        if (cancel || fishing.Phase is FishingPhase.NoBite or FishingPhase.Escaped)
            EndFishing();
        else if (fishing.Phase == FishingPhase.Bite)
        {
            var cast = _fishingCast!;
            EndFishing();
            StartFishingEncounter(cast);
        }
        else if (fishing.Phase == FishingPhase.Waiting)
            SetFishingPhase(FishingPhase.Escaped);
        return true;
    }

    private void SetFishingPhase(FishingPhase phase) => _fishing = _fishing! with { Phase = phase, ElapsedTicks = 0 };

    private void EndFishing()
    {
        _fishing = null;
        _fishingCast = null;
    }
}
