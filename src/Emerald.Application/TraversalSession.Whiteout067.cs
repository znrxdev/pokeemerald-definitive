using Emerald.World;
using Emerald.Core;
using System.Text.Json;
namespace Emerald.Application;

public sealed record WhiteoutSnapshot067(string Owner,string Phase,uint MoneyLost,string Destination,string? Failure=null);

public sealed partial class TraversalSession
{
    private sealed record ResetRules(int Schema,string[] ClearFlags,string[] ZeroVariables,string ProfessorName);
    private static readonly ResetRules WhiteoutReset=ReadReset();
    private static ResetRules ReadReset()
    {
        using var stream=typeof(TraversalSession).Assembly.GetManifestResourceStream("Emerald.Application.Data.whiteout-reset-067.json")??throw new InvalidDataException("Whiteout reset rules missing.");
        var rules=JsonSerializer.Deserialize<ResetRules>(stream)??throw new InvalidDataException("Empty whiteout reset rules.");
        if(rules.Schema!=1)throw new InvalidDataException("Invalid whiteout reset schema.");return rules;
    }
    public WhiteoutSnapshot067? Whiteout {get;private set;}
    public bool RecoveryOwnsInput=>Whiteout is{Phase:not "Completed"};
    private bool BeginWhiteout(EncounterBattleSession067 battle)
        =>BeginWhiteout(battle.Id,()=>battle.CompleteNormalReturn123());
    public bool ReturnFromTrainerLoss098(string executionId)
    {
        if (EvolutionOwnsInput105 || RecoveryOwnsInput ||
            Events is not { IsActive: true, TrainerBattles: { Phase: TrainerCampaignPhase098.Lost, Request: { } request } } ||
            Events.Snapshot.ExecutionId != executionId || request.ExecutionId != executionId)
            return false;
        var trainer = Events.TrainerBattles;
        if (QueueEvolution105(trainer.Evolutions105 ?? new(GameState, trainer.EvolutionEntry105),
            () => BeginWhiteout(executionId, () => Events.ReleaseTrainerForWhiteout098(executionId)), fromBattle: true)) return true;
        return BeginWhiteout(executionId,()=>Events.ReleaseTrainerForWhiteout098(executionId));
    }
    private bool BeginWhiteout(string owner,Action releaseOwner)
    {
        if(Party.UsableSlots().Count!=0)throw new InvalidOperationException("Whiteout requires every party member fainted.");
        if(Events is null||_warpResources is null)throw new NotSupportedException("Whiteout requires source scene and map resource services.");
        var destination=SourceWhiteoutRules067.Destination(_world.Respawn??throw new NotSupportedException("Original heal location not set."));
        bool center = destination.IsPokemonCenter;
        if (destination.Healer != "LOCALID_PLAYERS_HOUSE_1F_MOM" && !center)
            throw new NotSupportedException("Recovery healer scene is not yet executable: " + destination.Healer);
        Events.ValidateProgram("EventScript_WhiteOut");
        Events.ValidateProgram(center ? "EventScript_AfterWhiteOutHeal" : "EventScript_AfterWhiteOutMomHeal");
        Events.ValidateProgram(center ? "FieldCB_WhiteoutCenterArrival005" : "FieldCB_WhiteoutHomeArrival067");
        var arrival=destination.Arrival;
        var resolution=WorldWarpResolver.ResolveScripted(Catalogue,_world.Position,arrival.Map,arrival.X,arrival.Y);
        if(!resolution.Accepted)throw new NotSupportedException("Whiteout destination: "+resolution.Reason);
        var target=Catalogue.Find(arrival.Map)!;
        _lifecycle?.ValidateEntry(target.Id);
        if(!_warpResources(target).Ready)throw new NotSupportedException("Whiteout map resources unavailable.");
        if(target.Objects.SingleOrDefault(o=>o.LocalId==destination.Healer) is not{} healer||healer.Flag!="0"&&_world.HasFlag(healer.Flag))throw new NotSupportedException("Recovery healer unavailable.");
        if (center && (!SourceWhiteoutRules067.IsStandardCenter(target) || healer.GraphicsId != "OBJ_EVENT_GFX_NURSE"))
            throw new NotSupportedException("Recovery requires the source standard Center layout and nurse.");
        NativeObjectRegistry.ValidateDefinitions(target.Objects.Select(o=>new SourceObjectEvent(target.Id,o.LocalId,o.GraphicsId,o.X,o.Y,Facing.Down,o.MovementType,ScriptFor(o),"","",o.Flag)));
        if(target.Objects.Any(o=>o.X==arrival.X&&o.Y==arrival.Y&&(o.Flag=="0"||!_world.HasFlag(o.Flag))))throw new NotSupportedException("Whiteout arrival occupied.");
        uint penalty=SourceWhiteoutRules067.MoneyLoss(Party,_world.Flags,GameState.Wallet.Money);
        releaseOwner();
        Whiteout=new(owner,"Preparing",penalty,destination.Id);
        // El preflight anterior precede cualquier cambio de saldo, party o narrativa.
        GameState.Wallet.RemoveCapped(penalty);
        var reset=Events.RunMapCallback(_world.CurrentMap,"EventScript_WhiteOut");
        if(!reset.Accepted||Events.IsActive)throw new InvalidOperationException("Original whiteout reset failed to finish synchronously.");
        Events.HoldWhiteoutBlack();
        GameState.HealPlayerParty005();
        foreach(string flag in WhiteoutReset.ClearFlags)_world.ClearFlag(flag);
        foreach(string variable in WhiteoutReset.ZeroVariables)_world.SetVar(variable,0);
        if(_world.GetVar("VAR_SHOULD_END_ABNORMAL_WEATHER")==1)
        {_world.SetVar("VAR_SHOULD_END_ABNORMAL_WEATHER",0);_world.SetVar("VAR_ABNORMAL_WEATHER_LOCATION",0);}
        _world.SaveMusic("MUS_DUMMY");
        WildBattle=null;WildMenu=null;_wildEncounters?.ResetOnEntry();
        _pendingWarp=resolution.Warp;_warpRollback=_world.Position;_warpSequence++;
        _warpPhase = WarpPhase.Preparing;
        _warpResult = "Resolved";
        _warpTicks = WarpTransitionTicks;
        Whiteout=Whiteout with{Phase="Warping"};WarpSignal("WhiteoutPrepared",$"{owner}; money={penalty}; {destination.Id}");
        return true;
    }
    private void AdvanceWhiteout()
    {
        if(Whiteout is not{} recovery||!RecoveryOwnsInput||recovery.Phase=="Blocked")return;
        if(_warpTicks>0)return;
        if(recovery.Phase=="Warping")
        {
            if(_warpResult!="Committed"){Whiteout=recovery with{Phase="Blocked",Failure=_warpResult};return;}
            if(_lifecycle?.Snapshot.InputLocked==true)
            {
                if(_lifecycle.Snapshot.Phase=="Blocked")Whiteout=recovery with{Phase="Blocked",Failure=_lifecycle.Snapshot.BlockReason};
                return;
            }
            string arrival = SourceWhiteoutRules067.Destination(recovery.Destination).IsPokemonCenter
                ? "FieldCB_WhiteoutCenterArrival005" : "FieldCB_WhiteoutHomeArrival067";
            var scene=Events!.RunMapCallback(_world.CurrentMap,arrival);
            Whiteout=recovery with{Phase=scene.Accepted?"Arrival":"Blocked",Failure=scene.Accepted?null:scene.Reason};
            WarpSignal("WhiteoutSceneStarted",scene.Reason);return;
        }
        if(recovery.Phase=="Arrival"&&!Events!.IsActive)
        {
            if(Events.Snapshot.LastResult!="EventCompleted"){Whiteout=recovery with{Phase="Blocked",Failure=Events.Snapshot.LastResult};return;}
            var destination = SourceWhiteoutRules067.Destination(recovery.Destination);
            if (!destination.IsPokemonCenter) _world.SetTextVariable("STR_VAR_1", WhiteoutReset.ProfessorName);
            var scene = destination.IsPokemonCenter
                ? Events.RunMapCallback(_world.CurrentMap, "EventScript_AfterWhiteOutHeal", destination.Healer)
                : Events.RunMapCallback(_world.CurrentMap, "EventScript_AfterWhiteOutMomHeal");
            Whiteout=recovery with{Phase=scene.Accepted?"Scene":"Blocked",Failure=scene.Accepted?null:scene.Reason};return;
        }
        if(recovery.Phase=="Scene"&&!Events!.IsActive)
        {
            bool complete=Events.Snapshot.LastResult=="EventCompleted";
            Whiteout=recovery with{Phase=complete?"Completed":"Blocked",Failure=complete?null:Events.Snapshot.LastResult};
            WarpSignal(complete?"WhiteoutControlReleased":"WhiteoutBlocked",recovery.Owner);
        }
    }
}
