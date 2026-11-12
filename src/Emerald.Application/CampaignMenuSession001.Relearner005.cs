using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed record MoveRelearnerView005(string State,IReadOnlyList<SummaryMoveView005> Moves,
    int Selection,int Scroll,bool Contest,string Message,string FullMessage,bool TextComplete,
    bool AwaitPress,bool? Yes,string? PickerNotice);

/// <summary>Transient source UI. Party, PP, learning resolution, sound and fanfare remain shared owners.</summary>
public sealed partial class CampaignMenuSession001
{
    internal SourceFanfareService067? SourceFanfare005 { get; init; }
    internal SourceSoundService? SourceSounds005 { get; init; }
    internal GameOptions SourceOptions005 { get; set; } = new();
    private readonly SourceTextPlayback _relearnText005=new();
    private MoveLearningSession? _reminder005;
    private PartyPokemon? _relearnMember005;
    private MoveId[] _relearnMoves005=[];
    private string _relearnState005="List",_relearnAfter005="",_relearnOwner005="";
    private string[] _relearnPages005=[];
    private int _relearnSelection005,_relearnScroll005,_relearnPage005,_relearnReturnPage005,_relearnReplacement005;
    private long _relearnSequence005;
    private bool _relearnContest005,_relearnYes005=true,_relearnAwaitPress005;
    private string? _relearnHm005;

    public static IReadOnlyList<MoveId> EligibleReminders005(PartyPokemon member)
    {
        var known=member.Moves.Select(m=>(MoveId)m.MoveId).ToHashSet();
        var moves=SourceProgressionRules067.Learnset(member.Pokemon.Species)
            .Where(m=>m.Level<=member.Pokemon.Level&&!known.Contains(m.Move)).Select(m=>m.Move).Distinct().ToArray();
        foreach(var move in moves)_=CampaignPokemonSummary005.MoveView005(move);
        return Array.AsReadOnly(moves);
    }

    private void StartRelearner005()
    {
        var moves=EligibleReminders005(state.Party.Slots[_partySlot]!);
        if(moves.Count==0)return; // Native Summary does not offer the prompt without eligible moves.
        if(SourceFanfare005 is null||SourceSounds005 is null)
            throw new NotSupportedException("Move Relearner requires the existing World sound/fanfare services.");
        if(SourceFanfare005.Snapshot is { TaskActive:true })
            throw new InvalidOperationException("Another source task owns the fanfare.");
        _relearnOwner005="summary-relearner005:"+(++_relearnSequence005);
        _relearnMember005=state.Party.Slots[_partySlot];
        _relearnReturnPage005=_summaryPage;_relearnContest005=_summaryPage==3;
        _relearnSelection005=_relearnScroll005=0;
        _relearnMoves005=moves.ToArray();_reminder005=null;
        _relearnState005="List";_relearnHm005=null;
        SourceSounds005.Play(_relearnOwner005,"SE_SELECT");Set("Relearn");
    }

    private MoveRelearnerView005 RelearnerView005()
    {
        bool list=_relearnState005=="List";
        string message=list?RelearnerText005.Get("gText_TeachWhichMoveToPkmn")
            .Replace("{STR_VAR_1}",Name(state.Party.Slots[_partySlot]!)).Replace("{STR_VAR_3}","move"):_relearnText005.Text;
        return new(_relearnState005,Array.AsReadOnly(_relearnMoves005.Select(CampaignPokemonSummary005.MoveView005).ToArray()),
            _relearnSelection005,_relearnScroll005,_relearnContest005,
            list?message:message[.._relearnText005.VisibleCharacters],message,list||_relearnText005.Complete,
            !list&&_relearnAwaitPress005,_relearnState005=="YesNo"?_relearnYes005:null,_relearnHm005);
    }

    public void TickSourceUi005()
    {
        if (TickPokedexField002()) return;
        if (TickKeyItemField002()) return;
        if (TickMailPreview002() || TickMailEditor002()) return;
        if(_page=="Notice" && _fieldNoticeText002 is {} text)
        {text.Tick(SourceOptions005);_revision++;return;}
        if(FieldItems002?.Pending==true)
        {
            if(FieldItems002.Tick() is {} message)Notice(message,"Bag");
            return;
        }
        if (_page == "Pokedex") TickPokedex002();
        if(TickStorageRelease005()||TickBoxScroll005()||TickWallpaperChange005()||TickStorageItemInfo005()||TickStorageGroup005()||
            TickStorageWithdraw005()||TickStorageItemMotion005())return;
        if(_page is not ("Relearn" or "SummaryRelearnPick"))return;
        if(_relearnState005=="Message")
        {
            _relearnText005.Tick(SourceOptions005);
            if(_relearnText005.Complete&&!_relearnAwaitPress005)AdvanceRelearnPage005();
            _revision++;
        }
        else if(_relearnState005=="WaitFanfare"&&SourceFanfare005!.Complete(_relearnOwner005))ReturnRelearnList005();
    }

    private bool HandleRelearner005(CampaignMenuCommand001 command)
    {
        if(_page is not ("Relearn" or "SummaryRelearnPick"))return false;
        if(_page=="SummaryRelearnPick")
        {
            if(_relearnHm005 is not null)
            {if(command is CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)_relearnHm005=null;}
            else if(command is CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)
                _summaryPage=Math.Clamp(_summaryPage+(command==CampaignMenuCommand001.Left?-1:1),2,3);
            else if(command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
                _summarySelectedMove005=(_summarySelectedMove005!.Value+(command==CampaignMenuCommand001.Up?4:1))%5;
            else if(command==CampaignMenuCommand001.Cancel||command==CampaignMenuCommand001.Confirm&&_summarySelectedMove005==4)
            {Set("Relearn");ShowRelearnText005("gText_StopLearningMove2","StopLearning");}
            else if(command==CampaignMenuCommand001.Confirm)
            {
                int slot=_summarySelectedMove005!.Value;
                if(!_reminder005!.CanReplace(slot))_relearnHm005=RelearnerText005.Get("gText_HMMovesCantBeForgotten2");
                else
                {
                    _relearnReplacement005=slot;
                    string forgotten=CampaignSummaryMetadata005.Instance.Move(state.Party.Slots[_partySlot]!.Moves[slot].MoveId).Name;
                    Set("Relearn");ShowRelearnText005("gText_12PoofForgotMove","CommitReplacement",forgotten);
                }
            }
        }
        else if(_relearnState005=="List")
        {
            if(command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
            {
                var next=CampaignSourceUi001.ListStep(_relearnSelection005,_relearnScroll005,_relearnMoves005.Length+1,command==CampaignMenuCommand001.Down,6);
                if(next.Selection!=_relearnSelection005)SourceSounds005!.Play(_relearnOwner005,"SE_SELECT");
                (_relearnSelection005,_relearnScroll005)=next;
            }
            else if(command is CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)_relearnContest005=!_relearnContest005;
            else if(command==CampaignMenuCommand001.Cancel||command==CampaignMenuCommand001.Confirm&&_relearnSelection005==_relearnMoves005.Length)
                ShowRelearnText005("gText_MoveRelearnerStop","StopRelearner");
            else if(command==CampaignMenuCommand001.Confirm)
            {
                ValidateRelearnMember005();
                var selected=_relearnMoves005[_relearnSelection005];
                if(!BattleState.HasPrimaryHandler(selected))
                {
                    string name=CampaignSummaryMetadata005.Instance.Move((int)selected).Name;
                    Notice("Battle support is missing\nfor "+name+".","Relearn");
                    _revision++;
                    return true;
                }
                _reminder005=MoveLearningSession.ForReminder(_relearnMember005!.Moves.Select(m=>(MoveId)m.MoveId),_relearnMoves005[_relearnSelection005]);
                ShowRelearnText005("gText_MoveRelearnerTeachMoveConfirm","Teach");
            }
        }
        else if(_relearnState005=="Message"&&command is CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)
        {
            if(!_relearnText005.Complete)_relearnText005.RevealToNextPause();
            else AdvanceRelearnPage005();
        }
        else if(_relearnState005=="YesNo")
        {
            if(command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)_relearnYes005=command==CampaignMenuCommand001.Up;
            else if(command is CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)
                AnswerRelearn005(command==CampaignMenuCommand001.Confirm&&_relearnYes005);
        }
        _revision++;return true;
    }

    private void ShowRelearnText005(string key,string after,string? moveName=null)
    {
        string text=RelearnerText005.Get(key).Replace("{STR_VAR_1}",Name(state.Party.Slots[_partySlot]!))
            .Replace("{STR_VAR_2}",moveName??(_reminder005?.PendingMove is {} move?CampaignSummaryMetadata005.Instance.Move((int)move).Name:""));
        _relearnPages005=text.Split('\f');_relearnPage005=0;_relearnAfter005=after;LoadRelearnPage005();
    }
    private void LoadRelearnPage005()
    {
        string page=_relearnPages005[_relearnPage005];
        _relearnAwaitPress005=_relearnPage005+1<_relearnPages005.Length||page.Contains("{PAUSE_UNTIL_PRESS}",StringComparison.Ordinal);
        _relearnText005.Load(page.Replace("{PAUSE_UNTIL_PRESS}",""),cue=>SourceSounds005!.Play(_relearnOwner005,cue));
        _relearnState005="Message";
    }
    private void AdvanceRelearnPage005()
    {
        if(++_relearnPage005<_relearnPages005.Length){LoadRelearnPage005();return;}
        switch(_relearnAfter005)
        {
            case "Teach":case "Replace":case "StopLearning":case "StopRelearner":_relearnState005="YesNo";_relearnYes005=true;break;
            case "ShowPicker":_relearnState005="Pick";_summaryPage=2;_summarySelectedMove005=0;_summarySwapFrom005=null;Set("SummaryRelearnPick");break;
            case "CommitReplacement":CommitReminder005(_relearnReplacement005);ShowRelearnText005("gText_PkmnLearnedMove4","Finished",_lastLearnedName005);break;
            case "FreeFanfare":SourceFanfare005!.Play(_relearnOwner005,"MUS_LEVEL_UP");_relearnState005="WaitFanfare";break;
            case "Finished":ReturnRelearnList005();break;
            default:throw new InvalidOperationException("Unknown Move Relearner continuation.");
        }
    }
    private string? _lastLearnedName005;
    private void AnswerRelearn005(bool yes)
    {
        switch(_relearnAfter005)
        {
            case "Teach":
                if(!yes){ReturnRelearnList005();break;}
                if(state.Party.Slots[_partySlot]!.Moves.Count<4)
                {CommitReminder005(null);ShowRelearnText005("gText_PkmnLearnedMove4","FreeFanfare",_lastLearnedName005);}
                else ShowRelearnText005("gText_PkmnNeedsToReplaceMove","Replace");
                break;
            case "Replace":ShowRelearnText005(yes?"gText_WhichMoveToForget":"gText_StopLearningMove2",yes?"ShowPicker":"StopLearning");break;
            case "StopLearning":ShowRelearnText005(yes?"gText_MoveNotLearned":"gText_WhichMoveToForget",yes?"Finished":"ShowPicker");break;
            case "StopRelearner":if(yes){EndRelearner005();_summaryPage=_relearnReturnPage005;_summarySelectedMove005=null;Set("Summary");}else ReturnRelearnList005();break;
            default:throw new InvalidOperationException("Unknown Move Relearner question.");
        }
    }
    private void ValidateRelearnMember005()
    {
        if(!ReferenceEquals(state.Party.Slots[_partySlot],_relearnMember005))
            throw new InvalidOperationException("The Move Relearner party member changed outside its owner.");
    }
    private void CommitReminder005(int? replacement)
    {
        ValidateRelearnMember005();
        var move=_reminder005!.PendingMove??throw new InvalidOperationException("No pending reminder.");
        if(!EligibleReminders005(_relearnMember005!).Contains(move))throw new InvalidOperationException("Reminder is no longer eligible.");
        _reminder005.Resolve(replacement);
        var moves=MovePpPersistence.Learn(_relearnMember005!.Moves,_reminder005.Moves);
        var updated=(_relearnMember005 with {Moves=Array.AsReadOnly(moves)}).Validate();
        state.Party.UpdateSlot(_partySlot,_=>updated);_relearnMember005=updated;
        _lastLearnedName005=CampaignSummaryMetadata005.Instance.Move((int)move).Name;
    }
    private void ReturnRelearnList005()
    {
        _relearnMoves005=EligibleReminders005(state.Party.Slots[_partySlot]!).ToArray();
        _relearnSelection005=Math.Min(_relearnSelection005,_relearnMoves005.Length);
        _relearnScroll005=Math.Min(_relearnScroll005,Math.Max(0,_relearnMoves005.Length+1-6));
        _reminder005=null;_relearnState005="List";_relearnHm005=null;Set("Relearn");
    }
    private void EndRelearner005()
    {SourceFanfare005?.Cancel(_relearnOwner005);_reminder005=null;_relearnMember005=null;_relearnHm005=null;}
}

internal static class RelearnerText005
{
    private sealed record Document(int Schema,Dictionary<string,string> Strings,Dictionary<string,bool> Flags);
    private static readonly Document Data=Load();
    private static Document Load()
    {
        using var input=typeof(RelearnerText005).Assembly.GetManifestResourceStream("Emerald.Application.Data.move-relearner-ui-005.json")
            ??throw new InvalidDataException("Move Relearner source text is absent.");
        var data=JsonSerializer.Deserialize<Document>(input)??throw new InvalidDataException("Empty Move Relearner data.");
        if(data.Schema!=1||!data.Flags["P_SUMMARY_MOVE_RELEARNER_FULL_PP"]||data.Flags.Any(p=>p.Key!="P_SUMMARY_MOVE_RELEARNER_FULL_PP"&&p.Value))
            throw new NotSupportedException("Unrepresented Move Relearner configuration.");
        return data;
    }
    internal static string Get(string key)=>Data.Strings[key];
}
