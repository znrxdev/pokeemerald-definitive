using Emerald.Core;

namespace Emerald.Application;

public sealed record SourceCryCue(string Owner, string Boundary, long Sequence, SpeciesId Species,
    string Resource, int SourcePan, byte SourceVolume = 120, string Mode = "CRY_MODE_NORMAL")
{
    public bool VolumeRendered => Mode is "CRY_MODE_WEAK" or "CRY_MODE_FAINT";
    public bool DucksBattleMusic => Boundary is "send-out" or "faint" or "ko-survivor";
}
public sealed record SourceCryAttempt(string Owner, string Boundary, long Sequence, SpeciesId? Species,
    string Status, SourceCryCue? Cue);

/// <summary>Ephemeral, non-blocking cry cues at existing presentation edges.
/// It never advances a script, owns no RNG and does not serialize audio handles.</summary>
public sealed class SourceCryBoundary
{
    private readonly HashSet<string> _sendOuts = new(StringComparer.Ordinal);
    private readonly HashSet<string> _faints = new(StringComparer.Ordinal);
    private readonly HashSet<string> _knockouts = new(StringComparer.Ordinal);
    private readonly HashSet<string> _registrations = new(StringComparer.Ordinal);
    private string? _starterOwner;
    private bool _starterConfirm;
    private long _starterSequence;
    public const int SendOutRevealTick = BattleEntranceTiming.SendOutCryTick;
    public static string? Resource(SpeciesId species) => species switch
    {
        SpeciesId.Treecko => "res://AudioCampaign001/treecko.wav",
        SpeciesId.Torchic => "res://AudioCampaign001/torchic.wav",
        SpeciesId.Mudkip => "res://AudioCampaign001/mudkip.wav",
        SpeciesId.Poochyena => "res://AudioCampaign001/poochyena.wav",
        SpeciesId.Zigzagoon => "res://AudioCampaign001/zigzagoon.wav",
        SpeciesId.Wurmple => "res://AudioCampaign001/wurmple.wav",
        _ => SourceBattleSpecies.Find(species)?.CryResource ??
            (PokedexCatalog.Original.TrySpecies(species, out var dex) &&
                (dex.IsCanonical || SourceBattleAppearance.SupportsSpecies(species))
                ? $"res://PokedexOriginal002/cries/{dex.NationalNumber}.wav" : null) ??
            (SourceBattleSpecies.ProjectOpponentArt.TryGetValue(species, out var art)
                ? $"res://PokedexOriginal002/cries/{art.NationalNumber}.wav" : null)
    };

    // Task_AskConfirmStarter calls PlayCry_Normal once when entering the
    // confirmation prompt, including a fresh confirmation after cancellation.
    public SourceCryAttempt? ObserveStarter(CampaignBattleSnapshot? view)
    {
        bool confirming = view?.Phase == "ConfirmStarter";
        bool entering = confirming && (!_starterConfirm || _starterOwner != view!.ExecutionId);
        _starterOwner = view?.ExecutionId; _starterConfirm = confirming;
        if (!entering) return null;
        long sequence = ++_starterSequence;
        SpeciesId? species = view!.PokemonSelection is { } picker
            ? (SpeciesId)picker.Candidate.Species
            : view.StarterSelection switch { 0 => SpeciesId.Treecko, 1 => SpeciesId.Torchic, 2 => SpeciesId.Mudkip, _ => null };
        return Create(view.ExecutionId, "starter-confirm", sequence, species, 0);
    }

    public SourceCryAttempt? ObserveSendOut(BattleVisualSample? sample)
    {
        if (sample?.Event is not { Kind: BattleVisualKind.SendOut or BattleVisualKind.WildEntrance } clip ||
            sample.Tick < (clip.NativeWild is not null?SourceWildEntrance.CryTick:
                clip.Kind == BattleVisualKind.WildEntrance ? BattleEntranceTiming.WildCryTickFor(clip.After) :
                clip.NativeSendOut is { } native ? native.CryTick-clip.NativeSendOutOffset :
                clip.WallySendOut is not null ? SourceWallyPresentation.SendOutCryTick : SendOutRevealTick)) return null;
        string key = clip.After.ExecutionId + ":" + clip.Id + ":" + clip.Actor;
        if (!_sendOuts.Add(key)) return null;
        if (clip.Actor is not (0 or 1)) return new(clip.After.ExecutionId, "send-out", clip.Id, null, "INVALID_ACTOR", null);
        bool player = clip.Actor == 0;
        SpeciesId? species = player ? clip.After.Player : clip.After.Opponent;
        ushort hp = player ? clip.After.PlayerHp : clip.After.OpponentHp;
        ushort maximum = player ? clip.After.PlayerMaxHp : clip.After.OpponentMaxHp;
        var status = player ? clip.After.PlayerStatus : clip.After.OpponentStatus;
        if (maximum == 0 || hp == 0 || hp > maximum)
            return new(clip.After.ExecutionId, "send-out", clip.Id, species, "INVALID_HP", null);
        // SpriteCB_WildMonAnimate calls the normal front cry. The HP/status
        // predicate belongs to Task_PlayCryWhenReleasedFromBall.
        if (clip.Kind == BattleVisualKind.SendOut &&
            (status != PrimaryStatusCondition.None || hp <= maximum / 2))
            return Create(clip.After.ExecutionId, "send-out", clip.Id, species, player ? -25 : 25, "CRY_MODE_WEAK");
        return Create(clip.After.ExecutionId, "send-out", clip.Id, species, player ? -25 : 25);
    }

    public const int FaintFallTick = 65; // playfaintcry, then 64 eligible pause callbacks.
    public const int FaintSoundTick = FaintFallTick + 1;

    public SourceCryAttempt? ObserveFaint(BattleVisualSample? sample)
    {
        if (sample?.Event is not { Kind: BattleVisualKind.Faint, Actor: 0 or 1 } clip ||
            !_faints.Add(clip.After.ExecutionId + ":" + clip.Id)) return null;
        bool player = clip.Actor == 0;
        bool wally = player && clip.After.CatchTutorial;
        return Create(clip.After.ExecutionId, "faint", clip.Id, player ? clip.After.Player : clip.After.Opponent,
            player && !wally ? -25 : 25, wally ? "CRY_MODE_NORMAL" : "CRY_MODE_FAINT");
    }

    public IReadOnlyList<SourceCryAttempt> ObserveKnockout(BattleVisualSample? sample)
    {
        if (sample?.Snapshot is not { } snapshot || sample.Knockout is null) return [];
        var attempts = new List<SourceCryAttempt>();
        foreach (var view in sample.Knockout)
        {
            for (int phase = 0; phase < 2; phase++)
            {
                if (view.Tick < FaintFallTick + phase) continue;
                long sequence = checked(view.Reaction.Sequence * 2 + phase);
                if (!_knockouts.Add(snapshot.ExecutionId + ":" + sequence)) continue;
                // LaunchKOAnimation passes CRY_PRIORITY_NORMAL (literal10)
                // as the pan argument of PlayCry_Normal in this revision.
                attempts.Add(Create(snapshot.ExecutionId, "ko-survivor", sequence, view.Reaction.Species, 10));
            }
        }
        return attempts;
    }

    public SourceCryAttempt? ObserveRegistration(BattleVisualSample? sample)
    {
        if(sample?.Event is not {DexTransition:{Entering:true} dex} clip||sample.Tick<dex.CryTick||
            !_registrations.Add(clip.After.ExecutionId+":"+clip.Id))return null;
        return Create(clip.After.ExecutionId,"caught-dex-registration",clip.Id,clip.After.CaptureDex,0);
    }

    private static SourceCryAttempt Create(string owner, string boundary, long sequence, SpeciesId? species, int pan,
        string mode = "CRY_MODE_NORMAL")
    {
        if (string.IsNullOrWhiteSpace(owner)) return new(owner, boundary, sequence, species, "INVALID_OWNER", null);
        if (species is { } opponent && SourceBattleSpecies.ProjectOpponentArt.ContainsKey(opponent))
            mode = "CRY_MODE_NORMAL";
        string? resource = species is { } id ? mode switch
        {
            "CRY_MODE_WEAK" when SourceBattleAppearance.SupportsSpecies(id) =>
                SourceEvolutionResources.CryResource(id, "Weak") ?? $"res://BattleCriesOriginal002/{(ushort)id}-weak.wav",
            "CRY_MODE_FAINT" when SourceBattleAppearance.SupportsSpecies(id) =>
                SourceEvolutionResources.CryResource(id, "Faint") ?? $"res://BattleCriesOriginal002/{(ushort)id}-faint.wav",
            "CRY_MODE_NORMAL" => Resource(id),
            _ => null
        } : null;
        if (resource is null || species is null)
            return new(owner, boundary, sequence, species, "SOURCE_PCM_UNAVAILABLE", null);
        return new(owner, boundary, sequence, species, mode == "CRY_MODE_NORMAL" ? "SOURCE_PCM_NORMAL_CRY_AVAILABLE" : "SOURCE_PCM_MODE_AVAILABLE",
            new(owner, boundary, sequence, species.Value, resource, pan, Mode: mode));
    }
}
