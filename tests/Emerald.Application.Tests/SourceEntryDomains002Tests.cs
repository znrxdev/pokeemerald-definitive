using System.Text.Json;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceEntryDomains002Tests
{
    private static Dictionary<string,int[]> Domains(string variable="VAR_STORY",params int[] values)=>new(){{variable,values.Length==0?[0,2]:values}};
    private static string Fixture(string source)
    {
        string root=Path.Combine(Path.GetTempPath(),"EntryDomains002",Guid.NewGuid().ToString("N"));
        string folder=Path.Combine(root,"data/maps/LittlerootTown");Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,"scripts.inc"),source);
        folder=Path.Combine(root,"asm/macros");Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,"event.inc"),".macro switch var:req\n copyvar VAR_0x8000, \\var\n.endm\n.macro case condition:req, dest:req\n compare VAR_0x8000, \\condition\n goto_if_eq \\dest\n.endm\n");
        return root;
    }
    private static UnifiedSourceProgram Compile(string text,IReadOnlyDictionary<string,int[]>? domains=null)=>
        NativeSourceScriptCompiler.Compile("Entry",Fixture(text),entryDomains:domains??Domains());
    private static EventContentCatalog Catalog(UnifiedSourceProgram program)=>new(new(1,[new("Entry",DataDrivenEventProgramCodec.FromCompiled(program),null)],[],new('a',64)),movementEnabled:true);
    private static EventScriptExecutor Execute(UnifiedSourceProgram program,WorldState world)
    {
        var allowed=Catalog(program).GetExecutable("Entry",world);
        var executor=new EventScriptExecutor(allowed.Operations,"domain-test");
        foreach(var pair in world.Vars)executor.Context.Vars[pair.Key]=pair.Value;
        foreach(string flag in world.Flags)executor.Context.Flags.Add(flag);
        executor.RunUntilSuspendedOrComplete(()=>null,world);
        return executor;
    }

    [Theory][InlineData(0,false)][InlineData(2,true)]
    public void MixedSwitchDomainKeepsOriginalScratchComparisonsAndBothEarlyPaths(int state,bool returned)
    {
        var program=Compile("Entry::\n switch VAR_STORY\n case 2, Returning\n case 3, Later\n case 8, Later\n setflag FLAG_OPENING\n setvar VAR_STORY, 1\n delay 1\n end\nReturning::\n setflag FLAG_RETURNING\n end\nLater::\n unimplemented_late_reward\n end\n");
        Assert.True(program.IsSupported,string.Join(',',program.UnsupportedCommands));
        var data=DataDrivenEventProgramCodec.FromCompiled(program);Assert.Equal(4,data.SchemaVersion);
        Assert.Equal("control-flow-entry-domains-v1",data.Backend);Assert.Null(data.EntryConditions);
        Assert.Equal(new[]{0,2},data.EntryDomains!["VAR_STORY"]);
        Assert.Contains(program.Operations,op=>op.Code==EventOpCode.CopyVar&&op.Argument=="VAR_0x8000"&&op.Target=="VAR_STORY");
        Assert.Equal(3,program.Operations.Count(op=>op.Code==EventOpCode.Compare&&op.Argument=="VAR_0x8000"));
        var world=new WorldState("UNIT",0,0);world.SetVar("VAR_STORY",state);
        var executor=Execute(program,world);
        Assert.Equal(state,world.GetVar("VAR_0x8000"));
        Assert.Equal(returned,world.HasFlag("FLAG_RETURNING"));Assert.Equal(!returned,world.HasFlag("FLAG_OPENING"));
        if(!returned)
        {
            Assert.Equal(1,world.GetVar("VAR_STORY"));
            Assert.Throws<NotSupportedException>(()=>Catalog(program).GetExecutable("Entry",world)); // a NEW execution is rejected
            for(int i=0;i<4&&executor.Context.Phase!=WorldEventPhase.Completed;i++)executor.RunUntilSuspendedOrComplete(()=>null,world);
        }
        Assert.Equal(WorldEventPhase.Completed,executor.Context.Phase); // existing execution does not recheck its entry guard
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void PruningKeepsTheComparisonObservableToASubsequentBranch(bool useCase)
    {
        string source=useCase?" switch VAR_STORY\n case 99, Bad\n":" goto_if_eq VAR_STORY, 99, Bad\n";
        var program=Compile("Entry::\n"+source+" goto_if_ne Good\nBad::\n setflag FLAG_BAD\n end\nGood::\n setflag FLAG_GOOD\n end\n");
        Assert.True(program.IsSupported);var world=new WorldState("UNIT",0,0);
        var executor=Execute(program,world);Assert.Equal(WorldEventPhase.Completed,executor.Context.Phase);
        Assert.True(world.HasFlag("FLAG_GOOD"));Assert.False(world.HasFlag("FLAG_BAD"));Assert.Equal(-1,executor.Context.ComparisonResult);
    }
    [Fact]
    public void SingletonTrueCaseRetainsCopyAndCompareAndCannotReachUnknownFallthrough()
    {
        var program=Compile("Entry::\n switch VAR_STORY\n case 0, Good\n unreachable_reward\n end\nGood::\n setflag FLAG_GOOD\n end\n",Domains("VAR_STORY",0));
        Assert.True(program.IsSupported);var world=new WorldState("UNIT",0,0);var executor=Execute(program,world);
        Assert.True(world.HasFlag("FLAG_GOOD"));Assert.Equal(0,world.GetVar("VAR_0x8000"));Assert.Equal(0,executor.Context.ComparisonResult);
    }
    [Theory][InlineData(" setvar VAR_0x8000, 3\n")][InlineData(" call Writer\n")]
    public void WritesOrCallsInvalidateTheLocalSwitchKnowledge(string between)
    {
        var program=Compile("Entry::\n switch VAR_STORY\n"+between+" case 3, Good\n case 0, Bad\n end\nGood::\n setflag FLAG_GOOD\n end\nBad::\n setflag FLAG_BAD\n end\nWriter::\n setvar VAR_0x8000, 3\n return\n");
        Assert.True(program.IsSupported);var world=new WorldState("UNIT",0,0);Execute(program,world);
        Assert.True(world.HasFlag("FLAG_GOOD"));Assert.False(world.HasFlag("FLAG_BAD"));
    }
    [Theory]
    [InlineData(" compare VAR_STORY, 0\n end\n")]
    [InlineData(" goto_if_eq VAR_STORY, 0, Hidden\n end\nHidden::\n end\n")]
    [InlineData(" call Hidden\n end\nHidden::\n end\n")]
    [InlineData(" goto Hidden\nHidden::\n end\n")]
    [InlineData(" return\n")]
    [InlineData(" special UnknownService\n end\n")]
    [InlineData(" copyvar VAR_OTHER, VAR_STORY\n end\n")]
    public void TerminalMutationProofUsesRawSourceAndRejectsLaterReadsOrControlFlow(string suffix)
    {Assert.Throws<NotSupportedException>(()=>Compile("Entry::\n setvar VAR_STORY, 1\n"+suffix));}

    [Theory]
    [InlineData("switch VAR_OTHER","VAR_0x8000")]
    [InlineData("checkitem ITEM_POTION, 1","VAR_RESULT")]
    [InlineData("removeitem ITEM_POTION, 1","VAR_RESULT")]
    [InlineData("checkplayergender","VAR_RESULT")]
    [InlineData("msgbox AnyText, MSGBOX_YESNO","VAR_RESULT")]
    [InlineData("giveitem ITEM_POTION, 1","VAR_0x8006")]
    [InlineData("specialvar VAR_STORY, AnyQuery","VAR_STORY")]
    [InlineData("special UnknownService","VAR_STORY")]
    [InlineData("callnative UnknownNative","VAR_STORY")]
    public void ImplicitWritesCannotHideBehindDomains(string command,string guarded)
    {Assert.Throws<NotSupportedException>(()=>Compile("Entry::\n "+command+"\n end\n",Domains(guarded,0)));}

    [Fact]
    public void FlagFoldingPreservesTheNativeCheckFlagComparison()
    {
        var program=Compile("Entry::\n goto_if_set FLAG_LATER, Bad\n goto_if_ne Good\nBad::\n setflag FLAG_BAD\n end\nGood::\n setflag FLAG_GOOD\n end\n",Domains("FLAG_LATER",0));
        Assert.True(program.IsSupported);var world=new WorldState("UNIT",0,0);Execute(program,world);
        Assert.True(world.HasFlag("FLAG_GOOD"));Assert.False(world.HasFlag("FLAG_BAD"));
    }
    [Fact]
    public void BothExecutableApisEnforceTheNewGuardAndLegacyJsonStaysUnchanged()
    {
        var program=Compile("Entry::\n setflag FLAG_ACCEPTED\n end\n");var data=DataDrivenEventProgramCodec.FromCompiled(program);
        string folder=Path.Combine(Path.GetTempPath(),"DomainJson002",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
        string path=Path.Combine(folder,"program.json");DataDrivenEventProgramCodec.Write(path,program);
        var read=DataDrivenEventProgramCodec.Read(path);Assert.Equal(new[]{0,2},read.EntryDomains!["VAR_STORY"]);
        Assert.Throws<NotSupportedException>(()=>DataDrivenEventProgramCodec.CreateExecutor(path));
        Assert.Throws<NotSupportedException>(()=>Catalog(program).GetExecutable("Entry"));
        var world=new WorldState("UNIT",0,0);world.SetVar("VAR_STORY",1);
        Assert.Throws<NotSupportedException>(()=>DataDrivenEventProgramCodec.CreateExecutor(path,world:world));
        Assert.Throws<NotSupportedException>(()=>Catalog(program).GetExecutable("Entry",world));Assert.False(world.HasFlag("FLAG_ACCEPTED"));
        world.SetVar("VAR_STORY",2);var direct=DataDrivenEventProgramCodec.CreateExecutor(path,world:world);
        Assert.Equal(2,direct.Context.Vars["VAR_STORY"]);direct.RunUntilSuspendedOrComplete(()=>null,world);
        Assert.True(world.HasFlag("FLAG_ACCEPTED"));
        Assert.Throws<InvalidDataException>(()=>DataDrivenEventProgramCodec.ToCompiled(data with{SchemaVersion=1}));
        Assert.Throws<NotSupportedException>(()=>DataDrivenEventProgramCodec.ToCompiled(data with{Backend="control-flow"}));
        var plain=NativeSourceScriptCompiler.Compile("Entry",Fixture("Entry::\n end\n"));
        string legacy=JsonSerializer.Serialize(DataDrivenEventProgramCodec.FromCompiled(plain),EventContentCatalog.JsonOptions);
        Assert.DoesNotContain("entryDomains",legacy);
    }
    [Fact]
    public void InvalidDomainMetadataCannotUseAnOlderSchemaOrSmuggleActorScratch()
    {
        var data=DataDrivenEventProgramCodec.FromCompiled(Compile("Entry::\n end\n"));
        foreach(var invalid in new[]{new Dictionary<string,int[]>(),Domains("VAR_STORY",-1),Domains("VAR_STORY",65536),
            Domains("VAR_STORY",0,0),Domains("FLAG_X",2),Domains("NOT_A_VAR",0),Domains("VAR_FACING",1),
            new Dictionary<string,int[]>{{"VAR_STORY",[]}},new Dictionary<string,int[]>{{"VAR_STORY",null!}}})
        {
            var failure=Record.Exception(()=>DataDrivenEventProgramCodec.ToCompiled(data with{EntryDomains=invalid}));
            Assert.True(failure is InvalidDataException or NotSupportedException,failure?.ToString()??"Invalid metadata was accepted.");
        }
        Assert.Throws<NotSupportedException>(()=>DataDrivenEventProgramCodec.ToCompiled(data with{EntryConditions=new Dictionary<string,int>{{"VAR_STORY",0}}}));
        Assert.Throws<InvalidDataException>(()=>NativeSourceScriptCompiler.Compile("Entry",Fixture("Entry::\n end\n"),entryConditions:new Dictionary<string,int>{{"VAR_STORY",0}},entryDomains:Domains()));
    }
    [Fact]
    public void AChangedNormalContextMacroCannotBeImportedAsAnUnconditionalNativeNoOp()
    {
        var failure=Assert.Throws<NotSupportedException>(()=>Compile("Entry::\n vsseeker_rematchid TRAINER_NORMAN_1\n end\n"));
        Assert.Contains("reviewed normal script context changed",failure.Message);
    }
    [Fact]
    public void TheNormalContextRematchMarkerIsUnavailableInReducedHostsAndRejectsMalformedOperands()
    {
        var plain=Compile("Entry::\n end\n");
        var data=DataDrivenEventProgramCodec.FromCompiled(plain) with{Operations=[new(EventOpCode.SourceNoOp,"NormalContextRematchScanInactive002",269,Argument2:"TRAINER_NORMAN_1"),new(EventOpCode.End)]};
        var catalog=new EventContentCatalog(new(1,[new("Entry",data,null)],[],new('a',64)));
        Assert.Throws<NotSupportedException>(()=>catalog.GetExecutable("Entry",new("UNIT",0,0)));
        Assert.Throws<InvalidDataException>(()=>DataDrivenEventProgramCodec.ToCompiled(data with{Operations=[new(EventOpCode.SourceNoOp,"NormalContextRematchScanInactive002",70000,Argument2:"TRAINER_NORMAN_1"),new(EventOpCode.End)]}));
        Assert.Throws<InvalidDataException>(()=>DataDrivenEventProgramCodec.ToCompiled(data with{Operations=[new(EventOpCode.SourceNoOp,"NormalContextRematchScanInactive002",269,Argument2:"UNKNOWN"),new(EventOpCode.End)]}));
    }
}
