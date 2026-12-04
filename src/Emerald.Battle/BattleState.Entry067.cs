using Emerald.Core;
using System.Text.Json.Serialization;
namespace Emerald.Battle;

public sealed record EntryTarget067(int Target,SecondaryStatResult Change,IReadOnlyList<StatReaction067>? Reactions=null);
public sealed record TracedAbility067(int Target,ushort Ability);
public sealed record EntryAbility067(int Actor,ushort Ability,IReadOnlyList<EntryTarget067> Targets)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public TracedAbility067? Trace { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool RainStarted { get; init; }
}
public sealed record EntryPhase067(IReadOnlyList<int> Entrants,IReadOnlyList<int> SpeedOrder,IReadOnlyList<int> RawSpeedOrder,IReadOnlyList<EntryAbility067> Events,Sfc32State Before,Sfc32State After,IReadOnlyList<StatItemEvent067>? Items=null,IReadOnlyList<EntryHazard067>? Hazards=null);

public sealed partial class BattleState
{
    private readonly HashSet<int> _pendingEntries=[];
    public bool RequiresEntryEvents067=>_pendingEntries.Count>0;
    /// <summary>Do not select an AI intent against pre-entry HP/stages. Legacy
    /// no-op entries remain harmless; effective entries need the controller boundary.</summary>
    public bool HasPendingEntryEffects109=>RequiresEntryEvents067&&(
        _pendingEntries.Any(id=>_participants[id].Hp>0&&(_participants[id].Pokemon.AbilityId==SourceEntryRules067.IntimidateAbility
            ||_participants[id].Pokemon.AbilityId==Drizzle067||_entryHazards067[id&1].Count>0))
        ||_participants.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceEntryRules067.TraceAbility)
        ||Enumerable.Range(0,_participants.Length).Any(id=>ActivatableHpItem097(id) is not null)
        ||_participants.Any(p=>p.Hp>0&&p.HeldItem==ItemId.WhiteHerb));
    public EntryPhase067? LastEntryPhase067 {get;private set;}
    private void PreflightEntry067(IReadOnlyList<BattleParticipant067> members,IEnumerable<int> entrants)
    {
        PreflightHpItems097(members);
        PreflightAccuracyContext067(members);
        PreflightHazardEntry067(members,entrants);
        PreflightRain067(members, entrants.Any(id => members[id].Hp > 0 && members[id].Pokemon.AbilityId == Drizzle067));
        for (int actor = 0; actor < members.Count; actor++)
        {
            if (members[actor].Hp == 0 || members[actor].Pokemon.AbilityId != SourceEntryRules067.TraceAbility)
                continue;
            if (members.Count != 2 || _entryHazards067.Any(side => side.Count > 0) ||
                (members[actor ^ 1].Hp > 0 && !SourceEntryRules067.SupportsTraceTarget(members[actor ^ 1].Pokemon.AbilityId)))
                throw new NotSupportedException("Trace requires a reviewed singles target and entry context; no entry committed.");
        }
        if(entrants.Any(id=>members[id].Hp>0&&members[id].Pokemon.AbilityId==SourceEntryRules067.IntimidateAbility)
            &&members.Any(p=>p.Hp>0&&SourceEntryRules067.HasUnsupportedReaction(p.Pokemon.AbilityId,p.HeldItem)))
            throw new NotSupportedException("Intimidate entry reaction/suppression context is not yet implemented; no entry state was committed.");
    }
    private void PreflightIncoming067(params (int Actor,BattleParticipant067 Participant)[] incoming)
    {
        var proposed=(BattleParticipant067[])_participants.Clone();foreach(var entry in incoming)proposed[entry.Actor]=entry.Participant;
        PreflightContactStatusContext067(proposed);
        PreflightEntry067(proposed,_pendingEntries.Concat(incoming.Select(e=>e.Actor)).Distinct());
    }
    public void ValidatePendingEntry131()=>PreflightEntry067(_participants,_pendingEntries);
    public EntryPhase067? ResolveEntryEvents067(ref Sfc32Random random)
    {
        if(Status!=BattleStatus.AwaitingAction)throw new InvalidOperationException("Entry events require an action-free boundary.");
        if(_pendingEntries.Count==0)return null;
        int[] entrants=_pendingEntries.Order().ToArray();PreflightEntry067(_participants,entrants);
        // Source insertion sort is stable for equal effective speed and draws no RNG.
        int[] speed=Enumerable.Range(0,_participants.Length).OrderByDescending(BattlerSpeed).ToArray();
        // The source raw-speed routine has its own deterministic >= tie behavior.
        int[] raw=RawSpeedOrder067();
        var before=random.Capture();var events=new List<EntryAbility067>();var items=new List<StatItemEvent067>();
        bool orbActivated=false;var hazards=new List<EntryHazard067>();
        foreach(int actor in speed)
        {
            var entrant=_participants[actor];
            if (entrant.Hp > 0 && entrant.Pokemon.AbilityId == SourceEntryRules067.TraceAbility)
            {
                int foe = actor ^ 1;
                var target = _participants[foe];
                ushort copied = target.Pokemon.AbilityId;
                if (target.Hp > 0 && copied is not (0 or SourceEntryRules067.TraceAbility))
                {
                    entrant.SetBattleAbility(copied);
                    events.Add(new(actor, SourceEntryRules067.TraceAbility, []) { Trace = new(foe, copied) });
                }
            }
            if(!_pendingEntries.Contains(actor)||_participants[actor].Hp==0)continue;
            hazards.AddRange(ApplyEntryHazards067(actor,_participants[actor]));
            if(entrant.Hp==0)continue;
            if(entrant.Pokemon.AbilityId==Drizzle067 && TryStartRain067())
                events.Add(new(actor, Drizzle067, []) { RainStarted = true });
            if (entrant.Pokemon.AbilityId == SourceEntryRules067.IntimidateAbility &&
                ApplyEntryIntimidate067(actor, ref orbActivated, items) is { } intimidate)
                events.Add(intimidate);
        }
        ResolveHpItems097(speed,"Entry");
        items.AddRange(RestoreWhiteHerbs067(raw,"Entry"));
        _pendingEntries.Clear();LastEntryPhase067=new(Array.AsReadOnly(entrants),Array.AsReadOnly(speed),Array.AsReadOnly(raw),events.AsReadOnly(),before,random.Capture(),items.Count>0?items.AsReadOnly():null,hazards.Count>0?hazards.AsReadOnly():null);
        Status=CurrentHpOutcome();return LastEntryPhase067;
    }

    private EntryAbility067? ApplyEntryIntimidate067(int actor, ref bool orbActivated, List<StatItemEvent067> items)
    {
        var targets = new List<EntryTarget067>();
        for (int id = 0; id < _participants.Length; id++)
        {
            var target = _participants[id];
            if ((id & 1) == (actor & 1) || target.Hp == 0) continue;
            var change = SourceStatRules067.Resolve(new(Stat.Attack, -1), target.Stages[Stat.Attack],
                target.Pokemon.AbilityId, target.HeldItem, false, intimidate: true);
            target.Stages[Stat.Attack] = change.After;
            var reactions = ResolveStatReaction067(actor, id, change, intimidate: true);
            // A reaction's Adrenaline Orb precedes the outer stat loss.
            if (reactions is not null)
                foreach (var reaction in reactions)
                    if (reaction.Change.After != reaction.Change.Before)
                        TryAdrenalineOrb067(actor, id, reaction.Ability, ref orbActivated, items);
            if (change.After != change.Before) TryAdrenalineOrb067(actor, id, null, ref orbActivated, items);
            targets.Add(new(id, change, reactions));
        }
        return targets.Count == 0 ? null : new(actor, SourceEntryRules067.IntimidateAbility, targets.AsReadOnly());
    }
}
