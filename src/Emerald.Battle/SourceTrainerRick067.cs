using Emerald.Core;
using System.Text.Json.Serialization;
namespace Emerald.Battle;

public sealed record TrainerPartyProjection(PartyState Party,Sfc32State LocalBefore,Sfc32State LocalAfter,string Scope)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]public string? SourceTrainerSymbol {get;init;}
}

/// <summary>Compatibility entry for the verified Rick profile; generation lives in the shared source projection.</summary>
public static class SourceTrainerRick067
{
    public static TrainerPartyProjection GenerateFromVerifiedLocalState(Sfc32State initial)
        =>SourceTrainerParties099.GenerateFromVerifiedLocalState("TRAINER_RICK",initial);
}
