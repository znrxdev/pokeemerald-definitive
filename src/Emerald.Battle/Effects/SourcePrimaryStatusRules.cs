using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

/// <summary>Configured ordinary primary statuses. Target failure precedes accuracy;
/// status eligibility and Synchronize stay with the existing shared status owner.</summary>
public static class SourcePrimaryStatusRules
{
    private sealed record Row(ushort Id,string Name,byte Accuracy,byte Pp,string Type,string NonVolatileStatus,bool PowderMove,bool AlwaysHitsOnSameType);
    private sealed record Profile(int Schema,int Generation,ushort Overcoat,ushort SafetyGoggles,bool PowderGrassImmune,bool PowderOvercoatImmune,Row[] Moves);
    private static readonly Profile Data=Load();
    private static readonly IReadOnlyDictionary<MoveId,Row> Rows=Data.Moves.ToDictionary(r=>(MoveId)r.Id);
    private static Profile Load()
    {
        using var stream=BattleResources.Open("primary-status.json");
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||d.Overcoat!=142||d.SafetyGoggles!=(ushort)ItemId.SafetyGoggles||!d.PowderGrassImmune||!d.PowderOvercoatImmune
            ||!d.Moves.Select(r=>(MoveId)r.Id).Order().SequenceEqual(new[]{MoveId.PoisonPowder,MoveId.SleepPowder,MoveId.ThunderWave,MoveId.Toxic}.Order()))throw new InvalidDataException("Unreviewed primary status profile.");
        return d;
    }
    public static bool Contains(MoveId move) => Rows.ContainsKey(move) || SourceMoveSupplement.Find(move)?.Status is not null;
    public static MoveData Definition(MoveId move)
    {
        if (SourceMoveSupplement.Find(move) is { Status: not null } row)
            return SourceDirectMoveCatalog.Definition(row);
        var r=Rows[move];var status=r.NonVolatileStatus switch{"MOVE_EFFECT_POISON"=>PrimaryStatusCondition.Poison,"MOVE_EFFECT_TOXIC"=>PrimaryStatusCondition.ToxicPoison,"MOVE_EFFECT_PARALYSIS"=>PrimaryStatusCondition.Paralysis,"MOVE_EFFECT_SLEEP"=>PrimaryStatusCondition.Sleep,_=>throw new InvalidDataException("Unreviewed primary status argument.")};
        return new(move,r.Name,0,r.Accuracy,r.Pp,SourcePokemonData.ParseType(r.Type),MoveCategory.Status,status);
    }
    public static StatusApplicationFailure TargetFailure(MoveId move,PersistentPokemon target,ItemId? heldItem,IReadOnlyList<PokemonType>? types=null)
    {
        types??=SpeciesCatalog.Get(target.Species).Types;
        bool powder = Rows.GetValueOrDefault(move)?.PowderMove == true || SourceMoveSupplement.Flag(move, "powderMove");
        if(powder&&PowderFailure(target,heldItem,types) is var failure&&failure!=StatusApplicationFailure.None)return failure;
        return move==MoveId.ThunderWave&&types.Contains(PokemonType.Ground)?StatusApplicationFailure.TypeImmune:StatusApplicationFailure.None;
    }
    public static StatusApplicationFailure PowderFailure(PersistentPokemon target,ItemId? heldItem,IReadOnlyList<PokemonType>? types=null)
    {
        if(target.AbilityId==Data.Overcoat)return StatusApplicationFailure.AbilityImmune;
        if((types??SpeciesCatalog.Get(target.Species).Types).Contains(PokemonType.Grass))return StatusApplicationFailure.TypeImmune;
        return heldItem==ItemId.SafetyGoggles&&SourceEntryItemRules.Active(target.AbilityId)?StatusApplicationFailure.ItemImmune:StatusApplicationFailure.None;
    }
    public static bool AlwaysHits(MoveId move,PersistentPokemon user,IReadOnlyList<PokemonType>? types=null)=>
        Rows.TryGetValue(move, out var row) && row.AlwaysHitsOnSameType &&
            (types??SpeciesCatalog.Get(user.Species).Types).Contains(SourcePokemonData.ParseType(row.Type));
    internal static bool SupportedAbility(ushort ability,PrimaryStatusCondition condition)
        =>SourceEntryRules.SupportsOrdinarySwitchAbility(ability)||SourceSecondaryRules.StatusImmune(condition,ability)
            ||ability==SourceContactRules.EffectSpore||ability is 43 or 53 or 65 or 66 or 67 or 101 or 103 or 142;
}

public sealed record PrimaryStatusTarget(int Target, AccuracyResult? Accuracy, StatusApplicationResult? Effect,
    bool Protected = false, bool AvoidedAirborne = false);

public sealed partial class BattleState
{
    private static bool IsGroupStatusMove(MoveId move) =>
        SourcePrimaryStatusRules.Contains(move) && BattleSourceRules.Target(move) == "TARGET_BOTH";

    private ActionResult ExecuteGroupStatusAction(MoveData move, ref Sfc32Random random)
    {
        int actor = _attackerIndex;
        var user = _participants[actor];
        var condition = move.Effect!.Value;
        var outcomes = new List<PrimaryStatusTarget>();
        var blockedByAbilities = new List<TargetAbilityBlock>();
        for (int id = (actor & 1) ^ 1; id < _participants.Length; id += 2)
        {
            var recipient = _participants[id];
            if (recipient.Hp == 0) continue;
            if (AvoidsAirborne(move.Id, actor, id))
            {
                outcomes.Add(new(id, null, null, AvoidedAirborne: true));
                continue;
            }
            if (IsProtectedTarget(move.Id, actor, id))
            {
                outcomes.Add(new(id, null, null, Protected: true));
                continue;
            }
            if (ResolveTargetAbility(actor, id, move) is { } ability)
            {
                blockedByAbilities.Add(ability);
                continue;
            }
            var failure = SourcePrimaryStatusRules.TargetFailure(move.Id, recipient.Pokemon, recipient.HeldItem, recipient.Types);
            if (failure != StatusApplicationFailure.None)
            {
                outcomes.Add(new(id, null, new(false, condition, failure, 0)));
                continue;
            }
            var accuracy = RollAccuracy(move, actor, id, ref random,
                SourcePrimaryStatusRules.AlwaysHits(move.Id, user.Pokemon, user.Types));
            var applied = accuracy.Hit ? ApplyNonvolatileStatus(actor, id, condition, ref random, "Primary") : (StatusApplicationResult?)null;
            outcomes.Add(new(id, accuracy, applied));
        }

        LastMessage = outcomes.Any(outcome => outcome.Effect is { Applied: true })
            ? $"{move.Name} took effect" : $"{move.Name} failed";
        return new(true, outcomes.Any(outcome => outcome.Accuracy is { Hit: true }), move.Id, null, null,
            BlockedByProtection: outcomes.Count > 0 && blockedByAbilities.Count == 0 && outcomes.All(outcome => outcome.Protected),
            TargetAbilities: blockedByAbilities.Count > 0 ? blockedByAbilities.AsReadOnly() : null)
        {
            PrimaryStatusTargets = outcomes.AsReadOnly()
        };
    }

    private void PreflightPrimaryStatus(MoveId move)
    {
        if(!SourcePrimaryStatusRules.Contains(move))return;
        var condition=MoveCatalog.Get(move).Effect!.Value;
        // Selected targets can change after a switch, KO or redirection. Reject
        // unreviewed ability/field callbacks before committing any part of a turn.
        if(_participants.Any(p=>p.Hp>0&&!SourcePrimaryStatusRules.SupportedAbility(p.Pokemon.AbilityId,condition))
            ||_doublesReserves.SelectMany(p=>p).Any(p=>!p.IsFainted&&!SourcePrimaryStatusRules.SupportedAbility(p.Pokemon.AbilityId,condition)))
            throw new NotSupportedException("Primary status ability/field context requires source review; no turn committed.");
    }
}
