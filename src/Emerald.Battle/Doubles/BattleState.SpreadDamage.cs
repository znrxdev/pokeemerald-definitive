using Emerald.Core;
namespace Emerald.Battle;

public sealed record SpreadDamageTarget(int Target,AccuracyResult? Accuracy,DamageResult? Damage,CriticalHitResult? Critical,DamageSurvival? Survival,ushort HpBefore,ushort HpAfter,bool Protected=false);
public sealed record SpreadEffectTarget(int Target,IReadOnlyList<SecondaryEffectResult> Effects,Sfc32State Before,Sfc32State After);

public sealed partial class BattleState
{
    private void PreflightNonlethal(int actor,MoveId move)
    {
        if(SourceDirectMoveCatalog.IsNonlethalDamage(move)&&SourceDirectMoveCatalog.NonlethalAbilityUnsupported(_participants[actor].Pokemon.AbilityId))throw new NotSupportedException("Nonlethal move type/bypass ability requires source review; no command committed.");
    }
    private static bool IsSpreadDamageMove(MoveId move)=>SourceDirectMoveCatalog.Rows.Any(r=>r.Id==(ushort)move&&r.Category!="DAMAGE_CATEGORY_STATUS"
        &&r.Target is "TARGET_BOTH" or "TARGET_FOES_AND_ALLY");

    private (DamageResult Damage,CriticalHitResult? Critical,DamageSurvival? Survival) PrepareActionDamage(MoveData data,bool player,int presentTargets,ref Sfc32Random random,ushort? powerOverride=null)
    {
        var attacker=player?Player:Opponent;var defender=player?Opponent:Player;
        var attackStages=player?PlayerStages:OpponentStages;var defendStages=player?OpponentStages:PlayerStages;
        var attackStat=SourceDirectMoveCatalog.AttackingStat(data);
        var selectedAttackStages=SourceDirectMoveCatalog.UsesTargetAttack(data.Id)?defendStages:attackStages;
        var defendStat=SourceDirectMoveCatalog.DefendingStat(data);
        var status=player?OpponentStatus:PlayerStatus;
        CriticalHitResult? critical=FixedDamageRules.Applies(data)?null:CriticalHitResolver.RollMove(data.Id,attacker,defender,status.Condition is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison,_criticalOptions,ref random,(player?PlayerVolatile:OpponentVolatile).FocusEnergy);
        var damage=DamageCalculator.Calculate(new(attacker,defender,data.Id,critical?.IsCritical??false,CurrentHp:player?PlayerHp:OpponentHp,
            Burned:(player?PlayerStatus:OpponentStatus).Condition==PrimaryStatusCondition.Burn,PresentTargets:presentTargets,PowerOverride:powerOverride,HeldItem:player?PlayerHeldItem:OpponentHeldItem,
            AttackerStatus:(player?PlayerStatus:OpponentStatus).Condition,DefenderStatus:status.Condition,DefenderHp:player?OpponentHp:PlayerHp,
            AttackerPositiveStages:BattleStages.CountPositive(attackStages.Values,(player?PlayerAccuracyStages:OpponentAccuracyStages).Values),DefenderPositiveCombatStages:BattleStages.CountPositive(defendStages.Values),
            AttackerSpeed:EffectiveSpeed(player),DefenderSpeed:EffectiveSpeed(!player),Rain:RainAffectsBattle,AttackerTypes:player?PlayerTypes:OpponentTypes,DefenderTypes:player?OpponentTypes:PlayerTypes,DefenderAirborne:(player?OpponentVolatile:PlayerVolatile).ChargedMove==MoveId.Bounce,
            AttackerPersonality:player?PlayerPersonality:OpponentPersonality,
            DefenderPersonality:player?OpponentPersonality:PlayerPersonality),selectedAttackStages[attackStat],defendStages[defendStat],random);
        random.Restore(damage.RandomState);
        var survival=SourceDamagePhaseRules.AdjustLethal(damage.Damage,player?OpponentHp:PlayerHp,defender.CalculateStats().Hp,defender.AbilityId,ref random,(player?Target:Acting).Volatile.Endured,SourceDirectMoveCatalog.IsNonlethalDamage(data.Id));
        return (damage with{Damage=survival?.Adjusted??damage.Damage,RandomState=random.State},critical,survival);
    }

    // Entered once, after the shared actor cancelers and PP boundary. Source
    // prepares every damage in absolute battler order before updating any HP.
    private ActionResult ExecuteSpreadDamageAction(MoveData data,IReadOnlySet<int> actedParticipants,ref Sfc32Random random)
    {
        int actor=_attackerIndex,oldTarget=_defenderIndex,leftFoe=(actor&1)^1;
        bool allOthers=BattleSourceRules.Target(data.Id)=="TARGET_FOES_AND_ALLY";
        int[] targets=new[]{actor^2,leftFoe,leftFoe^2}.Where(id=>_participants[id].Hp>0&&(allOthers||(id&1)!=(actor&1))).ToArray();
        var accuracy=new Dictionary<int,AccuracyResult>();
        var damage=new Dictionary<int,(DamageResult Damage,CriticalHitResult? Critical,DamageSurvival? Survival)>();
        var results=new List<SpreadDamageTarget>();
        var effectResults=new List<SpreadEffectTarget>();
        var contactResults=new List<ContactReaction>();
        var hitStats=new List<HitStatReaction>();var hitItems=new List<StatItemEvent>();
        var thawedTargets=new List<int>();var abilityBlocks=new List<TargetAbilityBlock>();
        try
        {
            foreach(int id in targets.OrderBy(id=>id==oldTarget?-1:id))
            {
                if(IsProtectedTarget(data.Id,actor,id))continue;
                var blocked=ResolveTargetAbility(actor,id,data);
                if(blocked is not null)abilityBlocks.Add(blocked);
            }
            foreach(int id in targets)
            {
                var target=_participants[id];
                if(abilityBlocks.Any(b=>b.Target==id))continue;
                if(IsProtectedTarget(data.Id,actor,id))continue;
                if(TypeEffectiveness.Multiplier(data.Type,target.Types)==0)continue;
                accuracy.Add(id,RollAccuracy(data,actor,id,ref random));
            }
            foreach(int id in targets.Order())
            {
                if(!accuracy.TryGetValue(id,out var hit)||!hit.Hit)continue;
                _defenderIndex=id;damage.Add(id,PrepareActionDamage(data,true,targets.Length,ref random));
            }
            foreach(int id in targets)
            {
                var target=_participants[id];ushort before=target.Hp;
                bool attempted=accuracy.TryGetValue(id,out var hit),calculated=damage.TryGetValue(id,out var prepared);
                if(calculated)ApplyDirectDamage(actor,id,prepared.Damage.Damage);
                results.Add(new(id,attempted?hit:null,calculated?prepared.Damage:null,prepared.Critical,prepared.Survival,before,target.Hp,IsProtectedTarget(data.Id,actor,id)));
            }
            // Script starts on the selected foe, then GetNextTarget scans
            // absolute battler indices. Contact follows that target's additional
            // effects. All spread HP damage has already been committed above.
            int[] affected=damage.Keys.OrderBy(id=>id==oldTarget?-1:id).ToArray();
            int[] scriptTargets=targets.OrderBy(id=>id==oldTarget?-1:id).ToArray();
            for(int i=0;i<scriptTargets.Length;i++)
            {
                int id=scriptTargets[i];_defenderIndex=id;
                if(damage.ContainsKey(id)&&data.SecondaryEffects is not null)
                {
                    var before=random.Capture();
                    var effects=data.SecondaryEffects.Where(e=>!e.Self||id==affected[^1]).ToArray();
                    var resolved=ApplySecondaryEffects(data with{SecondaryEffects=effects},true,ref random,actedParticipants.Contains(id));
                    effectResults.Add(new(id,resolved.AsReadOnly(),before,random.Capture()));
                }
                var hp=results.Single(r=>r.Target==id);
                var statReaction=ApplyHitStatReaction(actor,id,data,hp.HpBefore,hp.HpAfter,damageHit:damage.ContainsKey(id));if(statReaction is not null)hitStats.Add(statReaction);
                var reaction=ApplyContactReaction(actor,id,data.Id,hp.HpBefore,hp.HpAfter,ref random,results.All(r=>r.Protected),damageHit:damage.ContainsKey(id));if(reaction is not null)contactResults.Add(reaction);
                ResolveHpItem(actor,"AfterHitAttacker");
                if(statReaction is not null)hitItems.AddRange(RestoreWhiteHerbs([id],"AfterHit"));
            }
            // Native MOVEEND_DEFROST scans absolute battler indices after all
            // target ability/item reactions, rather than thawing during damage.
            foreach(int id in damage.Keys.Order())
                if(ApplyTargetThaw(data,actor,id,damageHit:true))thawedTargets.Add(id);
        }
        finally{_defenderIndex=oldTarget;}
        LastSecondaryEffects=Array.AsReadOnly(effectResults.SelectMany(e=>e.Effects).ToArray());
        var outcome=DoublesHpOutcome();if(outcome!=BattleStatus.AwaitingAction)Status=outcome;
        LastMessage=$"{data.Name} resolved against {targets.Length} present targets";
        return new(true,results.Any(r=>r.Accuracy?.Hit==true),data.Id,null,null,SecondaryEffects:LastSecondaryEffects,SpreadTargets:results.AsReadOnly(),SpreadEffects:effectResults.AsReadOnly(),ContactReactions:contactResults.Count>0?contactResults.AsReadOnly():null,HitStats:hitStats.Count>0?hitStats.AsReadOnly():null,StatItems:hitItems.Count>0?hitItems.AsReadOnly():null,BlockedByProtection:results.All(r=>r.Protected),ThawedTargets:thawedTargets.Count>0?thawedTargets.AsReadOnly():null,TargetAbilities:abilityBlocks.Count>0?abilityBlocks.AsReadOnly():null);
    }
}
