using Emerald.Core;
using System.Text.Json.Serialization;
namespace Emerald.Battle;

public sealed record EntryTarget(int Target,SecondaryStatResult Change,IReadOnlyList<StatReaction>? Reactions=null);
public sealed record TracedAbility(int Target,ushort Ability);
public sealed record EntryAbility(int Actor,ushort Ability,IReadOnlyList<EntryTarget> Targets)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public TracedAbility? Trace { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool RainStarted { get; init; }
}
public sealed record EntryPhase(IReadOnlyList<int> Entrants,IReadOnlyList<int> SpeedOrder,IReadOnlyList<int> RawSpeedOrder,IReadOnlyList<EntryAbility> Events,Sfc32State Before,Sfc32State After,IReadOnlyList<StatItemEvent>? Items=null,IReadOnlyList<EntryHazard>? Hazards=null);

public sealed partial class BattleState
{
    private readonly HashSet<int> _pendingEntries=[];
    public bool RequiresEntryEvents=>_pendingEntries.Count>0;
    /// <summary>Do not select an AI intent against pre-entry HP/stages. Legacy
    /// no-op entries remain harmless; effective entries need the controller boundary.</summary>
    public bool HasPendingEntryEffects=>RequiresEntryEvents&&(
        _pendingEntries.Any(id=>_participants[id].Hp>0&&(_participants[id].Pokemon.AbilityId==SourceEntryRules.IntimidateAbility
            ||_participants[id].Pokemon.AbilityId==Drizzle||_entryHazards[id&1].Count>0))
        ||_participants.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceEntryRules.TraceAbility)
        ||Enumerable.Range(0,_participants.Length).Any(id=>ActivatableHpItem(id) is not null)
        ||_participants.Any(p=>p.Hp>0&&p.HeldItem==ItemId.WhiteHerb));
    public EntryPhase? LastEntryPhase {get;private set;}
    private void PreflightEntry(IReadOnlyList<BattleParticipant> members,IEnumerable<int> entrants)
    {
        PreflightHpItems(members);
        PreflightAccuracyContext(members);
        PreflightHazardEntry(members,entrants);
        PreflightRain(members, entrants.Any(id => members[id].Hp > 0 && members[id].Pokemon.AbilityId == Drizzle));
        for (int actor = 0; actor < members.Count; actor++)
        {
            if (members[actor].Hp == 0 || members[actor].Pokemon.AbilityId != SourceEntryRules.TraceAbility)
                continue;
            if (members.Count != 2 || _entryHazards.Any(side => side.Count > 0) ||
                (members[actor ^ 1].Hp > 0 && !SourceEntryRules.SupportsTraceTarget(members[actor ^ 1].Pokemon.AbilityId)))
                throw new NotSupportedException("Trace requires a reviewed singles target and entry context; no entry committed.");
        }
        if(entrants.Any(id=>members[id].Hp>0&&members[id].Pokemon.AbilityId==SourceEntryRules.IntimidateAbility)
            &&members.Any(p=>p.Hp>0&&SourceEntryRules.HasUnsupportedReaction(p.Pokemon.AbilityId,p.HeldItem)))
            throw new NotSupportedException("Intimidate entry reaction/suppression context is not yet implemented; no entry state was committed.");
    }
    private void PreflightIncoming(params (int Actor,BattleParticipant Participant)[] incoming)
    {
        var proposed=(BattleParticipant[])_participants.Clone();foreach(var entry in incoming)proposed[entry.Actor]=entry.Participant;
        PreflightContactStatusContext(proposed);
        PreflightEntry(proposed,_pendingEntries.Concat(incoming.Select(e=>e.Actor)).Distinct());
    }
    public void ValidatePendingEntry()=>PreflightEntry(_participants,_pendingEntries);
    public EntryPhase? ResolveEntryEvents(ref Sfc32Random random)
    {
        if(Status!=BattleStatus.AwaitingAction)throw new InvalidOperationException("Entry events require an action-free boundary.");
        if(_pendingEntries.Count==0)return null;
        int[] entrants=_pendingEntries.Order().ToArray();PreflightEntry(_participants,entrants);
        // Source insertion sort is stable for equal effective speed and draws no RNG.
        int[] speed=Enumerable.Range(0,_participants.Length).OrderByDescending(BattlerSpeed).ToArray();
        // The source raw-speed routine has its own deterministic >= tie behavior.
        int[] raw=RawSpeedOrder();
        var before=random.Capture();var events=new List<EntryAbility>();var items=new List<StatItemEvent>();
        bool orbActivated=false;var hazards=new List<EntryHazard>();
        foreach(int actor in speed)
        {
            var entrant=_participants[actor];
            if (entrant.Hp > 0 && entrant.Pokemon.AbilityId == SourceEntryRules.TraceAbility)
            {
                int foe = actor ^ 1;
                var target = _participants[foe];
                ushort copied = target.Pokemon.AbilityId;
                if (target.Hp > 0 && copied is not (0 or SourceEntryRules.TraceAbility))
                {
                    entrant.SetBattleAbility(copied);
                    events.Add(new(actor, SourceEntryRules.TraceAbility, []) { Trace = new(foe, copied) });
                }
            }
            if(!_pendingEntries.Contains(actor)||_participants[actor].Hp==0)continue;
            hazards.AddRange(ApplyEntryHazards(actor,_participants[actor]));
            if(entrant.Hp==0)continue;
            if(entrant.Pokemon.AbilityId==Drizzle && TryStartRain())
                events.Add(new(actor, Drizzle, []) { RainStarted = true });
            if (entrant.Pokemon.AbilityId == SourceEntryRules.IntimidateAbility &&
                ApplyEntryIntimidate(actor, ref orbActivated, items) is { } intimidate)
                events.Add(intimidate);
        }
        ResolveHpItems(speed,"Entry");
        items.AddRange(RestoreWhiteHerbs(raw,"Entry"));
        _pendingEntries.Clear();LastEntryPhase=new(Array.AsReadOnly(entrants),Array.AsReadOnly(speed),Array.AsReadOnly(raw),events.AsReadOnly(),before,random.Capture(),items.Count>0?items.AsReadOnly():null,hazards.Count>0?hazards.AsReadOnly():null);
        Status=CurrentHpOutcome();return LastEntryPhase;
    }

    private EntryAbility? ApplyEntryIntimidate(int actor, ref bool orbActivated, List<StatItemEvent> items)
    {
        var targets = new List<EntryTarget>();
        for (int id = 0; id < _participants.Length; id++)
        {
            var target = _participants[id];
            if ((id & 1) == (actor & 1) || target.Hp == 0) continue;
            var change = SourceStatRules.Resolve(new(Stat.Attack, -1), target.Stages[Stat.Attack],
                target.Pokemon.AbilityId, target.HeldItem, false, intimidate: true);
            target.Stages[Stat.Attack] = change.After;
            var reactions = ResolveStatReaction(actor, id, change, intimidate: true);
            // A reaction's Adrenaline Orb precedes the outer stat loss.
            if (reactions is not null)
                foreach (var reaction in reactions)
                    if (reaction.Change.After != reaction.Change.Before)
                        TryAdrenalineOrb(actor, id, reaction.Ability, ref orbActivated, items);
            if (change.After != change.Before) TryAdrenalineOrb(actor, id, null, ref orbActivated, items);
            targets.Add(new(id, change, reactions));
        }
        return targets.Count == 0 ? null : new(actor, SourceEntryRules.IntimidateAbility, targets.AsReadOnly());
    }
}
