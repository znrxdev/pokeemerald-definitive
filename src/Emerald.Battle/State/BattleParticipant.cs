using Emerald.Core;
namespace Emerald.Battle;

/// <summary>One active battler's owned state. Singles and doubles use these same
/// instances; selecting attacker/target never copies or resets their state.</summary>
internal sealed class BattleParticipant
{
    private static readonly IReadOnlyList<PokemonType> WaterType = Array.AsReadOnly(new[] { PokemonType.Water });
    private PartyPokemon _original;
    private ushort _battleAbility;
    private SpeciesData? _formData;
    public IReadOnlyList<PokemonType> Types => Volatile.Soaked ? WaterType : (_formData ?? OwnedPokemon.GetSpeciesFacts()).Types;
    public PersistentPokemon OwnedPokemon { get; set; }
    public PersistentPokemon Pokemon => _formData is { } form ? OwnedPokemon.ProjectBattleForm(form, _battleAbility)
        : _battleAbility == OwnedPokemon.AbilityId ? OwnedPokemon : OwnedPokemon with { AbilityId = _battleAbility };
    public SpeciesId BattleSpecies { get; private set; }
    public ushort Hp;
    public uint Personality => _original.Personality;
    public ItemId? HeldItem;
    public readonly List<MoveId> Moves;
    public readonly Dictionary<MoveId,byte> Pp;
    public readonly Dictionary<Stat,byte> Stages=Enum.GetValues<Stat>().ToDictionary(s=>s,_=>BattleStages.Default);
    public readonly Dictionary<AccuracyStat,byte> AccuracyStages=Enum.GetValues<AccuracyStat>().ToDictionary(s=>s,_=>BattleStages.Default);
    public readonly BattleStatusState Status=new();
    public readonly BattleVolatileState Volatile=new();
    public BattleParticipant(PartyPokemon member, BattleFormChange? form = null)
    {
        member.Validate();
        _original = member;
        OwnedPokemon = member.Pokemon;
        _formData = form?.FormData;
        BattleSpecies = form?.FormSpecies ?? member.Pokemon.Species;
        _battleAbility = form?.FormAbility ?? member.Pokemon.AbilityId;
        Hp=member.CurrentHp;HeldItem=member.HeldItem;
        Moves=member.Moves.Select(m=>(MoveId)m.MoveId).ToList();Pp=member.Moves.ToDictionary(m=>(MoveId)m.MoveId,m=>m.CurrentPp);
        if(Moves.Contains(MoveId.Struggle))throw new ArgumentException("Struggle is not a learned move.");
        Status.RestoreOnEntry(member.Status);
    }
    internal void UpdateOriginal(PartyPokemon member, BattleFormChange? form)
    {
        _original = member;
        OwnedPokemon = member.Pokemon;
        _formData = form?.FormData;
        BattleSpecies = form?.FormSpecies ?? member.Pokemon.Species;
        _battleAbility = form?.FormAbility ?? member.Pokemon.AbilityId;
    }

    internal void ActivateBattleForm(BattleFormChange form)
    {
        BattleSpecies = form.FormSpecies;
        _formData = form.FormData;
        _battleAbility = form.FormAbility;
    }

    internal BattleParticipant PreviewBattleForm(BattleFormChange form)
    {
        var candidate = (BattleParticipant)MemberwiseClone();
        candidate.ActivateBattleForm(form);
        return candidate;
    }

    internal void SetBattleAbility(ushort ability) => _battleAbility = ability;
    // Native cleareffectsonfaint writes status1=0 to the owned party after
    // move-end callbacks. Keep HP assignment separate from this boundary.
    public void ClearPrimaryStatusOnFaint(){if(Hp==0)Status.Clear();}
    public PartyPokemon Export()=>_original with{Pokemon=OwnedPokemon,CurrentHp=Hp,HeldItem=HeldItem,Status=Status.Persistent,
        Moves=Array.AsReadOnly(Moves.Select(m=>new MoveState((int)m,Pp[m],_original.Moves.Single(s=>s.MoveId==(int)m).MaxPp)).ToArray())};
}

public sealed record BattlerSnapshot(int Id,int Side,PartyPokemon Member,IReadOnlyDictionary<Stat,byte> Stages,IReadOnlyDictionary<AccuracyStat,byte> AccuracyStages)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SpeciesId? FormSpecies { get; init; }
}
public sealed record DoublesMoveChoice(int Actor,MoveId Move,int Target);
public sealed record DoublesAction(int Actor,int SelectedTarget,int ActualTarget,ActionResult Result,string Reason);
public sealed record DoublesResidual(int Actor,PrimaryStatusCondition Condition,ushort HpBefore,ushort HpAfter);
public sealed record DoublesSwitchEvent(int Actor,PartyPokemon Outgoing,PartyPokemon Incoming,EntryPhase? Entry);
public sealed record DoublesTurn(IReadOnlyList<DoublesAction> Actions,BattleStatus Status,IReadOnlyList<BattlerSnapshot> Participants,Sfc32State RandomState,int TieIndex,int? NextTieIndex,IReadOnlyList<DoublesResidual> Residuals,IReadOnlyList<DoublesSwitchEvent>? Switches=null,bool AwaitingResume=false)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int>? YawnSleepTargets { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<MoveRecovery>? AquaRingRecovery { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<BindingTurn>? BindingResiduals { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public RainEndTurn? RainEndTurn { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("EndTurnAbilities106")]
    public IReadOnlyList<EndTurnAbility>? EndTurnAbilities { get; init; }
}
