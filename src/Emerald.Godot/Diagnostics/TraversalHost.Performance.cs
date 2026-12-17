using System.Diagnostics;
using System.Text.Json;
using Godot;

/// <summary>Opt-in, private component measurements. Inactive in ordinary gameplay.</summary>
public partial class TraversalHost
{
    private bool? _performanceEnabled;
    private bool PerformanceEnabled=>_performanceEnabled??=OS.GetCmdlineUserArgs().Contains("--performance103");
    private readonly record struct PerfFrame(double DeltaMs,double VisualMs,double ProcessMs,
        double PhysicsMs,double RenderCpuMs,double WorldGpuMs,double WindowGpuMs,double DrawCalls,long Allocated);
    private readonly List<PerfFrame> _perfFrames=new();
    private readonly List<double> _perfLogic=new(),_perfAtlas=new();
    private readonly List<object> _perfStages=new();
    private int _perfStage=-1,_perfAge,_perfFrameCount;
    private long _perfAllocation,_perfUploads;
    private int[] _perfGc=[];
    private double _perfCpu;
    private bool _perfRecording,_perfRight=true,_perfNoUpload;
    private Key? _perfHeld;
    private object? _perfInitial;
    private long _perfFirstTick;
    private int _perfSteps;
    private double _perfRenderCpu,_perfWorldGpu,_perfWindowGpu,_perfDrawCalls;
    private bool _perfGpu;
    private long _perfLastFrame;
    private const int PerfWarmup=180,PerfMeasure=240;

    private AmbientMapAnimation? PerfAmbient=>_nodes[_session.Snapshot.Map].GetNodeOrNull<AmbientMapAnimation>("AmbientAnimation136");
    private object PerfDomain()=>new
    {
        World=_session.Snapshot,_session.GameState.RandomState,_session.GameState.PlayerIdentity,
        Party=_session.Party.Snapshot(),Inventory=_session.GameState.Inventory.Snapshot(),Money=_session.GameState.Wallet.Money,
        Actors=_session.Actors
    };
    private void PerformanceKey(Key logical,bool pressed)
    {
        Key physical=ProductControls.Physical(_productBindings,logical);
        using var key=new InputEventKey{PhysicalKeycode=physical,Keycode=physical,Pressed=pressed};
        Input.ParseInputEvent(key);Input.FlushBufferedEvents();
    }
    private void PerformanceDirection(Key? direction)
    {
        if(_perfHeld==direction)return;
        if(_perfHeld is {} prior)PerformanceKey(prior,false);
        if(direction is {} next)PerformanceKey(next,true);
        _perfHeld=direction;
    }
    private bool DrivePerformance()
    {
        if(_perfStage==3)return true;
        var world=_session.Snapshot;
        if(_perfStage<0)
        {
            if(world.Map is not("MAP_LITTLEROOT_TOWN" or "MAP_PETALBURG_CITY")||_session.SaveBlockedReason is not null)return false;
            if(!_normalCampaign||_evidence is null||!OS.GetCmdlineUserArgs().Any(a=>a.StartsWith("--save-dir=")))
                throw new InvalidOperationException("Performance review requires a private normal Continue.");
            Directory.CreateDirectory(_evidence);
            Engine.MaxFps=0;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            _perfGpu=OS.GetCmdlineUserArgs().Contains("--performance-gpu103");
            if(_perfGpu)
            {
                RenderingServer.ViewportSetMeasureRenderTime(_viewport.GetViewportRid(),true);
                RenderingServer.ViewportSetMeasureRenderTime(GetTree().Root.GetViewportRid(),true);
            }
            _perfFrames.Capacity=65536;_perfLogic.Capacity=PerfMeasure;_perfAtlas.Capacity=PerfMeasure;
            _perfNoUpload=OS.GetCmdlineUserArgs().Contains("--performance-no-upload103");
            if(PerfAmbient is {} ambient)ambient.SuppressUpload=_perfNoUpload;
            _perfInitial=PerfDomain();_perfFirstTick=world.Tick;
            _perfStage=0;
        }
        if(_perfAge==PerfWarmup)
        {
            _perfFrames.Clear();_perfLogic.Clear();_perfAtlas.Clear();
            _perfAllocation=GC.GetTotalAllocatedBytes(false);
            _perfGc=Enumerable.Range(0,3).Select(GC.CollectionCount).ToArray();
            using var process=Process.GetCurrentProcess();_perfCpu=process.TotalProcessorTime.TotalMilliseconds;
            _perfUploads=PerfAmbient?.UploadedFrames??0;
            _perfSteps=world.CompletedSteps;_perfRecording=true;
        }
        if(_perfAge==PerfWarmup+PerfMeasure)
        {
            _perfRecording=false;
            if(_perfFrames.Count<10)throw new InvalidOperationException("Performance sample empty.");
            if(_perfStage>0&&world.CompletedSteps-_perfSteps<10)
                throw new InvalidOperationException("Performance corridor did not produce real steps.");
            using var process=Process.GetCurrentProcess();
            long allocatedBytes=GC.GetTotalAllocatedBytes(false)-_perfAllocation;
            var collections=Enumerable.Range(0,3).Select(i=>GC.CollectionCount(i)-_perfGc[i]).ToArray();
            _perfStages.Add(new {Mode=new[]{"idle","walk","run"}[_perfStage],
                Frames=_perfFrames.ToArray(),LogicMs=_perfLogic.ToArray(),AtlasMs=_perfAtlas.ToArray(),
                AllocatedBytes=allocatedBytes,Collections=collections,
                CpuMs=process.TotalProcessorTime.TotalMilliseconds-_perfCpu,
                TextureUploads=(PerfAmbient?.UploadedFrames??0)-_perfUploads,
                World=world,Domain=PerfDomain()});
            _perfStage++;_perfAge=0;
            if(_perfStage==3)
            {
                PerformanceDirection(null);PerformanceKey(Key.X,false);
                FinishPerformance();return true;
            }
            if(_perfStage==2)PerformanceKey(Key.X,true);
        }
        if(_perfStage==0)PerformanceDirection(null);
        else
        {
            int left=world.Map=="MAP_LITTLEROOT_TOWN"?10:13,right=world.Map=="MAP_LITTLEROOT_TOWN"?14:17;
            if(world.X>=right)_perfRight=false;
            else if(world.X<=left)_perfRight=true;
            PerformanceDirection(_perfRight?Key.Right:Key.Left);
        }
        _perfAge++;
        return false;
    }
    private void RecordLogic(long start)
    {
        if(_perfRecording)_perfLogic.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
    private void RecordAtlas(long start)
    {
        if(_perfRecording)_perfAtlas.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
    private void RecordFrame(double delta,long start)
    {
        long now=Stopwatch.GetTimestamp();
        if(_perfLastFrame!=0)delta=Stopwatch.GetElapsedTime(_perfLastFrame,now).TotalSeconds;
        _perfLastFrame=now;
        if(!_perfRecording)return;
        if(_perfFrames.Count==0||++_perfFrameCount%64==0)
        {
            _perfRenderCpu=_perfGpu?RenderingServer.GetFrameSetupTimeCpu()+
                RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewport.GetViewportRid())+
                RenderingServer.ViewportGetMeasuredRenderTimeCpu(GetTree().Root.GetViewportRid()):0;
            _perfWorldGpu=_perfGpu?RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport.GetViewportRid()):0;
            _perfWindowGpu=_perfGpu?RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetTree().Root.GetViewportRid()):0;
            _perfDrawCalls=Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        }
        if(_perfFrames.Count>=120000)throw new InvalidOperationException("Private performance sample budget exhausted.");
        _perfFrames.Add(new(delta*1000,Stopwatch.GetElapsedTime(start).TotalMilliseconds,
            Performance.GetMonitor(Performance.Monitor.TimeProcess)*1000,
            Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess)*1000,
            _perfRenderCpu,_perfWorldGpu,_perfWindowGpu,_perfDrawCalls,GC.GetTotalAllocatedBytes(false)));
    }
    private async void FinishPerformance()
    {
        _finishing=true;
        try
        {
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetTree().Root.GetTexture().GetImage();
            if(image.SavePng(Path.Combine(_evidence!,"performance103.png"))!=Error.Ok)throw new IOException("Performance capture failed.");
            var atlasChecks=new List<object>();
            if(PerfAmbient is {} ambient)
            {
                for(int i=0;i<=256;i++)
                {
                    if(i==0)ambient.ResetAnimation();else ambient.AdvanceTick();
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    byte[] gpu=ambient.ReadGpuAtlas();
                    if(!gpu.AsSpan().SequenceEqual(ambient.State.AtlasRgba))throw new InvalidDataException($"GPU atlas differs at source tick {i}.");
                    atlasChecks.Add(new{Tick=i,SHA256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(gpu))});
                }
                ambient.ResetAnimation();
            }
            var report=new {Status="PASS_DIRECTED_PRIVATE_PERFORMANCE_COMPONENT",Initial=_perfInitial,
                Final=PerfDomain(),Stages=_perfStages,SuppressUploadDiagnostic=_perfNoUpload,
                AtlasReadback=atlasChecks,
                GpuProfilingEnabled=_perfGpu,
                LogicalTicks=_session.Snapshot.Tick-_perfFirstTick,RenderCap=Engine.MaxFps,
                Window=GetTree().Root.Size,WorldViewport=_viewport.Size,RenderingBackend="gl_compatibility",
#if DEBUG
                Build="Debug",
#else
                Build="Release",
#endif
                TimingReadout="CPU setup and viewport timings sampled every 64 frames; zero GPU values indicate unavailable measurements.",
                Gpu="Neither zero-valued timers nor a private desktop establishes owner-desktop GPU performance.",
                AutonomousGameplay="NOT_TESTED",PreparedPositionFixture=true};
            File.WriteAllText(Path.Combine(_evidence!,"performance103.json"),JsonSerializer.Serialize(report));
            _sourceSounds?.PrepareProcessShutdown();
            await ToSignal(GetTree().CreateTimer(0.2),SceneTreeTimer.SignalName.Timeout);
            GetTree().Quit();
        }
        catch(Exception ex){Fail(ex);}
    }
}
