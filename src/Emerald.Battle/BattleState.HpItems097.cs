using Emerald.Core;
namespace Emerald.Battle;

public sealed record HpItemEvent097(int Actor,ItemId Item,string Timing,ushort HpBefore,ushort HpAfter);
public sealed partial class BattleState
{
    private sealed record HpItemRule108(ItemId Id,int Parameter,bool Percentage);
    private sealed record HpItemProfile097(int Schema,int ThresholdDivisor,ushort Klutz,ushort Ripen,ushort Unnerve,ushort AsOneIce,ushort AsOneShadow,HpItemRule108[] Items,bool RipenAfterTruncation,bool ZeroHealsOne);
    private static readonly HpItemProfile097 HpItems097=LoadHpItems097();
    private static readonly IReadOnlyDictionary<ItemId,HpItemRule108> HpItemRules108=HpItems097.Items.ToDictionary(p=>p.Id);
    private static HpItemProfile097 LoadHpItems097()
    {
        using var stream=typeof(BattleState).Assembly.GetManifestResourceStream("Emerald.Battle.Data.hp-items-108.json")!;
        var d=System.Text.Json.JsonSerializer.Deserialize<HpItemProfile097>(stream)!;
        if(d.Schema!=2||d.ThresholdDivisor!=2||d.Klutz!=103||d.Ripen!=247||d.Unnerve!=127||d.AsOneIce!=266||d.AsOneShadow!=267||!d.RipenAfterTruncation||!d.ZeroHealsOne
            ||d.Items is null||d.Items.Length!=2||d.Items.Count(i=>i is{Id:ItemId.OranBerry,Parameter:10,Percentage:false})!=1||d.Items.Count(i=>i is{Id:ItemId.SitrusBerry,Parameter:25,Percentage:true})!=1)throw new InvalidDataException("Unreviewed HP berry profile.");return d;
    }
    private readonly List<HpItemEvent097> _hpItemEvents097=[];
    public IReadOnlyList<HpItemEvent097> HpItemEvents097=>_hpItemEvents097.AsReadOnly();
    internal static int HpBerryBaseRecovery108(ItemId item,int maximumHp)
    {
        var rule=HpItemRules108[item];
        return rule.Percentage?maximumHp*rule.Parameter/100:rule.Parameter;
    }
    private void PreflightHpItems097(IReadOnlyList<BattleParticipant067> members)
    {
        var holders=Enumerable.Range(0,members.Count).Where(id=>members[id].Hp>0&&members[id].HeldItem is{} item&&HpItemRules108.ContainsKey(item)).ToArray();
        if(holders.Length==0)return;
        // Consumption companions apply to the holder or its donating ally,
        // never to an unrelated opponent with the same ability.
        if(members.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==256)
            ||holders.Any(id=>members[id].Pokemon.AbilityId is 139 or 167 or 291
                ||members.Count==4&&members[id^2].Hp>0&&members[id^2].Pokemon.AbilityId==180&&members[id^2].HeldItem is not null))
            throw new NotSupportedException("HP berry consumption/suppression reaction requires source review; no state committed.");
    }
    private HpItemRule108? ActivatableHpItem097(int actor)
    {
        var p=_participants[actor];
        if(p.HeldItem is not{} item||!HpItemRules108.TryGetValue(item,out var rule)||p.Hp==0||!SourceEntryItemRules067.Active(p.Pokemon.AbilityId)||p.Hp>p.Pokemon.CalculateStats().Hp/HpItems097.ThresholdDivisor)return null;
        if(_participants.Where((m,id)=>(id&1)!=(actor&1)&&m.Hp>0).Any(m=>new[]{HpItems097.Unnerve,HpItems097.AsOneIce,HpItems097.AsOneShadow}.Contains(m.Pokemon.AbilityId)))return null;
        return rule;
    }
    private HpItemEvent097? ResolveHpItem097(int actor,string timing)
    {
        var rule=ActivatableHpItem097(actor);if(rule is null)return null;
        var p=_participants[actor];var item=p.HeldItem!.Value;
        ushort before=p.Hp;
        int heal=HpBerryBaseRecovery108(item,p.Pokemon.CalculateStats().Hp);
        if(p.Pokemon.AbilityId==HpItems097.Ripen)heal*=2;
        heal=Math.Max(1,heal);
        p.Hp=checked((ushort)Math.Min(p.Pokemon.CalculateStats().Hp,p.Hp+heal));
        p.HeldItem=null;
        var result=new HpItemEvent097(actor,item,timing,before,p.Hp);_hpItemEvents097.Add(result);return result;
    }
    private void ResolveHpItems097(IEnumerable<int> order,string timing)
    {foreach(int id in order)ResolveHpItem097(id,timing);}
}
