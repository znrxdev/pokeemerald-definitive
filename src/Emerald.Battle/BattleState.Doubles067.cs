using Emerald.Core;
namespace Emerald.Battle;

public sealed partial class BattleState
{
    /// <summary>Ordinary four-active profile, source positions0/2 player,1/3 opponent.
    /// Shares the same owned participants and Execute as singles. Ordinary spread
    /// damage, additional effects and forced replacement reservations are supported.</summary>
    public BattleState(IReadOnlyList<PartyPokemon> participants,BattleCriticalOptions? criticalOptions=null,IReadOnlyList<PartyPokemon>? playerReserves=null,IReadOnlyList<PartyPokemon>? opponentReserves=null)
    {
        if(participants.Count!=4||participants.Any(p=>p.IsFainted)||participants.Select(p=>p.Personality).Distinct().Count()!=4)
            throw new ArgumentException("Four distinct usable active participants are required.",nameof(participants));
        _criticalOptions=criticalOptions??new();_levelUpLearnset=null;DeferVictoryRewards=true;
        _participants=participants.Select(p=>new BattleParticipant067(p)).ToArray();
        foreach(var member in _participants)
            foreach(var move in member.Moves)ValidateDoublesMove(move);
        InitializeDoublesReserves(playerReserves??[],opponentReserves??[]);
        _pendingEntries.UnionWith(Enumerable.Range(0,4));
    }
    private void RequireSingles()
    {
        if(IsDoubleBattle)throw new InvalidOperationException("Use the doubles participant/turn owner on a four-active battle.");
    }
    private void RequireDoubles()
    {
        if(!IsDoubleBattle)throw new InvalidOperationException("Four-active battle required.");
    }
    private void CheckBattler(int id)
    {
        if(id<0||id>=_participants.Length)throw new ArgumentOutOfRangeException(nameof(id));
    }
    public IReadOnlyList<BattlerSnapshot067> ParticipantSnapshots()=>Array.AsReadOnly(_participants.Select((p,id)=>new BattlerSnapshot067(id,id&1,p.Export(),
        new System.Collections.ObjectModel.ReadOnlyDictionary<Stat,byte>(new Dictionary<Stat,byte>(p.Stages)),
        new System.Collections.ObjectModel.ReadOnlyDictionary<AccuracyStat,byte>(new Dictionary<AccuracyStat,byte>(p.AccuracyStages)))
        { FormSpecies = p.BattleSpecies == p.OwnedPokemon.Species ? null : p.BattleSpecies }).ToArray());
    public IReadOnlyList<MoveId> LegalDoublesMoves(int actor)
    {
        RequireDoubles();CheckBattler(actor);if(_participants[actor].Hp==0)return [];
        int previous=_attackerIndex;_attackerIndex=actor;
        try{return RequiresStruggle(true)?[MoveId.Struggle]:Array.AsReadOnly(Acting.Moves.Where(m=>CanSelectMove(m,true)).ToArray());}
        finally{_attackerIndex=previous;}
    }
    public IReadOnlyList<int> LegalDoublesTargets(int actor,MoveId move)
    {
        RequireDoubles();CheckBattler(actor);ValidateDoublesMove(move);
        if(_participants[actor].Hp==0)return [];
        if(IsEntryHazardMove067(move))return [Enumerable.Range(0,4).First(id=>(id&1)!=(actor&1)&&_participants[id].Hp>0)];
        if(IsGroupStatMove(move)||IsGroupStatusMove(move)||IsSpreadDamageMove(move))return BattleSourceRules.Target(move)=="TARGET_USER_AND_ALLY"?[actor]:[Enumerable.Range(0,4).First(id=>(id&1)!=(actor&1)&&_participants[id].Hp>0)];
        if(BattleSourceRules.Target(move)=="TARGET_USER"||move is MoveId.RainDance or MoveId.Haze||_participants[actor].Volatile.RechargeMove is not null)return [actor];
        if(BattleSourceRules.Target(move)=="TARGET_ALLY")return [actor^2];
        return Array.AsReadOnly(Enumerable.Range(0,4).Where(id=>id!=actor&&_participants[id].Hp>0).ToArray());
    }
    private static void ValidateDoublesMove(MoveId move)
    {
        if (move == MoveId.HelpingHand)
            throw new NotSupportedException("Helping Hand in doubles requires the partner target and base-power effect.");
        if (move == MoveId.Bounce)
            throw new NotSupportedException("Bounce target retention and automatic four-active choices require a separate reviewed continuation.");
        if(!HasPrimaryHandler(move))throw new NotSupportedException("Primary move not implemented: "+move);
        _=SourceContactRules067.MoveFlags(move);
        string target=BattleSourceRules.Target(move);
        if(!IsEntryHazardMove067(move)&&move is not(MoveId.RainDance or MoveId.Haze)&&target is not("TARGET_SELECTED" or "TARGET_USER" or "TARGET_ALLY")&&!IsGroupStatMove(move)&&!IsGroupStatusMove(move)&&!IsSpreadDamageMove(move))throw new NotSupportedException("Four-active profile does not yet execute target group: "+target);
        if(move is not (MoveId.Struggle or MoveId.RainDance or MoveId.Bide)&&!SourceDirectMoveCatalog067.Rows.Any(r=>r.Id==(ushort)move)
            &&move is not(MoveId.Taunt or MoveId.Disable or MoveId.Torment)&&!IsEntryHazardMove067(move)&&!SourcePrimaryStatusRules067.Contains(move)&&!IsPrimaryConfusion(move)&&move is not(MoveId.Confusion or MoveId.FocusEnergy))
            throw new NotSupportedException("Move requires a separate four-active source review: "+move);
    }
    private BattleStatus DoublesHpOutcome()
    {
        bool player=_participants.Where((_,id)=>(id&1)==0).Any(p=>p.Hp>0)||_doublesReserves[0].Any(p=>!p.IsFainted);
        bool opponent=_participants.Where((_,id)=>(id&1)==1).Any(p=>p.Hp>0)||_doublesReserves[1].Any(p=>!p.IsFainted);
        return player&&opponent?BattleStatus.AwaitingAction:player?BattleStatus.Won:opponent?BattleStatus.Lost:BattleStatus.Draw;
    }
    private ushort BattlerSpeed(int id)
    {
        var participant = _participants[id];
        ushort ability = participant.Pokemon.AbilityId;
        return ActionOrderResolver.EffectiveSpeed(participant.Pokemon.CalculateStats().Speed,
            participant.Stages[Stat.Speed], participant.Status.Condition, ability,
            weatherDoublesSpeed: ability == SwiftSwim067 && RainAffectsBattle067);
    }
    private int ComparePending(DoublesMoveChoice067 a,DoublesMoveChoice067 b,int tieIndex)
    {
        return ActionOrderResolver.Compare(BattleSourceRules.Priority(a.Move),BattleSourceRules.Priority(b.Move),BattlerSpeed(a.Actor),BattlerSpeed(b.Actor),
            BattleSourceRules.TieRank(tieIndex,a.Actor),BattleSourceRules.TieRank(tieIndex,b.Actor),firstQuick:LastOrderPreparation[a.Actor].Quick,secondQuick:LastOrderPreparation[b.Actor].Quick);
    }
    public DoublesTurn067 ResolveDoublesTurn(IReadOnlyList<DoublesMoveChoice067> choices,ref Sfc32Random random,IReadOnlyList<DoublesReplacementChoice067>? switches=null)
    {
        RequireDoubles();if(Status!=BattleStatus.AwaitingAction)throw new InvalidOperationException("Battle is not awaiting choices.");
        if(RequiresDoublesReplacements)throw new InvalidOperationException("Commit all forced replacements before the next turn.");
        if(HasSuspendedDoublesTurn067)throw new InvalidOperationException("Resume the committed turn before choosing another.");
        switches??=[];
        int[] alive=Enumerable.Range(0,4).Where(id=>_participants[id].Hp>0).ToArray();
        if(choices.Count+switches.Count!=alive.Length||!choices.Select(c=>c.Actor).Concat(switches.Select(c=>c.Actor)).Order().SequenceEqual(alive))
            throw new ArgumentException("Exactly one move choice per living participant is required.",nameof(choices));
        // Validate the complete committed turn before RNG or any Pokémon mutation.
        PreflightHpItems097(_participants);
        foreach(var choice in choices)
        {
            PreflightHazardMove067(choice.Actor,choice.Move);
            PreflightContact067(choice.Move);
            PreflightPrimaryStatus067(choice.Move);
            PreflightRecovery067(choice.Actor,choice.Move);
            PreflightFixedStrikes067(choice.Actor,choice.Move);
            PreflightNonlethal067(choice.Actor,choice.Move);
            PreflightRecoil067(choice.Actor,choice.Move);
            if (choice.Move != MoveId.Bide) PreflightPower067(choice.Actor,choice.Move);
            ValidateHpDrainTurn(choice.Actor,choice.Move);
            PreflightConditionalPower067(choice.Actor,choice.Move);
            PreflightWeightPower067(choice.Actor,choice.Move);
            PreflightProtection067(choice.Move);
            if(!LegalDoublesMoves(choice.Actor).Contains(choice.Move))throw new InvalidOperationException("Move is unavailable to the selected participant.");
            if(!LegalDoublesTargets(choice.Actor,choice.Move).Contains(choice.Target))throw new InvalidOperationException("Selected target is unavailable.");
        }
        var incoming=PrepareDoublesSwitches067(switches);
        PreflightDoublesSemanticTurn067(choices,incoming);
        foreach (var choice in choices.Where(choice => choice.Move == MoveId.Pursuit))
        foreach (var change in incoming.Where(change => (change.Actor & 1) != (choice.Actor & 1)))
            PreflightSemanticMove067(choice.Actor, choice.Move, change.Actor);
        PreflightAccuracyContext067(_participants);
        foreach(var participant in _participants)_=SourceTurnOrderRules067.Parameter(participant.HeldItem);
        ResolveEntryEvents067(ref random);
        if(Status!=BattleStatus.AwaitingAction||RequiresDoublesReplacements)return new([],Status,ParticipantSnapshots(),random.Capture(),CurrentTurnTieIndex??-1,_nextTieIndex,[]);
        CurrentTurnTieIndex=_nextTieIndex??ActionOrderResolver.DrawTieIndex(ref random);_nextTieIndex=null;
        var preparation=new List<OrderPreparation067>();
        for(int id=0;id<4;id++)
        {
            var participant=_participants[id];var selected=choices.SingleOrDefault(c=>c.Actor==id);
            if(switches.Any(c=>c.Actor==id)){preparation.Add(new(id,0,0,false,0,false,false,false,random.Capture()));continue;}
            preparation.Add(SourceTurnOrderRules067.Prepare(id,participant.Hp>0?participant.Pokemon.AbilityId:(ushort)0,participant.HeldItem,selected?.Move,ref random));
        }
        LastOrderPreparation=preparation.AsReadOnly();
        var pending=choices.ToList();var acted=new HashSet<int>();var results=new List<DoublesAction067>();var residuals=new List<DoublesResidual067>();var switchEvents=new List<DoublesSwitchEvent067>();
        var state=new DoublesContinuation067(incoming.OrderBy(c=>c.Actor).ToList(),pending,acted,results,residuals,switchEvents,alive);
        return ContinueDoublesTurn067(state,ref random);
    }
    private DoublesTurn067 ContinueDoublesTurn067(DoublesContinuation067 state,ref Sfc32Random random)
    {
        var pending=state.Pending;var acted=state.Acted;var results=state.Results;var residuals=state.Residuals;var switchEvents=state.Switches;var alive=state.Alive;
        foreach(var change in state.Incoming.ToArray())
        {
            InterceptDoublesSwitch(change.Actor, state, ref random);
            state.Incoming.Remove(change);
            acted.Add(change.Actor);
            if (_participants[change.Actor].Hp > 0)
            {
                var outgoing=_participants[change.Actor].Export();
                _doublesReserves[change.Actor&1].Remove(change.Member);_doublesReserves[change.Actor&1].Add(outgoing);
                ClearBindingOnExit067(change.Actor);
                _participants[change.Actor]=CreateBattleParticipant(change.Actor,change.Member);_pendingEntries.Add(change.Actor);
                var entry=ResolveEntryEvents067(ref random);
                switchEvents.Add(new(change.Actor,outgoing,_participants[change.Actor].Export(),entry));
            }
            if(NeedsImmediateDoublesReplacement067())
            {
                state.SavedRandom=random.Capture();_suspendedDoubles067=state;
                return new(results.ToArray(),Status,ParticipantSnapshots(),random.Capture(),CurrentTurnTieIndex!.Value,_nextTieIndex,residuals.ToArray(),switchEvents.ToArray(),true);
            }
        }
        _suspendedDoubles067=null;
        Status=BattleStatus.ResolvingTurn;
        try
        {
            while(pending.Count>0&&DoublesHpOutcome()==BattleStatus.AwaitingAction)
            {
                // Effective GEN9 recalculates only remaining actions after each action.
                pending.Sort((a,b)=>ComparePending(a,b,CurrentTurnTieIndex!.Value));
                var choice=pending[0];pending.RemoveAt(0);
                int target=choice.Target;
                if(_participants[choice.Actor].Hp==0)
                {
                    results.Add(new(choice.Actor,target,target,new(false,false,choice.Move,null,null),"Actor fainted before its action"));continue;
                }
                if(_participants[target].Hp==0&&(target&1)!=(choice.Actor&1))target^=2;
                if(_participants[target].Hp==0&&!IsEntryHazardMove067(choice.Move)&&BattleSourceRules.Target(choice.Move)!="TARGET_ALLY")
                {
                    // A fainted ally is not redirected to another Pokémon.
                    _participants[choice.Actor].Volatile.FuryCutterHits = 0;
                    results.Add(new(choice.Actor,choice.Target,target,new(false,false,choice.Move,null,null),"Selected ally is no longer present"));acted.Add(choice.Actor);continue;
                }
                _attackerIndex=choice.Actor;_defenderIndex=target;
                var action=Execute(choice.Move,true,ref random,acted.Contains(target),acted);
                acted.Add(choice.Actor);
                if (action.Bide?.Target is int bideTarget)
                    results.Add(new(choice.Actor, choice.Target, bideTarget, action, "Bide release"));
                else
                    results.Add(new(choice.Actor,choice.Target,target,action,target==choice.Target?"Resolved":"Retargeted to surviving foe partner"));
            }
            IReadOnlyList<MoveRecovery067>? aquaRingRecovery = null;
            IReadOnlyList<BindingTurn067>? bindingResiduals = null;
            RainEndTurn067? rainEndTurn = null;
            IReadOnlyList<EndTurnAbility106>? endTurnAbilities106 = null;
            IReadOnlyList<int>? yawnSleep = null;
            if(DoublesHpOutcome()==BattleStatus.AwaitingAction)
            {
                _nextTieIndex=ActionOrderResolver.DrawTieIndex(ref random);
                // Source orders poison for all battlers, then burn for all, using
                // speed ranks. checkteamslost stops further residuals on defeat.
                int[] order=alive.OrderByDescending(BattlerSpeed).ThenBy(id=>BattleSourceRules.TieRank(_nextTieIndex.Value,id)).ToArray();
                rainEndTurn = ApplyEndTurnRain067(order);
                endTurnAbilities106 = ApplyEndTurnAbilities106(ref random);
                aquaRingRecovery = ApplyEndTurnAquaRing067(order);
                for(int phase=0;phase<2&&DoublesHpOutcome()==BattleStatus.AwaitingAction;phase++)
                foreach(int id in order)
                {
                    var p=_participants[id];var condition=p.Status.Condition;
                    if(p.Hp==0||!(phase==0?condition is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison:condition==PrimaryStatusCondition.Burn))continue;
                    ushort before=p.Hp;ApplyStatusResidual067(id);
                    residuals.Add(new(id,condition,before,p.Hp));
                    if(DoublesHpOutcome()!=BattleStatus.AwaitingAction)break;
                }
                if (DoublesHpOutcome() == BattleStatus.AwaitingAction)
                    bindingResiduals = ApplyEndTurnBinding067(order);
                if(DoublesHpOutcome()==BattleStatus.AwaitingAction)
                {
                    yawnSleep = ApplyEndTurnYawn(order, ref random);
                    foreach(var p in _participants)p.Volatile.ClearTurnEnd(p.Moves,p.Pp);
                    ClearProtectionTurn067();
                }
            }
            Status=DoublesHpOutcome();
            return new(results.AsReadOnly(),Status,ParticipantSnapshots(),random.Capture(),CurrentTurnTieIndex!.Value,_nextTieIndex,residuals.AsReadOnly(),switchEvents.Count>0?switchEvents.AsReadOnly():null) { AquaRingRecovery = aquaRingRecovery, BindingResiduals = bindingResiduals, RainEndTurn = rainEndTurn, EndTurnAbilities106 = endTurnAbilities106, YawnSleepTargets = yawnSleep };
        }
        finally{_attackerIndex=0;_defenderIndex=1;}
    }
}
