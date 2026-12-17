#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private static readonly ushort[] QuestionnairePassword = [521,5131,4144,4138];
    private readonly HashSet<string> _questionnairePhotos = [], _questionnaireDialogues = [];
    private string? _questionnaireBefore, _questionnaireInput;
    private bool _questionnaireStarted, _questionnaireFinished, _questionnaireSaved, _questionnaireReadCancelled;

    private void DriveQuestionnaireProof()
    {
        var events = _session.Events!;
        var world = _session.Snapshot;
        bool read = _route102ProofMode == "questionnaire-read", press = _route102ProofFrames % 4 == 0;
        if(_route102ProofFrames%600==0)GD.Print($"QUESTIONNAIRE_PROGRESS {world.Map} {world.X},{world.Y} {world.Facing} remaining={world.RemainingTicks} event={events.Snapshot.Phase} started={_questionnaireStarted}");
        Inject(null);
        if(events.EasyChatEditor is { } editor)
        {
            if(editor.Motion != EasyChatMotion.None || !press)return;
            if(editor.Purpose != EasyChatPurpose.Questionnaire)throw new InvalidOperationException("Wrong original Easy Chat purpose.");
            Key key;
            if(read)
            {
                if(!editor.Draft.SequenceEqual(QuestionnairePassword))throw new InvalidOperationException("The four saved words were lost.");
                if(QuestionnairePhoto("questionnaire-restored"))return;
                key=editor.Page switch { EasyChatPage.Phrase=>Key.X, EasyChatPage.ExitPrompt when !editor.Yes=>Key.Up,
                    EasyChatPage.ExitPrompt=>Key.Z, _=>throw new InvalidOperationException("Unexpected restored editor page.") };
                if(editor.Page==EasyChatPage.ExitPrompt&&editor.Yes)_questionnaireReadCancelled=true;
            }
            else if(editor.Page==EasyChatPage.Phrase)
            {
                if(QuestionnairePhoto("questionnaire-first"))return;
                int index=Enumerable.Range(0,4).FirstOrDefault(i=>editor.Draft[i]!=QuestionnairePassword[i],-1);
                if(index<0)
                {
                    if(QuestionnairePhoto("questionnaire-complete"))return;
                    key=Key.Enter;
                }
                else key=editor.PhraseRow!=index/2 ? Key.Down : editor.PhraseColumn!=index%2 ? Key.Right : Key.Z;
            }
            else if(editor.Page==EasyChatPage.Keyboard)
            {
                int index=editor.PhraseRow*2+editor.PhraseColumn;
                var name=EasyChatCatalog.Original.Groups[QuestionnairePassword[index]>>9].Name;
                int target=Array.IndexOf(editor.Groups.ToArray(),name);
                if(target<0||editor.Alphabet)throw new InvalidOperationException("The source password group is unavailable.");
                int row=editor.Row+editor.KeyboardScroll;
                if(QuestionnairePhoto("questionnaire-keyboard-"+index))return;
                key=row!=target/2 ? row<target/2 ? Key.Down : Key.Up : editor.Column!=target%2 ? Key.Right : Key.Z;
            }
            else if(editor.Page==EasyChatPage.Words)
            {
                int index=editor.PhraseRow*2+editor.PhraseColumn;
                int target=Array.FindIndex(editor.Words.ToArray(),word=>word.Id==QuestionnairePassword[index]);
                if(target<0)throw new InvalidOperationException("The original password word is absent.");
                int row=editor.Row+editor.WordScroll;
                key=row!=target/2 ? row<target/2 ? Key.Down : Key.Up : editor.Column!=target%2 ? Key.Right : Key.Z;
            }
            else if(editor.Page==EasyChatPage.ConfirmPrompt)
            {
                if(QuestionnairePhoto("questionnaire-confirm"))return;
                key=editor.Yes ? Key.Z : Key.Up;
            }
            else throw new InvalidOperationException("Unexpected questionnaire input page: "+editor.Page);
            TrainerProofKey(key);return;
        }
        if(events.IsActive)
        {
            if(events.Snapshot.EventId!="EventScript_Questionnaire")throw new InvalidOperationException("Unexpected questionnaire event: "+events.Snapshot.EventId);
            if(events.Snapshot.Dialogue is {TextComplete:true} message)
            {
                _questionnaireDialogues.Add(message.MessageId);
                if(QuestionnairePhoto(message.MessageId+"-"+message.Page))return;
            }
            if(press&&(events.Choice is not null||events.CanConfirmDialogue))TrainerProofKey(Key.Z);
            return;
        }
        if(events.RequiresNeutralInput||_session.WarpSnapshot.InputLocked||_session.WarpSnapshot.RequiresNeutralInput||
            _session.Lifecycle?.InputLocked==true||world.RemainingTicks>0)return;
        if(!_questionnaireStarted)
        {
            if(world.Map!="MAP_PETALBURG_CITY_MART"||world.X!=0||world.Y!=5)
            {
                if(read)throw new InvalidOperationException("The restored questionnaire position is wrong.");
                Facing? direction;
                if(world.Map=="MAP_PETALBURG_CITY_MART")direction=StoryReplay.Toward(_session,0,5);
                else if(world.Map=="MAP_PETALBURG_CITY")
                {
                    var door=_session.Catalogue.Find(world.Map)!.Warps.Single(warp=>warp.DestinationMap=="MAP_PETALBURG_CITY_MART");
                    direction=StoryReplay.Toward(_session,door.X,door.Y);
                }
                else throw new InvalidOperationException("Unexpected questionnaire approach map: "+world.Map);
                Inject(direction?.ToString());return;
            }
            if(world.Facing!=Facing.Up){Inject(Facing.Up.ToString());return;}
            if(!press||_session.SaveBlockedReason is not null)return;
            _questionnaireBefore=ProfileProofOwnerHash();
            _questionnaireInput=ProfileProofSaveHash();
            _questionnaireStarted=true;TrainerProofKey(Key.Z);return;
        }
        if(!_questionnaireFinished)
        {
            if(events.Snapshot.LastResult!="EventCompleted"||events.Snapshot.InputLocked||
                events.Snapshot.LockCount!=events.Snapshot.ReleaseCount)
                throw new InvalidOperationException($"The original questionnaire did not finish: {events.Snapshot.LastResult}, locks={events.Snapshot.LockCount}/{events.Snapshot.ReleaseCount}.");
            var phrase=_session.GameState.CampaignServices!.Questionnaire;
            if(phrase!=new QuestionnaireAnswer(521,5131,4144,4138)||
                !_session.WorldSnapshot.Flags.Contains("FLAG_SYS_MYSTERY_GIFT_ENABLE")||
                _session.WorldSnapshot.Flags.Contains("FLAG_SYS_MYSTERY_EVENT_ENABLE")||
                _questionnaireBefore!=ProfileProofOwnerHash())
                throw new InvalidOperationException("The source questionnaire changed unrelated owners or password flags.");
            _questionnaireFinished=true;
        }
        if(read||_questionnaireSaved&&_sourceSave==SourceSavePhase.Closed)
        {
            if(_session.SaveBlockedReason is null)FinishQuestionnaireProof(read);
            return;
        }
        if(!press)return;
        switch(_sourceSave)
        {
            case SourceSavePhase.Confirm or SourceSavePhase.Overwrite:TrainerProofKey(Key.Z);return;
            case SourceSavePhase.Success:
                if(QuestionnairePhoto("questionnaire-saved")||_sourceSounds?.CuesBusy==true)return;
                _questionnaireSaved=true;TrainerProofKey(Key.Z);return;
            case SourceSavePhase.Closed:
                if(events.Menus is {IsOpen:true} menu)
                {
                    var view=menu.Snapshot;int save=Array.IndexOf(view.Entries.ToArray(),"SAVE");
                    if(view.Page!="Pause"||save<0)throw new InvalidOperationException("Original SAVE missing.");
                    TrainerProofKey(view.Selection==save?Key.Z:view.Selection<save?Key.Down:Key.Up);
                }
                else TrainerProofKey(Key.Enter);
                return;
            case SourceSavePhase.Writing:return;
            default:throw new InvalidOperationException("Questionnaire SAVE failed: "+_sourceSave);
        }
    }

    private bool QuestionnairePhoto(string label)
    {
        if(!_questionnairePhotos.Add(label))return false;
        Capture(label);return true;
    }

    private void FinishQuestionnaireProof(bool read)
    {
        string hash=ProfileProofSaveHash();
        using var save=JsonDocument.Parse(System.IO.File.ReadAllBytes(SaveFile));
        if(CanonicalProofState(save).GetProperty("campaign").GetProperty("questionnaire").ValueKind != JsonValueKind.Object ||
            read!=(hash==_questionnaireInput)||
            read&&!_questionnaireReadCancelled||!read&&(!_questionnaireDialogues.Contains("Questionnaire_Text_YouKnowThoseWordsGift")||
            !_questionnaireDialogues.Contains("Questionnaire_Text_YouCanAccessMysteryGift")))
            throw new InvalidOperationException("Questionnaire save or source dialogue evidence is incomplete.");
        using var file=System.IO.File.Open(Path.Combine(_evidence!,"questionnaire-result002.json"),FileMode.CreateNew);
        var world=_session.Snapshot;
        JsonSerializer.Serialize(file,new {Status="PASS_DIRECTED",Read=read,Mode=_route102ProofMode,CappedFps=Engine.MaxFps,
            Process=System.Environment.ProcessId,world.Map,world.X,world.Y,world.Facing,
            BeforeOwnersSHA256=_questionnaireBefore,OwnersSHA256=ProfileProofOwnerHash(),InputSHA256=_questionnaireInput,
            SaveSHA256=hash,Answer=_session.GameState.CampaignServices!.Questionnaire,
            _session.GameState.PlayerIdentity,_session.GameState.RandomState,Flags=_session.WorldSnapshot.Flags,
            Dialogues=_questionnaireDialogues.Order().ToArray(),Photos=_questionnairePhotos.Order().ToArray(),
            Sounds=_session.Events!.Sounds!.Requests,Movements=_session.Events.MovementSignals,
            PrivateDomainMutations=false,AutonomousGameplay="NOT_TESTED"},new JsonSerializerOptions{WriteIndented=true});
        GD.Print("QUESTIONNAIRE002 PASS "+_route102ProofMode);
        FinishPokedexProcess();
    }
}
#endif
