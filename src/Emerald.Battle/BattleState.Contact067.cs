using Emerald.Core;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace Emerald.Battle;

public sealed record ContactReaction067(int Actor,int Target,ushort Ability,ushort HpBefore,ushort HpAfter,string Reason,PrimaryStatusCondition? Condition=null,StatusApplicationResult? StatusEffect=null,Sfc32State? Before=null,Sfc32State? After=null);
public static class SourceContactRules067
{
    private sealed record Boundary(int Schema,ushort EffectSpore,bool PowderBeforeDraw,bool ContactBeforeDraw,bool DamageBeforeDraw);
    private static readonly Boundary ContactBoundary=LoadBoundary099();
    private static Boundary LoadBoundary099()
    {
        using var stream=typeof(SourceContactRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.contact-boundary-099.json")??throw new InvalidDataException("Missing contact source boundary.");
        var data=JsonSerializer.Deserialize<Boundary>(stream)!;
        if(data.Schema!=1||data.EffectSpore!=27||!data.PowderBeforeDraw||!data.ContactBeforeDraw||!data.DamageBeforeDraw)throw new InvalidDataException("Unreviewed Effect Spore boundary.");return data;
    }
    public static ushort EffectSpore=>ContactBoundary.EffectSpore;
    private sealed record SporeProfile(int Schema,int Generation,ushort EffectSpore,int PoisonExclusive,int ParalysisExclusive,int SleepExclusive,int UniformRange,bool EligibilityBeforeLottery,bool SleepClauseBypassed);
    private static readonly SporeProfile Spore=LoadSpore101();
    private static SporeProfile LoadSpore101()
    {
        using var stream=typeof(SourceContactRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.contact-spore-101.json")??throw new InvalidDataException("Missing EffectSpore source reaction.");
        var data=JsonSerializer.Deserialize<SporeProfile>(stream)!;
        if(data.Schema!=1||data.Generation!=9||data.EffectSpore!=27||data.PoisonExclusive!=9||data.ParalysisExclusive!=19||data.SleepExclusive!=30||data.UniformRange!=100||!data.EligibilityBeforeLottery||!data.SleepClauseBypassed)throw new InvalidDataException("Unreviewed EffectSpore lottery.");return data;
    }
    public static PrimaryStatusCondition SporeCondition(ushort draw)
    {
        uint value=(uint)(Spore.UniformRange*draw)>>16;
        return value<Spore.PoisonExclusive?PrimaryStatusCondition.Poison:value<Spore.ParalysisExclusive?PrimaryStatusCondition.Paralysis:value<Spore.SleepExclusive?PrimaryStatusCondition.Sleep:PrimaryStatusCondition.None;
    }
    public static bool HasStatusReaction(ushort ability)=>ability==EffectSpore||ContactStatus(ability) is not null;
    public sealed record Flags([property:JsonPropertyName("makesContact")]bool MakesContact,[property:JsonPropertyName("punchingMove")]bool PunchingMove);
    private sealed record MoveRow(ushort Id,string Identifier,Flags Flags);
    public sealed record StatusRule(string Ability,string Status,byte Chance,bool DrawBeforeEligibility);
    private sealed record SynchronizeRule(string[] Conditions,bool PreserveToxic,bool SelfBlocked,bool OneHopOnly,bool ExtraRandom,bool BeforeStatusItem);
    private sealed record Profile(int Schema,int Generation,Dictionary<string,ushort> Abilities,ushort ProtectivePads,int DamageDivisor,int MinimumDamage,MoveRow[] Moves,StatusRule[] Statuses,SynchronizeRule Synchronize);
    private static readonly Profile Data=Load();
    private static readonly IReadOnlyDictionary<MoveId,Flags> Moves=Data.Moves.ToDictionary(r=>(MoveId)r.Id,r=>r.Flags);
    private static Profile Load()
    {
        using var stream=typeof(SourceContactRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.contact-rules-067.json")!;
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Abilities["ABILITY_SYNCHRONIZE"]!=28||!d.Synchronize.PreserveToxic||!d.Synchronize.SelfBlocked||!d.Synchronize.OneHopOnly||d.Synchronize.ExtraRandom||!d.Synchronize.BeforeStatusItem||!new HashSet<string>(d.Synchronize.Conditions).SetEquals(["Poison","ToxicPoison","Paralysis","Burn"]))throw new InvalidDataException("Unreviewed source Synchronize profile.");
        if(d.Schema!=1||d.Generation!=9||d.ProtectivePads!=(ushort)ItemId.ProtectivePads||d.DamageDivisor!=8||d.MinimumDamage!=1||d.Statuses.Length!=3||d.Statuses.Any(r=>r.Chance!=30||r.DrawBeforeEligibility!=(r.Ability!="ABILITY_FLAME_BODY")))throw new InvalidDataException("Unreviewed source contact profile.");return d;
    }
    public static Flags MoveFlags(MoveId move)=>Moves.TryGetValue(move,out var flags)?flags:SourceMoveSupplement107.Find(move) is { } row?new Flags(row.InteractionFlags.Contains("makesContact"),row.InteractionFlags.Contains("punchingMove")):throw new NotSupportedException("Source contact flags require import before committing "+move);
    public static ushort Ability(string name)=>Data.Abilities[name];
    public static bool Retaliates(ushort ability)=>ability==Ability("ABILITY_ROUGH_SKIN")||ability==Ability("ABILITY_IRON_BARBS");
    public static StatusRule? ContactStatus(ushort ability)=>Data.Statuses.SingleOrDefault(r=>Ability(r.Ability)==ability);
    public static bool Synchronizable(PrimaryStatusCondition condition)=>Data.Synchronize.Conditions.Contains(condition.ToString());
    public static int Damage(ushort maxHp)=>Math.Max(Data.MinimumDamage,maxHp/Data.DamageDivisor);
}
public sealed partial class BattleState
{
    private void PreflightContact067(MoveId move)
    {
        var flags=SourceContactRules067.MoveFlags(move);
        bool status=_participants.Any(p=>SourceContactRules067.HasStatusReaction(p.Pokemon.AbilityId)||p.Pokemon.AbilityId==SourceContactRules067.Ability("ABILITY_SYNCHRONIZE"));
        if((status||flags.MakesContact&&_participants.Any(p=>SourceContactRules067.Retaliates(p.Pokemon.AbilityId)))
            &&_participants.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceContactRules067.Ability("ABILITY_NEUTRALIZING_GAS")))
            throw new NotSupportedException("Contact retaliation under ability suppression is not implemented; no move committed.");
        PreflightContactStatusContext067(_participants);
    }
    private static void PreflightContactStatusContext067(IReadOnlyList<BattleParticipant067> members)
    {
        if(members.Any(p=>SourceContactRules067.HasStatusReaction(p.Pokemon.AbilityId)||p.Pokemon.AbilityId==SourceContactRules067.Ability("ABILITY_SYNCHRONIZE")||p.Pokemon.AbilityId==SourceSecondaryRules067.Corrosion)
            &&members.Any(p=>p.Hp>0&&(p.Pokemon.AbilityId==SourceHazardRules067.Ability("ABILITY_SHIELDS_DOWN")||p.Pokemon.AbilityId==SourceContactRules067.Ability("ABILITY_NEUTRALIZING_GAS"))))
            throw new NotSupportedException("Status reaction with forme immunity or suppression requires a separate source phase; no move committed.");
    }
    private string? AvoidsContact067(int actor,MoveId move)
    {
        var user=_participants[actor];
        if(user.HeldItem==ItemId.ProtectivePads&&SourceEntryItemRules067.Active(user.Pokemon.AbilityId))return "ProtectivePads";
        if(user.Pokemon.AbilityId==SourceContactRules067.Ability("ABILITY_LONG_REACH"))return "LongReach";
        return SourceContactRules067.MoveFlags(move).MakesContact?null:"NoContact";
    }
    private ContactReaction067? ApplyContactReaction067(int actor,int target,MoveId move,ushort targetBefore,ushort targetAfter,ref Sfc32Random random,bool unable=false,bool damageHit=false)
    {
        var user=_participants[actor];var defender=_participants[target];
        // Native damagedByAttack marks a successful hit even at zero adjusted
        // HP loss (Endure at 1HP); status/blocked/missed actions never set it.
        bool damaged=damageHit||targetBefore>targetAfter;
        if(defender.Pokemon.AbilityId==SourceContactRules067.EffectSpore)
            return ApplyEffectSpore101(actor,target,move,damaged,unable,ref random);
        if(SourceContactRules067.ContactStatus(defender.Pokemon.AbilityId) is{} rule)
            return ApplyContactStatus067(actor,target,move,damaged,rule,unable,ref random);
        if(user.Hp==0||!damaged||!SourceContactRules067.Retaliates(defender.Pokemon.AbilityId)||!SourceContactRules067.MoveFlags(move).MakesContact)return null;
        ushort before=user.Hp;string reason;
        if(AvoidsContact067(actor,move) is{} avoided)reason=avoided;
        else if(user.Pokemon.AbilityId==SourceContactRules067.Ability("ABILITY_MAGIC_GUARD"))reason="MagicGuard";
        else{user.Hp=(ushort)Math.Max(0,user.Hp-SourceContactRules067.Damage(user.Pokemon.CalculateStats().Hp));reason="Applied";}
        return new(actor,target,defender.Pokemon.AbilityId,before,user.Hp,reason);
    }

    private ContactReaction067 ApplyEffectSpore101(int actor,int target,MoveId move,bool damaged,bool unable,ref Sfc32Random random)
    {
        var user=_participants[actor];var before=random.Capture();string? reason=null;
        PrimaryStatusCondition? condition=null;StatusApplicationResult? applied=null;
        if(user.Hp==0)reason="UserFainted";
        else if(unable)reason="UnableToMove";
        else if(!damaged)reason="NoDamage";
        else if(AvoidsContact067(actor,move) is{} avoided)reason=avoided;
        else if(SourcePrimaryStatusRules067.PowderFailure(user.Pokemon,user.HeldItem,user.Types) is var failure&&failure!=StatusApplicationFailure.None)reason=failure.ToString();
        else
        {
            // Native goto POISON_POINT/STATIC enters after their chance checks:
            // exactly one lottery, followed only by the existing status owner.
            condition=SourceContactRules067.SporeCondition(random.Next16());
            if(condition==PrimaryStatusCondition.None)reason="ChanceFailed";
            else
            {
                var effect=ApplyNonvolatileStatus067(target,actor,condition.Value,ref random,"Contact");
                applied=effect;reason=effect.Applied?"Applied":effect.Failure.ToString();
            }
        }
        return new(actor,target,SourceContactRules067.EffectSpore,user.Hp,user.Hp,reason,condition,applied,before,random.Capture());
    }

    private ContactReaction067 ApplyContactStatus067(int actor,int target,MoveId move,bool damaged,SourceContactRules067.StatusRule rule,bool unable,ref Sfc32Random random)
    {
        var user=_participants[actor];var defender=_participants[target];var before=random.Capture();
        var condition=Enum.Parse<PrimaryStatusCondition>(rule.Status);string? reason=null;StatusApplicationResult? applied=null;
        bool chance=true;
        if(rule.DrawBeforeEligibility)chance=((100u*random.Next16())>>16)>=100-rule.Chance;
        if(!chance)reason="ChanceFailed";
        else if(user.Hp==0)reason="UserFainted";
        else if(unable)reason="UnableToMove";
        else if(!damaged)reason="NoDamage";
        else
        {
            var types=user.Types;
            bool immunity=StatusImmunity067(actor,condition);
            var failure=user.Status.CheckApplication(condition,types[0],types.Count>1?types[1]:null,immunity);
            // Flame Body checks contact before status eligibility; Static/Poison
            // Point do the reverse. Neither ShieldDust nor CovertCloak blocks it.
            if(!rule.DrawBeforeEligibility)reason=AvoidsContact067(actor,move);
            if(reason is null&&failure!=StatusApplicationFailure.None)reason=failure.ToString();
            if(reason is null)reason=AvoidsContact067(actor,move);
            if(reason is null&&!rule.DrawBeforeEligibility&&((100u*random.Next16())>>16)<100-rule.Chance)reason="ChanceFailed";
            if(reason is null)
            {
                applied=ApplyNonvolatileStatus067(target,actor,condition,ref random,"Contact");
                reason="Applied";
            }
        }
        return new(actor,target,defender.Pokemon.AbilityId,user.Hp,user.Hp,reason,condition,applied,before,random.Capture());
    }

    private ActionResult CompleteContactPhase067(ActionResult result,bool player,ref Sfc32Random random)
    {
        if(result.Bide is not null||result.ContactReactions is not null||result.Move is not{} move)return result;
        int actor=player?_attackerIndex:_defenderIndex,target=player?_defenderIndex:_attackerIndex;
        if(BattleSourceRules.Target(move) is "TARGET_USER" or "TARGET_USER_AND_ALLY")target=actor;
        // Damaging hits process the phase before Spin cleanup/recoil. This path
        // covers cancellation, misses, immunity and status scripts, including
        // their otherwise invisible Static/PoisonPoint RNG draws.
        IEnumerable<int> targets=result.Executed&&result.PrimaryStatTargets is{} group?group.Select(r=>r.Target).OrderBy(id=>id==target?-1:id):[target];
        var reactions=new List<ContactReaction067>();
        foreach(int id in targets)
        {
            var hp=_participants[id].Hp;
            var reaction=ApplyContactReaction067(actor,id,move,hp,hp,ref random,!result.Executed||result.BlockedByProtection||result.Protection is{Success:false});
            if(reaction is not null)reactions.Add(reaction);
        }
        return reactions.Count>0?result with{ContactReactions=reactions.AsReadOnly()}:result;
    }
}
