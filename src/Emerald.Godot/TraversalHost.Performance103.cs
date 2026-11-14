using System.Diagnostics;
using System.Text.Json;
using Godot;

/// <summary>Opt-in, private component measurements. Inactive in ordinary gameplay.</summary>
public partial class TraversalHost
{
    private bool? _performanceEnabled103;
    private bool PerformanceEnabled103=>_performanceEnabled103??=OS.GetCmdlineUserArgs().Contains("--performance103");
    private readonly record struct PerfFrame103(double DeltaMs,double VisualMs,double ProcessMs,
        double PhysicsMs,double RenderCpuMs,double WorldGpuMs,double WindowGpuMs,double DrawCalls,long Allocated);
    private readonly List<PerfFrame103> _perfFrames103=new();
    private readonly List<double> _perfLogic103=new(),_perfAtlas103=new();
    private readonly List<object> _perfStages103=new();
    private int _perfStage103=-1,_perfAge103,_perfFrameCount103;
    private long _perfAllocation103,_perfUploads103;
    private int[] _perfGc103=[];
    private double _perfCpu103;
    private bool _perfRecording103,_perfRight103=true,_perfNoUpload103;
    private Key? _perfHeld103;
    private object? _perfInitial103;
    private long _perfFirstTick103;
    private int _perfSteps103;
    private double _perfRenderCpu103,_perfWorldGpu103,_perfWindowGpu103,_perfDrawCalls103;
    private bool _perfGpu103;
    private long _perfLastFrame103;
    private const int PerfWarmup103=180,PerfMeasure103=240;

    private AmbientMapAnimation136? PerfAmbient103=>_nodes[_session.Snapshot.Map].GetNodeOrNull<AmbientMapAnimation136>("AmbientAnimation136");
    private object PerfDomain103()=>new
    {
        World=_session.Snapshot,_session.GameState.RandomState,_session.GameState.PlayerIdentity,
        Party=_session.Party.Snapshot(),Inventory=_session.GameState.Inventory.Snapshot(),Money=_session.GameState.Wallet.Money,
        Actors=_session.Actors
    };
    private void PerformanceKey103(Key logical,bool pressed)
    {
        Key physical=ProductControls001.Physical(_productBindings,logical);
        using var key=new InputEventKey{PhysicalKeycode=physical,Keycode=physical,Pressed=pressed};
        Input.ParseInputEvent(key);Input.FlushBufferedEvents();
    }
    private void PerformanceDirection103(Key? direction)
    {
        if(_perfHeld103==direction)return;
        if(_perfHeld103 is {} prior)PerformanceKey103(prior,false);
        if(direction is {} next)PerformanceKey103(next,true);
        _perfHeld103=direction;
    }
    private bool DrivePerformance103()
    {
        if(_perfStage103==3)return true;
        var world=_session.Snapshot;
        if(_perfStage103<0)
        {
            if(world.Map is not("MAP_LITTLEROOT_TOWN" or "MAP_PETALBURG_CITY")||_session.SaveBlockedReason is not null)return false;
            if(!_normalCampaign||_evidence is null||!OS.GetCmdlineUserArgs().Any(a=>a.StartsWith("--save-dir=")))
                throw new InvalidOperationException("Performance review requires a private normal Continue.");
            Directory.CreateDirectory(_evidence);
            Engine.MaxFps=0;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            _perfGpu103=OS.GetCmdlineUserArgs().Contains("--performance-gpu103");
            if(_perfGpu103)
            {
                RenderingServer.ViewportSetMeasureRenderTime(_viewport.GetViewportRid(),true);
                RenderingServer.ViewportSetMeasureRenderTime(GetTree().Root.GetViewportRid(),true);
            }
            _perfFrames103.Capacity=65536;_perfLogic103.Capacity=PerfMeasure103;_perfAtlas103.Capacity=PerfMeasure103;
            _perfNoUpload103=OS.GetCmdlineUserArgs().Contains("--performance-no-upload103");
            if(PerfAmbient103 is {} ambient)ambient.SuppressUpload103=_perfNoUpload103;
            _perfInitial103=PerfDomain103();_perfFirstTick103=world.Tick;
            _perfStage103=0;
        }
        if(_perfAge103==PerfWarmup103)
        {
            _perfFrames103.Clear();_perfLogic103.Clear();_perfAtlas103.Clear();
            _perfAllocation103=GC.GetTotalAllocatedBytes(false);
            _perfGc103=Enumerable.Range(0,3).Select(GC.CollectionCount).ToArray();
            using var process=Process.GetCurrentProcess();_perfCpu103=process.TotalProcessorTime.TotalMilliseconds;
            _perfUploads103=PerfAmbient103?.UploadedFrames103??0;
            _perfSteps103=world.CompletedSteps;_perfRecording103=true;
        }
        if(_perfAge103==PerfWarmup103+PerfMeasure103)
        {
            _perfRecording103=false;
            if(_perfFrames103.Count<10)throw new InvalidOperationException("Performance sample empty.");
            if(_perfStage103>0&&world.CompletedSteps-_perfSteps103<10)
                throw new InvalidOperationException("Performance corridor did not produce real steps.");
            using var process=Process.GetCurrentProcess();
            long allocated103=GC.GetTotalAllocatedBytes(false)-_perfAllocation103;
            var collections103=Enumerable.Range(0,3).Select(i=>GC.CollectionCount(i)-_perfGc103[i]).ToArray();
            _perfStages103.Add(new {Mode=new[]{"idle","walk","run"}[_perfStage103],
                Frames=_perfFrames103.ToArray(),LogicMs=_perfLogic103.ToArray(),AtlasMs=_perfAtlas103.ToArray(),
                AllocatedBytes=allocated103,Collections=collections103,
                CpuMs=process.TotalProcessorTime.TotalMilliseconds-_perfCpu103,
                TextureUploads=(PerfAmbient103?.UploadedFrames103??0)-_perfUploads103,
                World=world,Domain=PerfDomain103()});
            _perfStage103++;_perfAge103=0;
            if(_perfStage103==3)
            {
                PerformanceDirection103(null);PerformanceKey103(Key.X,false);
                FinishPerformance103();return true;
            }
            if(_perfStage103==2)PerformanceKey103(Key.X,true);
        }
        if(_perfStage103==0)PerformanceDirection103(null);
        else
        {
            int left=world.Map=="MAP_LITTLEROOT_TOWN"?10:13,right=world.Map=="MAP_LITTLEROOT_TOWN"?14:17;
            if(world.X>=right)_perfRight103=false;
            else if(world.X<=left)_perfRight103=true;
            PerformanceDirection103(_perfRight103?Key.Right:Key.Left);
        }
        _perfAge103++;
        return false;
    }
    private void RecordLogic103(long start)
    {
        if(_perfRecording103)_perfLogic103.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
    private void RecordAtlas103(long start)
    {
        if(_perfRecording103)_perfAtlas103.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
    private void RecordFrame103(double delta,long start)
    {
        long now=Stopwatch.GetTimestamp();
        if(_perfLastFrame103!=0)delta=Stopwatch.GetElapsedTime(_perfLastFrame103,now).TotalSeconds;
        _perfLastFrame103=now;
        if(!_perfRecording103)return;
        if(_perfFrames103.Count==0||++_perfFrameCount103%64==0)
        {
            _perfRenderCpu103=_perfGpu103?RenderingServer.GetFrameSetupTimeCpu()+
                RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewport.GetViewportRid())+
                RenderingServer.ViewportGetMeasuredRenderTimeCpu(GetTree().Root.GetViewportRid()):0;
            _perfWorldGpu103=_perfGpu103?RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport.GetViewportRid()):0;
            _perfWindowGpu103=_perfGpu103?RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetTree().Root.GetViewportRid()):0;
            _perfDrawCalls103=Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        }
        if(_perfFrames103.Count>=120000)throw new InvalidOperationException("Private performance sample budget exhausted.");
        _perfFrames103.Add(new(delta*1000,Stopwatch.GetElapsedTime(start).TotalMilliseconds,
            Performance.GetMonitor(Performance.Monitor.TimeProcess)*1000,
            Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess)*1000,
            _perfRenderCpu103,_perfWorldGpu103,_perfWindowGpu103,_perfDrawCalls103,GC.GetTotalAllocatedBytes(false)));
    }
    private async void FinishPerformance103()
    {
        _finishing=true;
        try
        {
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetTree().Root.GetTexture().GetImage();
            if(image.SavePng(Path.Combine(_evidence!,"performance103.png"))!=Error.Ok)throw new IOException("Performance capture failed.");
            var atlasChecks=new List<object>();
            if(PerfAmbient103 is {} ambient)
            {
                for(int i=0;i<=256;i++)
                {
                    if(i==0)ambient.ResetAnimation();else ambient.AdvanceTick();
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    byte[] gpu=ambient.ReadGpuAtlas103();
                    if(!gpu.AsSpan().SequenceEqual(ambient.State.AtlasRgba))throw new InvalidDataException($"GPU atlas differs at source tick {i}.");
                    atlasChecks.Add(new{Tick=i,SHA256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(gpu))});
                }
                ambient.ResetAnimation();
            }
            var report=new {Status="PASS_DIRECTED_PRIVATE_PERFORMANCE_COMPONENT",Initial=_perfInitial103,
                Final=PerfDomain103(),Stages=_perfStages103,SuppressUploadDiagnostic=_perfNoUpload103,
                AtlasReadback=atlasChecks,
                GpuProfilingEnabled=_perfGpu103,
                LogicalTicks=_session.Snapshot.Tick-_perfFirstTick103,RenderCap=Engine.MaxFps,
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
            _sourceSounds005?.PrepareProcessShutdown005();
            await ToSignal(GetTree().CreateTimer(0.2),SceneTreeTimer.SignalName.Timeout);
            GetTree().Quit();
        }
        catch(Exception ex){Fail(ex);}
    }
}

