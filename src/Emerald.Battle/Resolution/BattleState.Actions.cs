using Emerald.Core;

namespace Emerald.Battle;

public sealed partial class BattleState
{
    private ActionResult Execute(MoveId move, bool player, ref Sfc32Random random, bool targetHasActed, IReadOnlySet<int>? actedParticipants = null, bool interceptsSwitch = false)
    {
        int hpItemStart = _hpItemEvents.Count;
        _synchronizeReactions.Clear();
        int acting = player ? _attackerIndex : _defenderIndex;
        int target = player ? _defenderIndex : _attackerIndex;
        ushort targetHpBefore = _participants[target].Hp;
        bool frozenBefore = _participants[acting].Status.Condition == PrimaryStatusCondition.Freeze;
        bool chargedBefore = _participants[acting].Volatile.ChargedMove is not null;
        var conditionBefore = _participants[acting].Status.Condition;
        bool activeHerbBefore = _participants[acting].HeldItem == ItemId.PowerHerb
            && SourceEntryItemRules.Active(_participants[acting].Pokemon.AbilityId);
        var result = ExecuteCore(move, player, ref random, targetHasActed, actedParticipants, interceptsSwitch);
        result = CompleteTwoTurn(result, acting, chargedBefore, activeHerbBefore);
        bool waitForBideStatus = conditionBefore is PrimaryStatusCondition.Sleep or PrimaryStatusCondition.Freeze
            && _participants[acting].Status.Condition == conditionBefore;
        if (!result.Executed && result.Move == MoveId.Bide && !waitForBideStatus)
            _participants[acting].Volatile.Bide = null;
        if (frozenBefore && _participants[acting].Status.Condition == PrimaryStatusCondition.None && result.Move is { } resolvedThaw && SourceThawRules.ThawsUser(resolvedThaw))
            result = result with
            {
                ThawedUser = true
            };
        result = CompleteContactPhase(result, player, ref random);
        result = CompleteCrashPhase(result, player);
        result = CompleteMoveStatPhase(result, player);
        result = CompleteStockpile(result, player);
        result = CompleteKnockoutAbility(result, acting, result.Bide?.Target ?? target,
            result.Bide?.TargetHpBefore ?? targetHpBefore);
        result = CompleteRollout(result, acting);
        var volatileState = _participants[acting].Volatile;
        // SetSameMoveTurnValues resets the counter after the sixth hit in the pinned source.
        volatileState.FuryCutterHits = result is { Move: MoveId.FuryCutter, Executed: true, Hit: true, Damage.TypeMultiplier: > 0 }
            && volatileState.FuryCutterHits < 5 ? (byte)(volatileState.FuryCutterHits + 1) : (byte)0;
        if (!result.Executed || result.Move is not { } resolved || !SourceProtectionRules.Contains(resolved))
            _participants[player ? _attackerIndex : _defenderIndex].Volatile.ResetProtectionChain();
        var items = result.Executed ? RestoreWhiteHerbs(RawSpeedOrder(), "MoveEnd") : [];
        ResolveHpItems(Enumerable.Range(0, _participants.Length), "MoveEnd");
        if (_hpItemEvents.Count > hpItemStart)
            result = result with
            {
                HpItems = _hpItemEvents.Skip(hpItemStart).ToArray()
            };
        for (int id = 0; id < _participants.Length; id++)
        {
            if (_participants[id].Hp != 0)
                continue;
            _participants[id].ClearPrimaryStatusOnFaint();
            _participants[id].Volatile.RolloutHits = 0;
            _participants[id].Volatile.FuryCutterHits = 0;
            _participants[id].Volatile.ChargedMove = null;
            _participants[id].Volatile.RechargeMove = null;
            _participants[id].Volatile.Bide = null;
            ClearBindingOnExit(id);
        }
        if (items.Count > 0)
            result = result with
            {
                StatItems = (result.StatItems ?? []).Concat(items).ToArray()
            };
        return _synchronizeReactions.Count > 0 ? result with
        {
            SynchronizeReactions = _synchronizeReactions.ToArray()
        } : result;
    }
    private ActionResult ExecuteCore(MoveId move, bool player, ref Sfc32Random random, bool targetHasActed, IReadOnlySet<int>? actedParticipants, bool interceptsSwitch)
    {
        var volatileState = player ? PlayerVolatile : OpponentVolatile;
        // GEN9 sorts the chosen move first; a newly received Encore replaces
        // the move only when this battler's action starts. A preselected
        // Struggle remains Struggle.
        var locked = RequiredMove(player);
        if (locked.HasValue)
            move = locked.Value;
        else if (move != MoveId.Struggle && volatileState.EncoredMove is { } forced)
            move = forced;
        var data = MoveCatalog.Get(move);
        interceptsSwitch &= move == MoveId.Pursuit;
        LastStatusEffect = null;
        LastSecondaryEffects = [];
        if (volatileState.RechargeMove is not null)
        {
            volatileState.RechargeMove = null;
            volatileState.LoafsOnNextMove = false;
            LastMessage = "The user must recharge";
            return new(false, false, move, null, null)
            {
                Recharged = true
            };
        }
        var primaryStatus = player ? PlayerStatus : OpponentStatus;
        // Source cancellation order: sleep/freeze, Truant, flinch, Disable, Taunt,
        // then paralysis. Keep status recovery/RNG before the later cancelers.
        if ((primaryStatus.Condition == PrimaryStatusCondition.Sleep || primaryStatus.Condition == PrimaryStatusCondition.Freeze && !SourceThawRules.ThawsUser(move))
            && !primaryStatus.ResolveTurnStart(ref random).CanAct)
        {
            LastMessage = player ? $"{Player.Species} could not move" : $"{Opponent.Species} could not move";
            return new(false, false, move, null, null);
        }
        if (LoafsAround(player ? _attackerIndex : _defenderIndex))
        {
            LastMessage = $"{(player ? Player.Species : Opponent.Species)} is loafing around!";
            return new(false, false, move, null, null)
            {
                LoafedAround = true
            };
        }
        if (volatileState.ConsumeFlinch())
        {
            LastMessage = player ? $"{Player.Species} flinched" : $"{Opponent.Species} flinched";
            return new(false, false, move, null, null, PreventedByFlinch: true);
        }
        bool blockedByTaunt = volatileState.TauntTurns > 0 && data.Category == MoveCategory.Status;
        bool blockedByDisable = volatileState.DisabledMove == move;
        if (blockedByDisable)
        {
            LastMessage = "The selected move was disabled";
            return new(false, false, move, null, null, PreventedByDisable: true);
        }
        if (blockedByTaunt)
        {
            LastMessage = "The selected status move was prevented by Taunt";
            return new(false, false, move, null, null, PreventedByTaunt: true);
        }
        if (ResolveConfusionAction(player, move, ref random) is { } confused)
            return confused;
        if (primaryStatus.Condition == PrimaryStatusCondition.Paralysis && !primaryStatus.ResolveTurnStart(ref random).CanAct)
        {
            LastMessage = player ? $"{Player.Species} could not move" : $"{Opponent.Species} could not move";
            return new(false, false, move, null, null);
        }
        if (primaryStatus.Condition == PrimaryStatusCondition.Freeze && SourceThawRules.ThawsUser(move))
            primaryStatus.Clear();
        if (move != MoveId.Struggle)
        {
            var pp = player ? PlayerPp : OpponentPp;
            int cost = IsDoubleBattle && ((IsGroupStatMove(move) || IsGroupStatusMove(move) || IsSpreadDamageMove(move)) && BattleSourceRules.Target(move) is "TARGET_BOTH" or "TARGET_FOES_AND_ALLY" || IsEntryHazardMove(move) || move is MoveId.RainDance or MoveId.Haze)
                ? 1 + _participants.Where((p, id) => (id & 1) != (_attackerIndex & 1) && p.Hp > 0).Sum(p => SourcePpRules.Cost(move, p.Pokemon.AbilityId) - 1)
                : SourcePpRules.Cost(move, (player ? Opponent : Player).AbilityId);
            if (!locked.HasValue)
                pp[move] = (byte)Math.Max(0, pp[move] - cost);
            // Source gLastMoves is written at PP deduction, even on a miss.
            volatileState.RecordMove(move);
        }
        if (move == MoveId.Bide)
            return ResolveBide(player, ref random);
        if (move == MoveId.Bounce && BeginTwoTurn(player) is { } charging)
            return charging;
        if (move == MoveId.FocusEnergy)
        {
            bool applied = volatileState.TryApplyFocusEnergy();
            LastMessage = applied ? "The user is getting pumped" : "Focus Energy failed";
            return new(true, true, move, null, null);
        }
        if (SourceProtectionRules.Contains(move))
            return ExecuteProtection(player, move, targetHasActed, actedParticipants, ref random);
        if (IsEntryHazardMove(move))
            return PlaceEntryHazard(player ? _attackerIndex : _defenderIndex, move);
        if (move == MoveId.AquaRing)
            return ExecuteAquaRing(player ? _attackerIndex : _defenderIndex);
        if (move == MoveId.Haze)
            return ExecuteHaze();
        if (move == MoveId.Splash)
        {
            LastMessage = "But nothing happened!";
            return new(true, true, move, null, null)
            {
                NoEffect = true
            };
        }
        if (BattleSourceRules.Target(move) == "TARGET_ALLY" && (!IsDoubleBattle || OpponentHp == 0))
        {
            LastMessage = "But it failed!";
            return new(true, false, move, null, null);
        }
        if (move == MoveId.Stockpile)
            return ExecuteStockpile(player);
        if (move == MoveId.Swallow)
            return ExecuteSwallow(player);
        if (move == MoveId.SpitUp && volatileState.Stockpiles == 0)
            return new(true, false, move, null, null, Stockpile: new(0, 0, false, false, []));
        if (move == MoveId.RainDance)
        {
            bool started = TryStartRain();
            LastMessage = started ? "It started to rain!" : "But it failed!";
            return new(true, started, move, null, null, RainStarted: started);
        }
        int userIndex = player ? _attackerIndex : _defenderIndex;
        int targetIndex = player ? _defenderIndex : _attackerIndex;
        if (SourceDirectMoveCatalog.IsSelfRecovery(move))
            return ExecuteRecovery(userIndex, userIndex, move);
        bool primaryStat = SourceDirectMoveCatalog.IsPrimaryStatChange(move);
        if (IsDoubleBattle && IsGroupStatMove(move))
            return ExecuteGroupStatAction(data, ref random);
        if (IsDoubleBattle && IsGroupStatusMove(move))
            return ExecuteGroupStatusAction(data, ref random);
        if (IsDoubleBattle && IsSpreadDamageMove(move))
            return ExecuteSpreadDamageAction(data, actedParticipants!, ref random);
        if (AvoidsAirborne(move, userIndex, targetIndex))
            return new(true, false, move, null, null, AvoidedAirborne: true);
        if (IsProtectedTarget(move, userIndex, targetIndex))
            return new(true, false, move, null, null, BlockedByProtection: true);
        var targetAbility = ResolveTargetAbility(userIndex, targetIndex, data);
        if (targetAbility is not null)
        {
            LastMessage = $"{data.Name} was blocked by target ability";
            return new(true, false, move, null, null, TargetAbilities: [targetAbility]);
        }
        if (SourceDirectMoveCatalog.IsTargetedHpRecovery(move))
            return ExecuteRecovery(userIndex, targetIndex, move);
        if (IsPrimaryConfusion(move) && ConfusionFailure(player ? _defenderIndex : _attackerIndex, move) is { } blockedConfusion)
            return new(true, true, move, null, null, SecondaryEffects: [new(SecondaryEffectKind.Confusion, false, 0, 0, blockedConfusion, null, 0, 0)]);
        bool primaryNonvolatile = SourcePrimaryStatusRules.Contains(move);
        if (primaryNonvolatile && SourcePrimaryStatusRules.TargetFailure(move, player ? Opponent : Player, player ? OpponentHeldItem : PlayerHeldItem, player ? Target.Types : Acting.Types) is var failure && failure != StatusApplicationFailure.None)
        {
            var rejected = new StatusApplicationResult(false, data.Effect!.Value, failure, 0);
            LastStatusEffect = rejected;
            LastMessage = $"{data.Name} was blocked: {failure}";
            return new(true, true, move, null, null, rejected);
        }
        // Target failure/type immunity precedes native accuracy and damage phases.
        if (data.Category != MoveCategory.Status && TypeEffectiveness.Multiplier(data.Type, player ? Target.Types : Acting.Types) == 0)
            return new(true, true, move, new DamageResult(0, 100, false, 0, random.State), null);
        if (FixedDamageRules.FailsOnHp(move, player ? PlayerHp : OpponentHp, player ? OpponentHp : PlayerHp))
        {
            LastMessage = "But it failed!";
            return new(true, false, move, null, null)
            {
                FailedHpRequirement = true
            };
        }
        if (primaryStat)
        {
            int recipient = player ? _defenderIndex : _attackerIndex;
            if (StatPowderFailure(move, recipient) is var powder && powder != StatusApplicationFailure.None)
            {
                LastMessage = $"{data.Name} was blocked: {powder}";
                return new(true, false, move, null, null, PrimaryStatTargets: [new(recipient, null, [], PowderFailure: powder)]);
            }
            // Source StatChangeCanAnyChange precedes StatChangeAccuracy. A move
            // blocked on every vector consumes PP, but never an accuracy draw.
            var preview = data.SecondaryEffects!.Select(e => ResolveStatEffect(e, player, 0, false)).ToArray();
            if (!preview.Any(e => e.Applied))
            {
                LastSecondaryEffects = preview;
                LastMessage = $"{data.Name} failed";
                return new(true, true, move, null, null, null, preview);
            }
        }
        var strikeCount = SourceVariableStrikes.Contains(move) ? SourceVariableStrikes.Roll(player ? Player.AbilityId : Opponent.AbilityId, player ? PlayerHeldItem : OpponentHeldItem, ref random) : null;
        if (SourceFixedStrikes.IsPopulation(move))
            strikeCount = SourceVariableStrikes.RollPopulation(player ? Player.AbilityId : Opponent.AbilityId, player ? PlayerHeldItem : OpponentHeldItem, ref random);
        var accuracy = RollAccuracy(data, player ? _attackerIndex : _defenderIndex, player ? _defenderIndex : _attackerIndex, ref random,
            interceptsSwitch || primaryStat && data.SecondaryEffects!.All(e => e.Self) || primaryNonvolatile && SourcePrimaryStatusRules.AlwaysHits(move, player ? Player : Opponent, player ? Acting.Types : Target.Types));
        if (!accuracy.Hit)
            return new(true, false, move, null, accuracy, StrikeCount: strikeCount);
        if (data.Category == MoveCategory.Status)
        {
            if (move == MoveId.Soak)
                return ExecuteSoak(player, accuracy);
            if (move == MoveId.Yawn)
                return ExecuteYawn(targetIndex, accuracy);
            if (move == MoveId.Encore)
            {
                var target = player ? OpponentVolatile : PlayerVolatile;
                bool applied = target.TryApplyEncore(player ? OpponentPp : PlayerPp, player ? OpponentPp.Keys.ToArray() : PlayerMoves, targetHasActed);
                LastMessage = applied ? "The target received an Encore" : "Encore failed";
                return new(true, true, move, null, accuracy, EncoreApplied: applied);
            }
            if (move is MoveId.Disable or MoveId.Torment)
            {
                var target = player ? OpponentVolatile : PlayerVolatile;
                bool applied = move == MoveId.Disable ? target.TryApplyDisable(player ? OpponentPp : PlayerPp) : target.TryApplyTorment();
                LastMessage = applied ? $"{data.Name} took effect" : $"{data.Name} failed";
                return new(true, true, move, null, accuracy, DisableApplied: move == MoveId.Disable && applied, TormentApplied: move == MoveId.Torment && applied);
            }
            if (move == MoveId.Taunt)
            {
                var target = player ? OpponentVolatile : PlayerVolatile;
                var tauntTarget = player ? Opponent : Player;
                bool applied = tauntTarget.AbilityId != BattleConfiguration.Ability("ABILITY_OBLIVIOUS") && target.TryApplyTaunt(targetHasActed);
                LastMessage = applied ? "The target fell for the Taunt" : "Taunt failed";
                return new(true, true, move, null, accuracy, TauntApplied: applied);
            }
            if (data.Effect is { } effect)
            {
                var status = ApplyNonvolatileStatus(player ? _attackerIndex : _defenderIndex, player ? _defenderIndex : _attackerIndex, effect, ref random, "Primary");
                LastStatusEffect = status;
                LastMessage = status.Applied ? $"{(player ? "Opponent" : "Player")} became {effect}" : $"Status failed: {status.Failure}";
                var secondaryAfterStatus = ApplySecondaryEffects(data, player, ref random, targetHasActed);
                return new(true, true, move, null, accuracy, status, secondaryAfterStatus);
            }
            if (data.SecondaryEffects is null)
                throw new NotSupportedException($"Move effect {data.Name} is not implemented in CSHARP-011B.");
            var effects = ApplySecondaryEffects(data, player, ref random, targetHasActed);
            return new(true, true, move, null, accuracy, null, effects);
        }
        int planned = strikeCount?.Count ?? SourceFixedStrikes.Count(move);
        ushort? power = move switch
        {
            MoveId.Pursuit when interceptsSwitch => (ushort)(2 * data.Power),
            MoveId.Rollout => RolloutPower(volatileState, data.Power),
            MoveId.FuryCutter => (ushort)Math.Min(160, data.Power << volatileState.FuryCutterHits),
            MoveId.SpitUp => (ushort)(100 * volatileState.Stockpiles),
            _ => null
        };
        var result = planned > 1 ? ExecuteStrikeSequence(data, player, accuracy, targetHasActed, planned, ref random) : ExecuteSelectedDamage(data, player, accuracy, targetHasActed, ref random, power);
        return result with
        {
            StrikeCount = strikeCount
        };
    }

    // One strike is shared by ordinary single-hit and fixed-multihit moves.
    private ActionResult ExecuteSelectedDamage(MoveData data, bool player, AccuracyResult? accuracy, bool targetHasActed, ref Sfc32Random random, ushort? powerOverride = null, bool multihit = false, uint? fixedDamage = null)
    {
        int hpItemStart = _hpItemEvents.Count;
        var move = data.Id;
        var volatileState = player ? PlayerVolatile : OpponentVolatile;
        var attacker = player ? Player : Opponent;
        var defender = player ? Opponent : Player;
        int contactActor = player ? _attackerIndex : _defenderIndex, contactTarget = player ? _defenderIndex : _attackerIndex;
        var prepared = fixedDamage is { } amount
            ? PrepareFixedBideDamage(amount, contactTarget, ref random)
            : PrepareActionDamage(data, player, 1, ref random, powerOverride);
        var damage = prepared.Damage;
        var critical = prepared.Critical;
        ushort targetHpBefore = player ? OpponentHp : PlayerHp;
        ApplyDirectDamage(contactActor, contactTarget, damage.Damage);
        var targetHp = player ? OpponentHp : PlayerHp;
        if (data.RequiresRecharge && targetHp < targetHpBefore)
            volatileState.RechargeMove = move;
        var secondaryEffects = ApplySecondaryEffects(data, player, ref random, targetHasActed);
        int[]? resetTargets = null;
        if (move == MoveId.ClearSmog && targetHp > 0 && HasChangedStatStages(_participants[contactTarget]))
        {
            ResetStatStages(_participants[contactTarget]);
            resetTargets = [contactTarget];
        }
        var (drainHeal, drainDamage) = ApplyHpDrain(data, player ? _attackerIndex : _defenderIndex, player ? _defenderIndex : _attackerIndex, targetHpBefore - targetHp);
        var hitStats = ApplyHitStatReaction(contactActor, contactTarget, data, targetHpBefore, targetHp, damageHit: true);
        var contact = ApplyContactReaction(contactActor, contactTarget, move, targetHpBefore, targetHp, ref random, damageHit: true);
        var hitItems = hitStats is null ? null : RestoreWhiteHerbs([contactTarget], "AfterHit");
        ResolveHpItem(contactActor, "AfterHitAttacker");
        if (multihit)
            ResolveHpItem(contactTarget, "BetweenHits");
        bool spun = move == MoveId.RapidSpin && targetHpBefore > targetHp && _participants[contactActor].Hp > 0;
        var bindingRemoved = spun ? _participants[contactActor].Volatile.Binding?.Move : null;
        if (bindingRemoved.HasValue)
            _participants[contactActor].Volatile.Binding = null;
        var removedHazards = spun ? RemoveSideHazards(contactActor) : null;
        bool thawed = ApplyTargetThaw(data, contactActor, contactTarget, damageHit: true);
        var moveRecoil = ApplyMoveRecoil(move, contactActor, contactTarget, targetHpBefore - targetHp);
        ushort recoil = moveRecoil is null ? (ushort)0 : (ushort)(moveRecoil.HpBefore - moveRecoil.HpAfter);
        if (move == MoveId.Struggle)
        {
            ushort requested = (ushort)Math.Max(1, (attacker.CalculateStats().Hp + 2) / 4);
            recoil = (ushort)Math.Min(requested, player ? PlayerHp : OpponentHp);
            if (player)
                PlayerHp -= recoil;
            else
                OpponentHp -= recoil;
        }
        var outcome = CurrentHpOutcome();
        if (move == MoveId.Struggle && (player ? PlayerHp : OpponentHp) > 0)
            volatileState.RecordMove(move);
        if (outcome != BattleStatus.AwaitingAction)
            Status = outcome;
        return new(true, true, move, damage, accuracy, null, secondaryEffects, Critical: critical, RecoilHp: recoil, DrainHealHp: drainHeal, DrainDamageHp: drainDamage, Survival: prepared.Survival, MoveRecoil: moveRecoil, ThawedTargets: thawed ? [contactTarget] : null, RemovedHazards: removedHazards, ContactReactions: contact is null ? null : Array.AsReadOnly(new[] { contact }), StatItems: hitItems?.Count > 0 ? hitItems : null, HitStats: hitStats is null ? null : [hitStats], HpItems: _hpItemEvents.Count > hpItemStart ? _hpItemEvents.Skip(hpItemStart).ToArray() : null, BindingRemoved: bindingRemoved)
        {
            ResetStageTargets = resetTargets
        };
    }
}
