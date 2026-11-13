namespace Emerald.Application;

/// <summary>Connects the controlled source tutorial to the one Battle playback.
/// A pending result is enqueued once and acknowledged only after its clips end.
/// Neither this adapter nor the renderer owns RNG, parties or capture rules.</summary>
public sealed class WallyTutorialPlayback002
{
    private string? _owner;
    private long _revision;
    public void Synchronize(WallyTutorialSession002? tutorial,BattleVisualPlayback003 playback,bool battleScenes=true)
    {
        if(tutorial?.PendingPresentation is not {} pending)return;
        if(_owner!=tutorial.Owner || _revision!=pending.Revision)
        {
            if(playback.Busy)throw new InvalidOperationException("Tutorial cannot replace an unfinished presentation.");
            switch(pending.Kind)
            {
                case "Opening":playback.Observe(pending.After,false,battleScenes:battleScenes);break;
                case "Turn":playback.Commit(pending.Before!,pending.After,pending.Turn);break;
                case "Recall":playback.CommitTutorialRecall002(pending.Before!,pending.After!);break;
                case "Capture":playback.Commit(pending.Before!,pending.After,null,pending.Capture);break;
                case "Experience":playback.CommitTutorialExperienceMessage002(pending.Before!,pending.After!);break;
                case "Return":playback.Observe(null,false);break;
                default:throw new InvalidOperationException("Unknown tutorial playback boundary.");
            }
            _owner=tutorial.Owner;_revision=pending.Revision;
            return;
        }
        if(!playback.Busy)
        {
            if(!tutorial.AcknowledgePresentation(_owner!,_revision))
                throw new InvalidOperationException("The tutorial presentation owner changed before acknowledgment.");
            // Capture completion creates the Return boundary immediately.
            // Register it before a raw-null refresh can enqueue its own exit.
            if(tutorial.PendingPresentation is not null)Synchronize(tutorial,playback,battleScenes);
        }
    }
}
