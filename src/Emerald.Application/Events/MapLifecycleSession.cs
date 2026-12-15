using Emerald.World;
namespace Emerald.Application;
public sealed record MapLifecycleSnapshot(long Entry,string Phase,string Map,string? Callback,string? BlockReason,bool InputLocked);
/// <summary>Coordinates source callback selection through the existing world event owner.</summary>
internal sealed class MapLifecycleSession
{
    private readonly WorldState _world;private readonly WorldEventSession _events;
    private readonly IReadOnlyDictionary<string,SourceMapScriptDefinition> _maps;
    private readonly Queue<string> _entryCallbacks=[];
    private long _entry;private string _phase="NotRegistered";private string? _callback,_reason;
    private readonly bool _full;
    public MapLifecycleSnapshot Snapshot=>new(_entry,_phase,_world.CurrentMap,_callback,_reason,_phase is "EntryPending" or "Running" or "Blocked");
    public MapLifecycleSession(WorldState world,WorldEventSession events,IReadOnlyList<SourceMapScriptDefinition> maps,bool full=false)
    {
        _world=world;_events=events;_full=full;
        foreach(var map in maps)if(map.SourceSha256.Length!=64||map.Callbacks.Any(c=>string.IsNullOrWhiteSpace(c.Label))||map.Conditions.Any(c=>!c.Variable.StartsWith("VAR_",StringComparison.Ordinal)))throw new InvalidDataException("Invalid source lifecycle metadata.");
        _maps=maps.ToDictionary(m=>m.Map,StringComparer.Ordinal);
    }
    // Keep the registered order: an automatic story replaces the condition with its ID in situ.
    internal static IReadOnlyList<SourceMapScriptDefinition>? Bind(WorldMapCatalogue catalogue,
        IReadOnlyList<SourceMapScriptDefinition>? scripts)
    {
        var authored = catalogue.Maps.Where(map => map.AuthoredLifecycle is not null)
            .ToDictionary(map => map.Id, map => map.AuthoredLifecycle!, StringComparer.Ordinal);
        if (authored.Count == 0) return scripts;

        var result = new List<SourceMapScriptDefinition>();
        foreach (var source in scripts ?? [])
        {
            if (!authored.Remove(source.Map, out var replacement))
            {
                result.Add(source);
                continue;
            }
            var pending = replacement.Conditions.ToDictionary(condition => condition.Label, StringComparer.Ordinal);
            var conditions = new List<SourceMapConditional>();
            foreach (var condition in source.Conditions)
            {
                if (pending.Remove(condition.Label, out var updated))
                    conditions.Add(updated);
                else if (!replacement.Conditions.Any(item => item.Label == condition.Label))
                    conditions.Add(condition);
            }
            conditions.AddRange(replacement.Conditions.Where(item => pending.ContainsKey(item.Label)));
            foreach (var updated in replacement.Conditions)
                if (conditions.Any(other => other.Label != updated.Label && other.Kind == updated.Kind &&
                    other.Variable == updated.Variable && other.Value == updated.Value))
                    throw new InvalidDataException($"{source.Map}: conflicting activation for {updated.Label}.");
            result.Add(source with { Conditions = conditions.ToArray() });
        }
        result.AddRange(authored.Values);
        return result;
    }

    public void EnterMap()
    {
        _entry++;_entryCallbacks.Clear();_callback=_reason=null;
        if(!_maps.TryGetValue(_world.CurrentMap,out var map)){_phase="NotRegistered";return;}
        // Existing reduced hosts retain their transition-only contract.
        foreach(var callback in map.Callbacks.Where(c=>c.Kind=="MAP_SCRIPT_ON_TRANSITION"))_entryCallbacks.Enqueue(callback.Label);
        if(_full)
        {
            foreach(var callback in map.Callbacks.Where(c=>c.Kind=="MAP_SCRIPT_ON_LOAD"))_entryCallbacks.Enqueue(callback.Label);
            foreach(var callback in map.Callbacks.Where(c=>c.Kind=="MAP_SCRIPT_ON_RESUME"))_entryCallbacks.Enqueue(callback.Label);
            // Evaluate the source table after transition/load/resume callbacks, not against stale entry vars.
            _entryCallbacks.Enqueue("@ON_WARP_TABLE");
        }
        _phase=_entryCallbacks.Count>0?"EntryPending":"Ready";
    }
    public void RestoreSettledEntry(){_entryCallbacks.Clear();_callback=_reason=null;_phase=_maps.ContainsKey(_world.CurrentMap)?"Ready":"NotRegistered";}
    internal bool RequiresStorySetupForDeveloperTravel(string id) =>
        _maps.TryGetValue(id, out var map) && map.Conditions.Any(condition =>
            (condition.Kind == "MAP_SCRIPT_ON_FRAME_TABLE" || _full && condition.Kind == "MAP_SCRIPT_ON_WARP_INTO_MAP_TABLE") &&
            _world.GetVar(condition.Variable) == condition.Value);
    public void ValidateEntry(string id)
    {
        if(!_maps.TryGetValue(id,out var map))return;
        foreach(var callback in map.Callbacks.Where(c=>c.Kind=="MAP_SCRIPT_ON_TRANSITION"||_full&&c.Kind is "MAP_SCRIPT_ON_LOAD" or "MAP_SCRIPT_ON_RESUME"))_events.ValidateProgram(callback.Label);
        foreach(var condition in map.Conditions.Where(c=>(c.Kind=="MAP_SCRIPT_ON_FRAME_TABLE"||_full&&c.Kind=="MAP_SCRIPT_ON_WARP_INTO_MAP_TABLE")&&_world.GetVar(c.Variable)==c.Value))_events.ValidateProgram(condition.Label);
    }
    public void Tick()
    {
        if(_phase is "NotRegistered" or "Blocked")return;
        if(_phase=="Running")
        {
            if(_events.IsActive)return;
            if(_events.Snapshot.LastResult.StartsWith("EventFailed",StringComparison.Ordinal)){_phase="Blocked";_reason=_events.Snapshot.LastResult;return;}
            _phase=_entryCallbacks.Count>0?"EntryPending":"Ready";
        }
        if(_events.IsActive)return;
        string? next=_entryCallbacks.Count>0?_entryCallbacks.Dequeue():null;
        if(next=="@ON_WARP_TABLE")
        {
            next=_maps[_world.CurrentMap].Conditions.FirstOrDefault(c=>c.Kind=="MAP_SCRIPT_ON_WARP_INTO_MAP_TABLE"&&_world.GetVar(c.Variable)==c.Value)?.Label;
        }
        if(next is null && _maps.TryGetValue(_world.CurrentMap,out var map))
            next=map.Conditions.FirstOrDefault(c=>c.Kind=="MAP_SCRIPT_ON_FRAME_TABLE"&&_world.GetVar(c.Variable)==c.Value)?.Label;
        if(next is null){_phase="Ready";return;}
        _callback=next;var result=_events.RunMapCallback(_world.CurrentMap,next);
        if(!result.Accepted){_phase="Blocked";_reason=result.Reason;return;}
        _phase=_events.IsActive?"Running":_entryCallbacks.Count>0?"EntryPending":"Ready";
    }
}
