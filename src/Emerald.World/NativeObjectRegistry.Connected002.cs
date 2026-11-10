namespace Emerald.World;

public sealed partial class NativeObjectRegistry
{
    private readonly HashSet<string> _retainedConnected002=new(StringComparer.Ordinal);
    public IReadOnlyCollection<string> RetainedConnectedActors002=>_retainedConnected002.ToArray();
    public NativeNpcState? FindScoped002(string map,string localId)=>_active.GetValueOrDefault(map+":"+localId);

    private NativeNpcState[] RetainForConnection002(string map,IReadOnlyList<SourceObjectEvent> definitions,IReadOnlyList<string> referenced)
    {
        ValidateDefinitions(definitions);
        var actors=referenced.Where(id=>id!="PLAYER").Distinct(StringComparer.Ordinal)
            .Select(Find).Where(actor=>actor is not null).Cast<NativeNpcState>().ToArray();
        // Unqualified legacy requests remain safe only with one source identity.
        // Fail before the map changes instead of selecting a neighboring alias.
        foreach(var actor in actors)
            if(definitions.Any(d=>d.LocalId==actor.Definition.LocalId && d.Map!=actor.Definition.Map))
                throw new NotSupportedException("Connected source actor local ID is ambiguous; scoped movement is required.");
        return actors;
    }

    public void ValidateConnectedEntry002(string map,IReadOnlyList<SourceObjectEvent> definitions,IReadOnlyList<string> referenced)
        =>_=RetainForConnection002(map,definitions,referenced);

    public void EnterConnectedMap002(string map,WorldState world,IReadOnlyList<SourceObjectEvent> definitions,IReadOnlyList<string> referenced)
    {
        var retained=RetainForConnection002(map,definitions,referenced);
        var added=new HashSet<string>(_explicitlyAdded,StringComparer.Ordinal);
        EnterMap(map,world,definitions);
        foreach(var actor in retained)
        {
            string key=actor.Definition.Map+":"+actor.Definition.LocalId;
            _definitions[key]=actor.Definition;
            _active[key]=actor;
            if(added.Contains(key))_explicitlyAdded.Add(key);
            if(actor.Definition.Map!=map)_retainedConnected002.Add(key);
            world.SetDynamicObjectPosition(key,actor.Definition.Map,actor.X,actor.Y);
            if(actor.IsInvisible)world.HideDynamicObject(key);
        }
    }
}
