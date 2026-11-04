using Emerald.Core;

namespace Emerald.Application;

public sealed record CampaignAcquisitionCheckpoint006(PokedexCheckpoint105? Pokedex, ushort GcnLinkFlags);

/// <summary>Application owns acquisition history; null Pokédex means unknown legacy
/// history, never an invented empty count. The source link special has a separate owner.</summary>
public sealed class CampaignAcquisitionState006
{
    public const ushort EmeraldUnlockedLinkFlags = 0x803F;
    public PokedexState? Pokedex { get; }
    public ushort GcnLinkFlags { get; private set; }

    private CampaignAcquisitionState006(PokedexState? pokedex, ushort flags)
    { Pokedex = pokedex; GcnLinkFlags = flags; }

    internal static CampaignAcquisitionState006 Fresh() => new(new(), 0);
    internal static CampaignAcquisitionState006 LegacyAtPokedexGift() => new(null, EmeraldUnlockedLinkFlags);

    internal void ReceiveSourcePokedex()
    {
        Pokedex?.Grant();
        GcnLinkFlags |= EmeraldUnlockedLinkFlags;
    }

    public CampaignAcquisitionCheckpoint006 Capture() => new(Pokedex?.CaptureCheckpoint105(), GcnLinkFlags);

    internal static CampaignAcquisitionState006 FromCheckpoint(CampaignAcquisitionCheckpoint006 value, bool worldObtained)
    {
        if (value is null || value.GcnLinkFlags is not (0 or EmeraldUnlockedLinkFlags) ||
            value.Pokedex is null && value.GcnLinkFlags != EmeraldUnlockedLinkFlags ||
            value.Pokedex is { } dex && dex.Obtained != worldObtained ||
            (value.GcnLinkFlags == EmeraldUnlockedLinkFlags) != worldObtained)
            throw new InvalidDataException("Inconsistent campaign acquisition / source Pokédex ownership.");
        return new(value.Pokedex is null ? null : PokedexState.FromCheckpoint105(value.Pokedex), value.GcnLinkFlags);
    }

    internal void RestoreInPlace(CampaignAcquisitionCheckpoint006 value)
    {
        if ((value.Pokedex is null) != (Pokedex is null))
            throw new InvalidOperationException("Acquisition history ownership changed during Battle.");
        if (value.Pokedex is { } dex) Pokedex!.Restore(dex.Obtained, dex.Seen, dex.Caught);
        GcnLinkFlags = value.GcnLinkFlags;
    }
}
