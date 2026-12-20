using Emerald.Battle;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed record MoveRelearnerView(string State,IReadOnlyList<SummaryMoveView> Moves,
    int Selection,int Scroll,bool Contest,string Message,string FullMessage,bool TextComplete,
    bool AwaitPress,bool? Yes,string? PickerNotice);

/// <summary>Transient source UI. Party, PP, learning resolution, sound and fanfare remain shared owners.</summary>
public sealed partial class CampaignMenuSession
{
    internal SourceFanfareService? SourceFanfare { get; init; }
    internal SourceSoundService? SourceSounds { get; init; }
    internal GameOptions SourceOptions { get; set; } = new();
    private readonly SourceTextPlayback _relearnText=new();
    private MoveLearningSession? _reminder;
    private PartyPokemon? _relearnMember;
    private MoveId[] _relearnMoves=[];
    private string _relearnState="List",_relearnAfter="",_relearnOwner="";
    private string[] _relearnPages=[];
    private int _relearnSelection,_relearnScroll,_relearnPage,_relearnReturnPage,_relearnReplacement;
    private long _relearnSequence;
    private bool _relearnContest,_relearnYes=true,_relearnAwaitPress;
    private string? _relearnHm;

    public static IReadOnlyList<MoveId> EligibleReminders(PartyPokemon member)
    {
        var known=member.Moves.Select(m=>(MoveId)m.MoveId).ToHashSet();
        var moves=SourceProgressionRules.Learnset(member.Pokemon.Species)
            .Where(m=>m.Level<=member.Pokemon.Level&&!known.Contains(m.Move)).Select(m=>m.Move).Distinct().ToArray();
        foreach(var move in moves)_=CampaignPokemonSummary.MoveView(move);
        return Array.AsReadOnly(moves);
    }

    private MoveMachine? _teachingMachine;

    private void StartMachineLesson(MoveMachine machine)
    {
        var member = state.Party.Slots[_partySlot]!;
        if (member.Origin005?.IsEgg == true || !machine.CanTeach(member.Pokemon.Species))
        {
            Notice("This Pokémon can't learn\nthat move.", "ItemTarget");
            return;
        }
        if (member.Moves.Any(move => move.MoveId == machine.MoveId))
        {
            Notice("This Pokémon already knows\nthat move.", "ItemTarget");
            return;
        }
        var move = (MoveId)machine.MoveId;
        if (!BattleState.HasPrimaryHandler(move))
        {
            Notice("Battle support is missing\nfor this move.", "Bag");
            return;
        }
        if (SourceFanfare is null || SourceSounds is null || SourceFanfare.Snapshot is { TaskActive: true })
        {
            Notice("Can't use that right now.", "Bag");
            return;
        }

        _teachingMachine = machine;
        _relearnOwner = "bag-machine:" + (++_relearnSequence);
        _relearnMember = member;
        _relearnMoves = [move];
        _relearnSelection = _relearnScroll = 0;
        _relearnContest = false;
        _reminder = MoveLearningSession.ForReminder(member.Moves.Select(m => (MoveId)m.MoveId), move);
        Set("Relearn");
        ShowRelearnText("gText_MoveRelearnerTeachMoveConfirm", "Teach");
    }

    private void StartRelearner()
    {
        var moves=EligibleReminders(state.Party.Slots[_partySlot]!);
        if(moves.Count==0)return; // Native Summary does not offer the prompt without eligible moves.
        if(SourceFanfare is null||SourceSounds is null)
            throw new NotSupportedException("Move Relearner requires the existing World sound/fanfare services.");
        if(SourceFanfare.Snapshot is { TaskActive:true })
            throw new InvalidOperationException("Another source task owns the fanfare.");
        _relearnOwner="summary-relearner005:"+(++_relearnSequence);
        _relearnMember=state.Party.Slots[_partySlot];
        _relearnReturnPage=_summaryPage;_relearnContest=_summaryPage==3;
        _relearnSelection=_relearnScroll=0;
        _relearnMoves=moves.ToArray();_reminder=null;
        _relearnState="List";_relearnHm=null;
        SourceSounds.Play(_relearnOwner,"SE_SELECT");Set("Relearn");
    }

    private MoveRelearnerView RelearnerView()
    {
        bool list=_relearnState=="List";
        string message=list?RelearnerText.Get("gText_TeachWhichMoveToPkmn")
            .Replace("{STR_VAR_1}",Name(state.Party.Slots[_partySlot]!)).Replace("{STR_VAR_3}","move"):_relearnText.Text;
        return new(_relearnState,Array.AsReadOnly(_relearnMoves.Select(CampaignPokemonSummary.MoveView).ToArray()),
            _relearnSelection,_relearnScroll,_relearnContest,
            list?message:message[.._relearnText.VisibleCharacters],message,list||_relearnText.Complete,
            !list&&_relearnAwaitPress,_relearnState=="YesNo"?_relearnYes:null,_relearnHm);
    }

    public void TickSourceUi()
    {
        if (TickPokenavMap()) return;
        if (TickPokedexField()) return;
        if (TickKeyItemField()) return;
        if (TickMailPreview() || TickMailEditor()) return;
        if(_page=="Notice" && _fieldNoticeText is {} text)
        {text.Tick(SourceOptions);_revision++;return;}
        if(FieldItems?.Pending==true)
        {
            if(FieldItems.Tick() is {} message)Notice(message,"Bag");
            return;
        }
        if (_page == "Pokedex") TickPokedex();
        if(TickStorageRelease()||TickBoxScroll()||TickWallpaperChange()||TickStorageItemInfo()||TickStorageGroup()||
            TickStorageWithdraw()||TickStorageItemMotion())return;
        if(_page is not ("Relearn" or "SummaryRelearnPick"))return;
        if(_relearnState=="Message")
        {
            _relearnText.Tick(SourceOptions);
            if(_relearnText.Complete&&!_relearnAwaitPress)AdvanceRelearnPage();
            _revision++;
        }
        else if(_relearnState=="WaitFanfare"&&SourceFanfare!.Complete(_relearnOwner))ReturnFromLesson();
    }

    private bool HandleRelearner(CampaignMenuCommand command)
    {
        if(_page is not ("Relearn" or "SummaryRelearnPick"))return false;
        if(_page=="SummaryRelearnPick")
        {
            if(_relearnHm is not null)
            {if(command is CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)_relearnHm=null;}
            else if(command is CampaignMenuCommand.Left or CampaignMenuCommand.Right)
                _summaryPage=Math.Clamp(_summaryPage+(command==CampaignMenuCommand.Left?-1:1),2,3);
            else if(command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
                _summarySelectedMove=(_summarySelectedMove!.Value+(command==CampaignMenuCommand.Up?4:1))%5;
            else if(command==CampaignMenuCommand.Cancel||command==CampaignMenuCommand.Confirm&&_summarySelectedMove==4)
            {Set("Relearn");ShowRelearnText("gText_StopLearningMove2","StopLearning");}
            else if(command==CampaignMenuCommand.Confirm)
            {
                int slot=_summarySelectedMove!.Value;
                if(!_reminder!.CanReplace(slot))_relearnHm=RelearnerText.Get("gText_HMMovesCantBeForgotten2");
                else
                {
                    _relearnReplacement=slot;
                    string forgotten=CampaignSummaryMetadata.Instance.Move(state.Party.Slots[_partySlot]!.Moves[slot].MoveId).Name;
                    Set("Relearn");ShowRelearnText("gText_12PoofForgotMove","CommitReplacement",forgotten);
                }
            }
        }
        else if(_relearnState=="List")
        {
            if(command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
            {
                var next=CampaignSourceUi.ListStep(_relearnSelection,_relearnScroll,_relearnMoves.Length+1,command==CampaignMenuCommand.Down,6);
                if(next.Selection!=_relearnSelection)SourceSounds!.Play(_relearnOwner,"SE_SELECT");
                (_relearnSelection,_relearnScroll)=next;
            }
            else if(command is CampaignMenuCommand.Left or CampaignMenuCommand.Right)_relearnContest=!_relearnContest;
            else if(command==CampaignMenuCommand.Cancel||command==CampaignMenuCommand.Confirm&&_relearnSelection==_relearnMoves.Length)
                ShowRelearnText("gText_MoveRelearnerStop","StopRelearner");
            else if(command==CampaignMenuCommand.Confirm)
            {
                ValidateRelearnMember();
                var selected=_relearnMoves[_relearnSelection];
                if(!BattleState.HasPrimaryHandler(selected))
                {
                    string name=CampaignSummaryMetadata.Instance.Move((int)selected).Name;
                    Notice("Battle support is missing\nfor "+name+".","Relearn");
                    _revision++;
                    return true;
                }
                _reminder=MoveLearningSession.ForReminder(_relearnMember!.Moves.Select(m=>(MoveId)m.MoveId),_relearnMoves[_relearnSelection]);
                ShowRelearnText("gText_MoveRelearnerTeachMoveConfirm","Teach");
            }
        }
        else if(_relearnState=="Message"&&command is CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)
        {
            if(!_relearnText.Complete)_relearnText.RevealToNextPause();
            else AdvanceRelearnPage();
        }
        else if(_relearnState=="YesNo")
        {
            if(command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)_relearnYes=command==CampaignMenuCommand.Up;
            else if(command is CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)
                AnswerRelearn(command==CampaignMenuCommand.Confirm&&_relearnYes);
        }
        _revision++;return true;
    }

    private void ShowRelearnText(string key,string after,string? moveName=null)
    {
        string text=RelearnerText.Get(key).Replace("{STR_VAR_1}",Name(state.Party.Slots[_partySlot]!))
            .Replace("{STR_VAR_2}",moveName??(_reminder?.PendingMove is {} move?CampaignSummaryMetadata.Instance.Move((int)move).Name:""));
        _relearnPages=text.Split('\f');_relearnPage=0;_relearnAfter=after;LoadRelearnPage();
    }
    private void LoadRelearnPage()
    {
        string page=_relearnPages[_relearnPage];
        _relearnAwaitPress=_relearnPage+1<_relearnPages.Length||page.Contains("{PAUSE_UNTIL_PRESS}",StringComparison.Ordinal);
        _relearnText.Load(page.Replace("{PAUSE_UNTIL_PRESS}",""),cue=>SourceSounds!.Play(_relearnOwner,cue));
        _relearnState="Message";
    }
    private void AdvanceRelearnPage()
    {
        if(++_relearnPage<_relearnPages.Length){LoadRelearnPage();return;}
        switch(_relearnAfter)
        {
            case "Teach":case "Replace":case "StopLearning":case "StopRelearner":_relearnState="YesNo";_relearnYes=true;break;
            case "ShowPicker":_relearnState="Pick";_summaryPage=2;_summarySelectedMove=0;_summarySwapFrom=null;Set("SummaryRelearnPick");break;
            case "CommitReplacement": CommitLesson(_relearnReplacement); break;
            case "FreeFanfare":SourceFanfare!.Play(_relearnOwner,"MUS_LEVEL_UP");_relearnState="WaitFanfare";break;
            case "Finished":ReturnFromLesson();break;
            default:throw new InvalidOperationException("Unknown Move Relearner continuation.");
        }
    }
    private void AnswerRelearn(bool yes)
    {
        switch(_relearnAfter)
        {
            case "Teach":
                if(!yes){ReturnFromLesson();break;}
                if (_relearnMember!.Moves.Count < 4)
                    CommitLesson(null);
                else ShowRelearnText("gText_PkmnNeedsToReplaceMove","Replace");
                break;
            case "Replace":ShowRelearnText(yes?"gText_WhichMoveToForget":"gText_StopLearningMove2",yes?"ShowPicker":"StopLearning");break;
            case "StopLearning":ShowRelearnText(yes?"gText_MoveNotLearned":"gText_WhichMoveToForget",yes?"Finished":"ShowPicker");break;
            case "StopRelearner":if(yes){EndRelearner();_summaryPage=_relearnReturnPage;_summarySelectedMove=null;Set("Summary");}else ReturnFromLesson();break;
            default:throw new InvalidOperationException("Unknown Move Relearner question.");
        }
    }
    private void ValidateRelearnMember()
    {
        if(!ReferenceEquals(state.Party.Slots[_partySlot],_relearnMember))
            throw new InvalidOperationException("The Move Relearner party member changed outside its owner.");
    }
    private void CommitLesson(int? replacement)
    {
        var member = _relearnMember!;
        var move = _reminder!.PendingMove ?? throw new InvalidOperationException("No pending lesson.");
        if (_teachingMachine is null) ValidateRelearnMember();
        else if (!ReferenceEquals(state.Party.Slots[_partySlot], member) || SelectedBagQuantity == 0)
        {
            EndRelearner();
            Notice("The party or BAG changed.\nTry again.", "Bag");
            return;
        }
        if (_teachingMachine is null && !EligibleReminders(member).Contains(move))
            throw new InvalidOperationException("Reminder is no longer eligible.");

        // Resolve on the private learning session and validate the full candidate before spending the TM.
        _reminder.Resolve(replacement);
        var moves = MovePpPersistence.Learn(member.Moves, _reminder.Moves);
        var updated = (member with { Moves = Array.AsReadOnly(moves) }).Validate();
        var name = CampaignSummaryMetadata.Instance.Move((int)move).Name;
        if (_teachingMachine is { Consumable: true } machine && !state.Inventory.TryRemove(machine.Item, 1))
        {
            EndRelearner();
            Notice("The item is no longer in the BAG.", "Bag");
            return;
        }
        state.Party.UpdateSlot(_partySlot, _ => updated);
        _relearnMember = updated;
        ShowRelearnText("gText_PkmnLearnedMove4", replacement is null ? "FreeFanfare" : "Finished", name);
    }

    private void ReturnFromLesson()
    {
        if (_teachingMachine is not null)
        {
            EndRelearner();
            _summarySelectedMove = null;
            Set("Bag");
            return;
        }
        _relearnMoves=EligibleReminders(state.Party.Slots[_partySlot]!).ToArray();
        _relearnSelection=Math.Min(_relearnSelection,_relearnMoves.Length);
        _relearnScroll=Math.Min(_relearnScroll,Math.Max(0,_relearnMoves.Length+1-6));
        _reminder=null;_relearnState="List";_relearnHm=null;Set("Relearn");
    }
    private void EndRelearner()
    {SourceFanfare?.Cancel(_relearnOwner);_teachingMachine=null;_reminder=null;_relearnMember=null;_relearnHm=null;}
}

internal static class RelearnerText
{
    private sealed record Document(int Schema,Dictionary<string,string> Strings,Dictionary<string,bool> Flags);
    private static readonly Document Data=Load();
    private static Document Load()
    {
        var data = ApplicationData.Read<Document>("move-relearner-ui.json");
        if(data.Schema!=1||!data.Flags["P_SUMMARY_MOVE_RELEARNER_FULL_PP"]||data.Flags.Any(p=>p.Key!="P_SUMMARY_MOVE_RELEARNER_FULL_PP"&&p.Value))
            throw new NotSupportedException("Unrepresented Move Relearner configuration.");
        return data;
    }
    internal static string Get(string key)=>Data.Strings[key];
}
