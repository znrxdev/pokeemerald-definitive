using Emerald.Core;

namespace Emerald.Application;

public sealed record SourceCryCue001(string Owner, string Boundary, long Sequence, SpeciesId Species,
    string Resource, int SourcePan, byte SourceVolume = 120, string Mode = "CRY_MODE_NORMAL");
public sealed record SourceCryAttempt001(string Owner, string Boundary, long Sequence, SpeciesId? Species,
    string Status, SourceCryCue001? Cue);

/// <summary>Ephemeral, non-blocking cry cues at existing presentation edges.
/// It never advances a script, owns no RNG and does not serialize audio handles.</summary>
public sealed class SourceCryBoundary001
{
    private readonly HashSet<string> _sendOuts = new(StringComparer.Ordinal);
    private readonly HashSet<string> _registrations008 = new(StringComparer.Ordinal);
    private string? _starterOwner;
    private bool _starterConfirm;
    private long _starterSequence;
    public const int SendOutRevealTick001 = BattleEntranceTiming008.SendOutCryTick;
    public static string? Resource(SpeciesId species) => species switch
    {
        SpeciesId.Treecko => "res://AudioCampaign001/treecko.wav",
        SpeciesId.Torchic => "res://AudioCampaign001/torchic.wav",
        SpeciesId.Mudkip => "res://AudioCampaign001/mudkip.wav",
        SpeciesId.Poochyena => "res://AudioCampaign001/poochyena.wav",
        SpeciesId.Zigzagoon => "res://AudioCampaign001/zigzagoon.wav",
        SpeciesId.Wurmple => "res://AudioCampaign001/wurmple.wav",
        _ => SourceBattleSpecies002.Find(species)?.CryResource
    };

    // Task_AskConfirmStarter calls PlayCry_Normal once when entering the
    // confirmation prompt, including a fresh confirmation after cancellation.
    public SourceCryAttempt001? ObserveStarter(CampaignBattleSnapshot? view)
    {
        bool confirming = view?.Phase == "ConfirmStarter";
        bool entering = confirming && (!_starterConfirm || _starterOwner != view!.ExecutionId);
        _starterOwner = view?.ExecutionId; _starterConfirm = confirming;
        if (!entering) return null;
        long sequence = ++_starterSequence;
        SpeciesId? species = view!.StarterSelection switch { 0 => SpeciesId.Treecko, 1 => SpeciesId.Torchic, 2 => SpeciesId.Mudkip, _ => null };
        return Create(view.ExecutionId, "starter-confirm", sequence, species, 0);
    }

    public SourceCryAttempt001? ObserveSendOut(BattleVisualSample003? sample)
    {
        if (sample?.Event is not { Kind: BattleVisualKind003.SendOut or BattleVisualKind003.WildEntrance } clip ||
            sample.Tick < (clip.Kind == BattleVisualKind003.WildEntrance ? BattleEntranceTiming008.WildCryTickFor(clip.After) :
                clip.After.CatchTutorial002&&clip.Actor==0?SourceWallyPresentation002.SendOutCryTick:SendOutRevealTick001)) return null;
        string key = clip.After.ExecutionId + ":" + clip.Id + ":" + clip.Actor;
        if (!_sendOuts.Add(key)) return null;
        if (clip.Actor is not (0 or 1)) return new(clip.After.ExecutionId, "send-out", clip.Id, null, "INVALID_ACTOR", null);
        bool player = clip.Actor == 0;
        SpeciesId? species = player ? clip.After.Player : clip.After.Opponent;
        ushort hp = player ? clip.After.PlayerHp : clip.After.OpponentHp;
        ushort maximum = player ? clip.After.PlayerMaxHp : clip.After.OpponentMaxHp;
        var status = player ? clip.After.PlayerStatus : clip.After.OpponentStatus;
        // battle_gfx_sfx_util.c ShouldPlayNormalMonCry and effective
        // B_HPBAR_COLOR_THRESHOLD=GEN_LATEST. Never substitute a normal cry for
        // the unimplemented weak/KO modes.
        if (maximum == 0 || hp > maximum) return new(clip.After.ExecutionId, "send-out", clip.Id, species, "INVALID_HP", null);
        if (status != PrimaryStatusCondition.None || hp <= maximum * 50 / 100)
            return new(clip.After.ExecutionId, "send-out", clip.Id, species, "MODE_WEAK_UNSUPPORTED", null);
        return Create(clip.After.ExecutionId, "send-out", clip.Id, species, player ? -25 : 25);
    }

    public SourceCryAttempt001? ObserveRegistration008(BattleVisualSample003? sample)
    {
        if(sample?.Event is not {Dex008:{Entering:true} dex} clip||sample.Tick<dex.CryTick||
            !_registrations008.Add(clip.After.ExecutionId+":"+clip.Id))return null;
        return Create(clip.After.ExecutionId,"caught-dex-registration",clip.Id,clip.After.CaptureDex006,0);
    }

    private static SourceCryAttempt001 Create(string owner, string boundary, long sequence, SpeciesId? species, int pan)
    {
        if (string.IsNullOrWhiteSpace(owner)) return new(owner, boundary, sequence, species, "INVALID_OWNER", null);
        if (species is null || Resource(species.Value) is not { } resource)
            return new(owner, boundary, sequence, species, "SOURCE_PCM_UNAVAILABLE", null);
        return new(owner, boundary, sequence, species, "SOURCE_PCM_NORMAL_CRY_AVAILABLE",
            new(owner, boundary, sequence, species.Value, resource, pan));
    }
}
