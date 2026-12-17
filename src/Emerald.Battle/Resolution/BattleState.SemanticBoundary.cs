using Emerald.Core;
namespace Emerald.Battle;

public sealed partial class BattleState
{
    // Temporary, action-scoped boundary for the audited missing target phases.
    // Source: s76/src/battle_util.c CanAbilityAbsorbMove and
    // CalcTypeEffectivenessMultiplierInternal. These are not ability allowlists.
    private void PreflightSemanticMove(int actor,MoveId move,int target,IReadOnlyList<BattleParticipant>? participants=null)
    {
        var members=participants??_participants;
        if(members[actor].Hp==0)return;
        var data=MoveCatalog.Get(move);
        PreflightAquaRing(actor,move,members);
        PreflightRain(members, move == MoveId.RainDance);
        PreflightStockpile(actor,move,members);
        PreflightSoak(move,members);
        PreflightTwoTurn(actor,move,members);
        if (SourceDirectMoveCatalog.IsTargetedHpRecovery(move) &&
            SourcePowerRules.MegaLauncherApplies(move, members[actor].Pokemon.AbilityId) &&
            members.Any(member => member.Hp > 0 && member.Pokemon.AbilityId == SourceRecoilRules.Gas))
            throw new NotSupportedException("Targeted recovery under ability suppression requires source review; no command committed.");
        if (move == MoveId.Rollout && members[actor].Pokemon.AbilityId == SourceTruantRules.Truant)
            throw new NotSupportedException("Rollout with Truant requires its source canceler; no command committed.");
        if (SourceMoveSupplement.Flag(move, "danceMove")
            && members.Where((_, id) => id != actor).Any(p => p.Hp > 0 && p.Pokemon.AbilityId == 216))
            throw new NotSupportedException("Move copying by Dancer requires its source phase; no command committed.");
        if (data.SecondaryEffects?.Any(e => e.Kind == SecondaryEffectKind.Binding) == true
            && ((ushort?)members[actor].HeldItem is 488 or 500
                || members.Any(p => p.Hp > 0 && p.Pokemon.AbilityId == SourceRecoilRules.Gas)))
            throw new NotSupportedException("Binding with Grip Claw, Binding Band or ability suppression requires source review; no command committed.");
        if(data.SoundBased&&members[actor].Pokemon.AbilityId is 204 or 244)
            throw new NotSupportedException("Liquid Voice or Punk Rock attack modifiers require source review; no command committed.");
        if(data.Category==MoveCategory.Physical&&!FixedDamageRules.Applies(data)
            &&members[actor].Pokemon.AbilityId is 37 or 74 or 62
            &&members.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceRecoilRules.Gas))
            throw new NotSupportedException("Offensive ability suppression requires source review; no command committed.");
        if(SourcePowerRules.TypePowerApplies(data,members[actor].HeldItem)
            &&!SourceEntryItemRules.Active(members[actor].Pokemon.AbilityId)
            &&members.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceRecoilRules.Gas))
            throw new NotSupportedException("Type-power held item under Klutz suppression requires source review; no command committed.");
        if(move==MoveId.WaterPulse&&members[actor].Pokemon.AbilityId==125)
            throw new NotSupportedException("Water Pulse with Sheer Force requires secondary suppression and power review; no command committed.");
        if(data.SecondaryEffects?.Any(e=>e.Kind==SecondaryEffectKind.Confusion)==true
            &&members.Any(p=>p.Hp>0&&p.Pokemon.AbilityId is 104 or 163 or 164 or 256))
            throw new NotSupportedException("Confusion with ability bypass/suppression requires source review; no command committed.");
        PreflightBide(actor, move, members);
        string targeting=BattleSourceRules.Target(move);
        if(targeting is "TARGET_USER" or "TARGET_USER_AND_ALLY" or "TARGET_OPPONENTS_FIELD" or "TARGET_FIELD"
            || !IsDoubleBattle && targeting == "TARGET_ALLY") return;
        IEnumerable<int> targets;
        if(IsDoubleBattle&&IsSpreadDamageMove(move))
            targets=Enumerable.Range(0,members.Count).Where(id=>id!=actor&&(targeting=="TARGET_FOES_AND_ALLY"||(id&1)!=(actor&1)));
        else if(IsDoubleBattle&&(target&1)!=(actor&1))
            // An earlier action may faint the selected foe. The shared resolver
            // then redirects to its partner; an allied selection never redirects.
            targets=[target,target^2];
        else targets=[target];
        foreach(int id in targets)
        {
            if(id==actor||members[id].Hp==0)continue;
            if (members[id].HeldItem == ItemId.MentalHerb && move is MoveId.Taunt or MoveId.Disable or MoveId.Torment or MoveId.Encore)
                throw new NotSupportedException("Mental Herb volatile cure timing requires its source callback; no command committed.");
            if(members[id].HeldItem==ItemId.PechaBerry&&(data.Effect is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison||data.SecondaryEffects?.Any(e=>e.Kind is SecondaryEffectKind.Poison or SecondaryEffectKind.Toxic)==true))
                throw new NotSupportedException("Pecha status-cure timing requires its source callback; no command committed.");
            ushort ability=members[id].Pokemon.AbilityId;
            if((move == MoveId.Yawn || SourceMoveSupplement.Flag(move, "magicCoatAffected")) &&
                ability==SourceHazardRules.Ability("ABILITY_MAGIC_BOUNCE"))
                throw new NotSupportedException("Reflecting this move with Magic Bounce requires its target callback; no command committed.");
            SourceMoveSupplement.RequireWindTarget(move,ability);
            if(SourceAttackModifiers.ThickFatApplies(data,ability)
                &&(SourceAttackModifiers.AbilityBypassRequiresReview(members[actor].Pokemon.AbilityId)
                    ||members.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceRecoilRules.Gas)))
                throw new NotSupportedException("Thick Fat under ability bypass or suppression requires source review; no command committed.");
            if(data.SoundBased&&data.Category!=MoveCategory.Status&&ability==244)
                throw new NotSupportedException("Punk Rock damage reduction requires source review; no command committed.");
            var user=members[actor];
            if(ability==SourceContactRules.EffectSpore&&data.Category!=MoveCategory.Status&&SourceContactRules.MoveFlags(move).MakesContact
                &&user.Pokemon.AbilityId!=SourceContactRules.Ability("ABILITY_LONG_REACH")
                &&!(user.HeldItem==ItemId.ProtectivePads&&SourceEntryItemRules.Active(user.Pokemon.AbilityId))
                &&SourcePrimaryStatusRules.PowderFailure(user.Pokemon,user.HeldItem,user.Types)==StatusApplicationFailure.None)
                if(members.Any(p=>p.Hp>0&&p.Pokemon.AbilityId is 102 or 175 or 197 or 256))
                    throw new NotSupportedException("Effect Spore status with unmodeled weather/ally sleep/forme/suppression requires source review; no command committed.");
            if(SourceTargetAbilityRules.Blocks(data,ability)
                &&(members[actor].Pokemon.AbilityId is 104 or 163 or 164
                    ||members.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceRecoilRules.Gas)
                    ||(ushort)move==614))
                throw new NotSupportedException("Target ability bypass/suppression/grounding requires source review; no command committed.");
        }
    }

    private void PreflightDoublesSemanticTurn(IReadOnlyList<DoublesMoveChoice> choices,IReadOnlyList<(int Actor,PartyPokemon Member)> incoming)
    {
        var proposed=(BattleParticipant[])_participants.Clone();
        foreach(var change in incoming)
        {
            proposed[change.Actor]=CreateBattleParticipant(change.Actor,change.Member);
            ApplyEntryHazards(change.Actor,proposed[change.Actor],projectHpOnly:true);
        }
        foreach(var choice in choices)PreflightSemanticMove(choice.Actor,choice.Move,choice.Target,proposed);
        // Only an entry KO that empties a side suspends the committed turn.
        // Its replacements can be targeted by those same pending actions.
        foreach(int side in Enumerable.Range(0,2).Where(side=>incoming.Any(e=>(e.Actor&1)==side)
            &&!proposed.Where((p,id)=>(id&1)==side).Any(p=>p.Hp>0)))
        {
            var queued=incoming.Select(e=>e.Member.Personality).ToHashSet();
            var pool=_doublesReserves[side].Where(p=>!p.IsFainted&&!queued.Contains(p.Personality))
                .Concat(incoming.Where(e=>(e.Actor&1)==side).Select(e=>_participants[e.Actor].Export()));
            foreach(var member in pool)
            foreach(int slot in Enumerable.Range(0,4).Where(id=>(id&1)==side&&proposed[id].Hp==0))
            {
                var candidate=(BattleParticipant[])proposed.Clone();candidate[slot]=CreateBattleParticipant(slot,member);
                ApplyEntryHazards(slot,candidate[slot],projectHpOnly:true);
                foreach(var choice in choices)PreflightSemanticMove(choice.Actor,choice.Move,choice.Target,candidate);
            }
        }
    }
}
