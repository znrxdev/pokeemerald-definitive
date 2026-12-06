using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class WaterEncounter002Tests
{
    // Acceptance gaps recorded explicitly. These are not substituted moves,
    // defaults or source-equivalence assertions.
    private static readonly HashSet<int> PendingMechanics=[];
    private static JsonDocument Oracle()=>JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory,"Corpus/water-encounter-oracles002-v2.json")));
    private static Sfc32State State(JsonElement row)
    {
        var v=row.EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
        return new(v[0],v[1],v[2],v[3],v[4]);
    }
    private static PartyPokemon Lead()
    {
        var random=new Sfc32Random(1);
        return CampaignBattleRules066.Create(SpeciesId.Mudkip,5,ref random);
    }
    public static IEnumerable<object[]> Vectors()
    {
        using var doc=Oracle();
        foreach(var vector in doc.RootElement.GetProperty("Vectors").EnumerateArray())
            yield return [vector.GetRawText()];
    }

    [Theory,MemberData(nameof(Vectors))]
    public void WaterVectorsEitherMatchNativeGenerationOrRejectKnownUnimplementedMovesAtomically(string json)
    {
        using var doc=JsonDocument.Parse(json);
        var v=doc.RootElement;
        string map=v.GetProperty("Map").GetString()!;
        int behavior=map=="MAP_ROUTE103"?21:16;
        var state=ApplicationGameState.Empty(v.GetProperty("Seed").GetUInt32());
        var field=new LandWildEncounter067(state);
        var lead=Lead();
        Assert.Equal(State(v.GetProperty("Initial")),state.RandomState);
        for(int i=0;i<4;i++)Assert.Equal(WildStepStatus.Immunity,field.Step(map,behavior,lead,surfing:true).Status);
        Assert.Equal(State(v.GetProperty("Initial")),state.RandomState);
        for(int i=1;i<v.GetProperty("Attempts").GetInt32();i++)
            Assert.Equal(WildStepStatus.NoEncounter,field.Step(map,behavior,lead,surfing:true).Status);
        var result=field.Step(map,behavior,lead,surfing:true);
        var expectedMoves=v.GetProperty("Moves").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
        if(expectedMoves.Any(PendingMechanics.Contains))
        {
            Assert.Equal(WildStepStatus.Unsupported,result.Status);
            Assert.Contains("Selected source encounter is not executable",result.Reason);
            Assert.Equal(State(v.GetProperty("Before")),result.Before);
            Assert.Equal(result.Before,result.After);
            Assert.Null(result.Opponent);
            Assert.Equal(4,field.ImmunitySteps);
            Assert.Equal(result,field.Step(map,behavior,lead,surfing:true));
            return;
        }
        Assert.Equal(WildStepStatus.Encountered,result.Status);
        Assert.Equal(State(v.GetProperty("Before")),result.Before);
        Assert.Equal(State(v.GetProperty("After")),result.After);
        Assert.Equal(result.After,state.RandomState);
        Assert.Null(result.TileRoll);
        Assert.Equal(v.GetProperty("RateRoll").GetInt32(),result.RateRoll);
        Assert.Equal(v.GetProperty("SlotRoll").GetInt32(),result.SlotRoll);
        Assert.Equal(v.GetProperty("Slot").GetInt32(),result.Slot);
        var mon=Assert.IsType<PartyPokemon>(result.Opponent);
        Assert.Equal(v.GetProperty("Species").GetUInt16(),(ushort)mon.Pokemon.Species);
        Assert.Equal(v.GetProperty("Level").GetByte(),mon.Pokemon.Level);
        Assert.Equal(v.GetProperty("Personality").GetUInt32(),mon.Personality);
        Assert.Equal(v.GetProperty("Nature").GetByte(),(byte)mon.Pokemon.Nature);
        Assert.Equal(v.GetProperty("Ability").GetUInt16(),mon.Pokemon.AbilityId);
        Assert.Equal(v.GetProperty("HeldItem").GetUInt16(),mon.HeldItem is {} item?(ushort)item:(ushort)0);
        var iv=mon.Pokemon.IVs;
        Assert.Equal(v.GetProperty("IVs").EnumerateArray().Select(x=>x.GetByte()),
            new[]{iv.Hp,iv.Attack,iv.Defense,iv.Speed,iv.SpecialAttack,iv.SpecialDefense});
        var stats=mon.Pokemon.CalculateStats();
        Assert.Equal(v.GetProperty("Stats").EnumerateArray().Select(x=>x.GetUInt16()),
            new[]{stats.Hp,stats.Attack,stats.Defense,stats.Speed,stats.SpecialAttack,stats.SpecialDefense});
        Assert.Equal(expectedMoves,mon.Moves.Select(m=>m.MoveId));
        Assert.All(mon.Moves,m=>Assert.Equal(m.MaxPp,m.CurrentPp));
        Assert.False(mon.IsFainted);
        Assert.Equal(mon.MaxHp,mon.CurrentHp);
        Assert.Equal(0,field.ImmunitySteps);
        var next=field.CurrentRandom;
        Assert.Equal(v.GetProperty("Next32").GetUInt32(),next.Next32());
        Assert.Equal(result.After,state.RandomState); // Inspecting a copy cannot consume Application RNG.
    }

    [Theory]
    [InlineData(183,5,35)]
    [InlineData(118,20,30)]
    [InlineData(72,5,35)]
    [InlineData(278,10,30)]
    [InlineData(279,25,30)]
    public void EveryOriginalWaterSlotLevelHasAnExplicitExecutableOrRestrictedProfile(
        ushort species,byte min,byte max)
    {
        for(byte level=min;level<=max;level++)
        {
            var random=new Sfc32Random((uint)(species*100+level));
            var before=random.Capture();
            var moves=SourceProgressionRules067.Learnset((SpeciesId)species).Where(m=>m.Level<=level)
                .Select(m=>(int)m.Move).Distinct().TakeLast(4).ToArray();
            if(moves.Any(PendingMechanics.Contains))
            {
                Assert.Throws<NotSupportedException>(()=>SourceProgressionRules067.CreateOrdinaryWild((SpeciesId)species,level,ref random));
                Assert.Equal(before,random.Capture());
                continue;
            }
            var member=SourceProgressionRules067.CreateOrdinaryWild((SpeciesId)species,level,ref random);
            Assert.InRange(member.Moves.Count,1,4);
            var owner=ApplicationGameState.Empty(20);
            owner.Party.SetSlot(0,Lead());owner.Party.SelectActive(0);
            var battle=new EncounterBattleSession067("water-profile",owner,member,new(0,0));
            Assert.Same(owner.Party,battle.Party);
            Assert.Equal(member.Personality,battle.OpponentPersonality);
            Assert.Equal(EncounterOutcome.Active,battle.Outcome);
        }
    }

    [Theory]
    [InlineData("MAP_ROUTE102",0,true)]
    [InlineData("MAP_ROUTE101",16,true)]
    [InlineData("MAP_ROUTE103",21,false)]
    public void InvalidTerrainMapOrTravelModeDoesNotRollAnEncounter(string map,int behavior,bool surfing)
    {
        var owner=ApplicationGameState.Empty(3);var field=new LandWildEncounter067(owner);var lead=Lead();
        for(int i=0;i<4;i++)field.Step(map,behavior,lead,surfing:surfing);
        var before=owner.RandomState;
        for(int i=0;i<20;i++)Assert.Equal(WildStepStatus.NoEncounter,field.Step(map,behavior,lead,surfing:surfing).Status);
        Assert.Equal(before,owner.RandomState);
    }

    [Fact]
    public void RejectedLeadModifierIsAtomicInWaterAndPreservesTheImmunityCounter()
    {
        var owner=ApplicationGameState.Empty(8);var field=new LandWildEncounter067(owner);
        var before=owner.RandomState;
        var result=field.Step("MAP_ROUTE102",16,Lead() with{HeldItem=ItemId.WhiteHerb},surfing:true);
        Assert.Equal(WildStepStatus.Unsupported,result.Status);
        Assert.Equal(before,owner.RandomState);Assert.Equal(0,field.ImmunitySteps);
    }

    [Fact]
    public void RepelCommitsOnlyTheSourceRateSlotAndLevelPrefix()
    {
        using var corpus=Oracle();
        var v=corpus.RootElement.GetProperty("Vectors").EnumerateArray().First();
        var state=ApplicationGameState.Empty(v.GetProperty("Seed").GetUInt32());
        var field=new LandWildEncounter067(state);var lead=Lead();
        for(int i=0;i<4;i++)field.Step("MAP_ROUTE102",16,lead,surfing:true);
        for(int i=1;i<v.GetProperty("Attempts").GetInt32();i++)field.Step("MAP_ROUTE102",16,lead,surfing:true);
        var highLead=lead with{Pokemon=lead.Pokemon with{Level=100,Experience=ExperienceTables.MediumSlow(100)}};
        var result=field.Step("MAP_ROUTE102",16,highLead,repelSteps:1,surfing:true);
        Assert.Equal(WildStepStatus.NoEncounter,result.Status);
        Assert.Equal("Repel prevented a lower-level encounter",result.Reason);
        // Three draws before PID, IV and held-item creation. The independent
        // source vector supplies the pre-check words, not a candidate result.
        var before=State(v.GetProperty("Before"));
        var expected=before;
        for(int i=0;i<3;i++)
        {
            unchecked
            {
                uint value=expected.A+expected.B+expected.Counter;
                expected=new(expected.B^(expected.B>>9),expected.C*9,
                    value+((expected.C<<21)|(expected.C>>11)),expected.Counter+1,1);
            }
        }
        Assert.Equal(expected,state.RandomState);
        Assert.Null(result.Opponent);
    }

    [Theory]
    [InlineData(1u, 0, 72)]
    [InlineData(3u, 1, 183)]
    public void AuthoredWaterUsesOrderedSlotsAndOnlyRollsWhileSurfing(uint seed, int slot, ushort species)
    {
        const string map = "MAP_TEST_NATIVE_POND";
        WorldEncounterTable land = new(180, [new(SpeciesId.Poochyena, 4, 5, 100)]);
        WorldEncounterTable water = new(180, [new((SpeciesId)72, 5, 7, 90), new((SpeciesId)183, 8, 9, 10)]);
        var field = new LandWildEncounter067(ApplicationGameState.Empty(seed));
        var lead = Lead();
        var before = field.RandomState;
        for (int step = 0; step < 4; step++)
            Assert.Equal(WildStepStatus.Immunity, field.Step(map, 16, lead, surfing: true, authoredWater: water).Status);

        Assert.Equal(WildStepStatus.NoEncounter, field.Step(map, 16, lead, authoredLand: land, authoredWater: water).Status);
        Assert.Equal(WildStepStatus.NoEncounter, field.Step(map, 2, lead, surfing: true, authoredLand: land, authoredWater: water).Status);
        Assert.Equal(WildStepStatus.NoEncounter, field.Step(map, 16, lead, authoredLand: land, authoredWater: water).Status);
        Assert.Equal(before, field.RandomState);

        var result = field.Step(map, 16, lead, surfing: true, authoredLand: land, authoredWater: water);
        Assert.Equal(WildStepStatus.Encountered, result.Status);
        Assert.Equal(slot, result.Slot);
        Assert.Equal((SpeciesId)species, result.Opponent!.Pokemon.Species);
    }

    [Theory]
    [InlineData(5u, SourceTruantRules.VitalSpirit, 7, 24u)]
    [InlineData(6u, SourceTruantRules.VitalSpirit, 6, 24u)]
    [InlineData(6u, SourceTruantRules.Truant, 7, 23u)]
    public void LeadAbilityAffectsTheLevelRollOnlyForVitalSpirit(uint seed, ushort ability, byte level, uint counter)
    {
        const string map = "MAP_TEST_NATIVE_POND";
        WorldEncounterTable water = new(180, [new((SpeciesId)72, 5, 7, 100)]);
        var field = new LandWildEncounter067(ApplicationGameState.Empty(seed));
        var lead = Lead();
        lead = lead with { Pokemon = lead.Pokemon with { AbilityId = ability } };
        for (int step = 0; step < 4; step++)
            Assert.Equal(WildStepStatus.Immunity, field.Step(map, 16, lead, surfing: true, authoredWater: water).Status);

        var encounter = field.Step(map, 16, lead, surfing: true, authoredWater: water);
        Assert.Equal(WildStepStatus.Encountered, encounter.Status);
        Assert.Equal(level, encounter.Opponent!.Pokemon.Level);
        Assert.Equal(counter, encounter.After.Counter);
    }
}
