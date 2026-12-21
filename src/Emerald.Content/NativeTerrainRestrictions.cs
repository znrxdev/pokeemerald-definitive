namespace Emerald.Content;

public enum NativeBikeKind { Mach, Acro }
public enum NativeCrossingMode { Walking, Running, Cycling }

/// <summary>Movement required to remain above a fragile floor without triggering its transfer.</summary>
public sealed record NativeFloorCrossing(NativeCrossingMode Mode, NativeBikeKind? Bike = null,
    int MinimumSpeed = 0, bool Continuous = true)
{
    public bool IsValid => Enum.IsDefined(Mode) &&
        (Mode == NativeCrossingMode.Cycling
            ? (Bike is null || Enum.IsDefined(Bike.Value)) && MinimumSpeed is >= 1 and <= 3 &&
                (Bike != NativeBikeKind.Acro || MinimumSpeed == 1)
            : Bike is null && MinimumSpeed == 0);
}
