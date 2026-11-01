using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;

public sealed class ActiveCapture067Tests
{
    private static PersistentPokemon Mon(SpeciesId id,byte level,byte ability=0)=>new(id,level,ExperienceTables.MediumSlow(level),NatureId.Hardy,IndividualValues.Max,new(0,0,0,0,0,0),ability);
    private static Sfc32State State(JsonElement json)=>new(json[0].GetUInt32(),json[1].GetUInt32(),json[2].GetUInt32(),json[3].GetUInt32(),json[4].GetUInt32());
    [Fact]
    public void ActiveCaptureMatchesIndependentReviewedSourceFormulaAndEveryRngDraw()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"fixtures/active-capture-067.json")));
        int critical=0,fourChecks=0;
        foreach(var row in fixture.RootElement.GetProperty("capture").EnumerateArray())
        {
            var rng=new Sfc32Random(row.GetProperty("seed").GetUInt32());var expected=row.GetProperty("expected");
            var result=CaptureMechanics.AttemptActive(Mon((SpeciesId)row.GetProperty("species").GetUInt16(),row.GetProperty("level").GetByte()),row.GetProperty("hp").GetUInt16(),new((PrimaryStatusCondition)row.GetProperty("status").GetByte()),(ItemId)row.GetProperty("ball").GetUInt16(),new(row.GetProperty("badges").GetInt32(),row.GetProperty("caught").GetInt32(),row.GetProperty("charm").GetBoolean(),row.GetProperty("owned").GetBoolean()),ref rng);
            Assert.True(result.Eligible);Assert.Equal(expected.GetProperty("odds").GetUInt32(),result.Odds);
            Assert.Equal(expected.GetProperty("threshold").GetUInt32(),result.ShakeThreshold);Assert.Equal(expected.GetProperty("checks").GetByte(),result.Checks);
            Assert.Equal(expected.GetProperty("success").GetBoolean(),result.Success);Assert.Equal(expected.GetProperty("critical").GetBoolean(),result.CriticalRoll);
            Assert.Equal(expected.GetProperty("animation").GetBoolean(),result.CriticalAnimation);
            Assert.Equal(State(expected.GetProperty("before")),result.Before);Assert.Equal(State(expected.GetProperty("after")),result.After);Assert.Equal(result.After,rng.Capture());
            if(result.CriticalRoll&&result.Success)critical++;if(result.Checks==4)fourChecks++;
        }
        Assert.True(critical>0);Assert.True(fourChecks>0);
    }

    [Fact]
    public void EscapeUsesRawSourceSpeedLowByteComparisonAndByteOverflow()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"fixtures/active-capture-067.json")));
        var battle=new BattleState(Mon(SpeciesId.Nosepass,5),Mon(SpeciesId.Zigzagoon,100),[MoveId.Tackle]);
        Assert.Equal(9,battle.Player.CalculateStats().Speed);Assert.Equal(156,battle.Opponent.CalculateStats().Speed);
        foreach(var row in fixture.RootElement.GetProperty("escape").EnumerateArray())
        {
            var rng=new Sfc32Random(row.GetProperty("seed").GetUInt32());var result=EscapeMechanics.Attempt(battle,row.GetProperty("attempts").GetInt32(),true,ref rng);
            Assert.Equal(row.GetProperty("threshold").GetByte(),result.Threshold);Assert.Equal(row.GetProperty("sample").GetByte(),result.Sample);
            Assert.Equal(row.GetProperty("success").GetBoolean(),result.Success);Assert.Equal(row.GetProperty("nextAttempts").GetInt32(),result.Attempts);
            Assert.Equal(State(row.GetProperty("before")),result.Before);Assert.Equal(State(row.GetProperty("after")),result.After);
        }
    }

    [Fact]
    public void InvalidHpUnsupportedBallAndInvalidContextConsumeNoCaptureRng()
    {
        var wild=Mon(SpeciesId.Mudkip,10);var rng=new Sfc32Random(67);var before=rng.Capture();
        Assert.False(CaptureMechanics.AttemptActive(wild,0,default,ItemId.MasterBall,new(0,0),ref rng).Eligible);
        Assert.False(CaptureMechanics.AttemptActive(wild,10,default,ItemId.RepeatBall,new(0,0),ref rng).Eligible);
        Assert.Throws<ArgumentOutOfRangeException>(()=>CaptureMechanics.AttemptActive(wild,10,default,ItemId.PokeBall,new(9,0),ref rng));
        Assert.Equal(before,rng.Capture());
    }

    [Fact]
    public void RunAwayAndForbiddenEscapeHaveNoRandomDraws()
    {
        var battle=new BattleState(Mon(SpeciesId.Nosepass,5,(byte)BattleConfiguration067.Ability("ABILITY_RUN_AWAY")),Mon(SpeciesId.Zigzagoon,100),[MoveId.Tackle]);
        var rng=new Sfc32Random(67);var before=rng.Capture();
        var prohibited=EscapeMechanics.Attempt(battle,0,false,ref rng);Assert.False(prohibited.Success);Assert.False(prohibited.ConsumedTurn);
        var allowed=EscapeMechanics.Attempt(battle,0,true,ref rng);Assert.True(allowed.Success);Assert.Equal(0,allowed.Attempts);Assert.Equal(before,rng.Capture());
    }
}
