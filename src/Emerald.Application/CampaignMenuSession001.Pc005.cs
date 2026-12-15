using Emerald.Core;

namespace Emerald.Application;

public sealed record StorageExitPrompt(bool ContinueQuestion, bool Yes);

public sealed partial class CampaignMenuSession
{
    private int _sourceMenuResult=127;
    public int SourceMenuResult=>_sourceMenuResult;
    private int _storageMenuSelection;
    private int _decorationSelection;

    private string? ResolvePcMessage()=>_page switch
    {
        "PCMain"=>"Which PC should be accessed?",
        "BedroomPC" or "PlayerPC"=>SourcePcUi.Text("gText_WhatWouldYouLike").Replace("{PAUSE_UNTIL_PRESS}",""),
        "ItemStorage"=>SourcePcUi.ItemDescription(_selected),
        "StorageMenu"=>SourcePcUi.StorageMenu[_selected].Description,
        "PcNotice"=>_notice,
        "Decoration"=>SourcePcUi.DecorationDescription(_selected),
        "MailboxAction002"=>$"What would you like to do with\n{_mailboxLetter!.Author}'s MAIL?",
        "MailboxErase002"=>"The message will be lost.\nIs that okay?",
        _=>null
    };

    private bool HandlePcMenus(CampaignMenuCommand command)
    {
        if(_page=="PCMain")
        {
            if(command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
                _selected=Math.Clamp(_selected+(command==CampaignMenuCommand.Up?-1:1),0,2);
            else if(command is CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)
            {_sourceMenuResult=command==CampaignMenuCommand.Cancel?SourcePcUi.CancelResult:_selected;Close();}
            else return true;
            _revision++;return true;
        }
        if(_page=="StorageMenu")
        {
            if(command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
                _selected=(_selected+(command==CampaignMenuCommand.Up?4:1))%5;
            else if(command==CampaignMenuCommand.Cancel||command==CampaignMenuCommand.Confirm&&_selected==4)Close();
            else if(command==CampaignMenuCommand.Confirm)
            {
                _storageMenuSelection=_selected;
                string option=SourcePcUi.StorageMenu[_selected].Id;
                if(option=="OPTION_DEPOSIT"&&state.Party.Count==1)
                    PcNotice(SourcePcUi.Text("gText_JustOnePkmn"),"StorageMenu");
                else if(option=="OPTION_WITHDRAW"&&state.Party.Count==PartyState.MaxPartySize)
                    PcNotice(SourcePcUi.Text("gText_PartyFull"),"StorageMenu");
                else OpenStorage(option);
            }
            _revision++;return true;
        }
        if(_page=="PcNotice")
        {
            if(command is CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)
            {
                if (_return == "Mailbox002") ReturnMailbox();
                else
                {
                    Set(_return);
                    if(_return=="StorageMenu")_selected=_storageMenuSelection;
                    else if(_return=="Decoration")_selected=_decorationSelection;
                }
            }
            _revision++;return true;
        }
        return HandleStorage(command);
    }
    private void PcNotice(string message,string destination)
    {_notice=message.Replace("{PAUSE_UNTIL_PRESS}","");_return=destination;Set("PcNotice");}

    private void BeginStorageExitPrompt(bool continueQuestion)
    {
        _storageExitPrompt = new(continueQuestion, true);
        PlayBoxSelect();
    }

    private bool HandleStorageExitPrompt(CampaignMenuCommand command)
    {
        if (_storageExitPrompt is not { } prompt) return false;
        if (command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
        {
            _storageExitPrompt = prompt with { Yes = command == CampaignMenuCommand.Up };
            PlayBoxSelect();
        }
        else if (command is CampaignMenuCommand.Cancel or CampaignMenuCommand.Confirm)
        {
            bool yes = command == CampaignMenuCommand.Confirm && prompt.Yes;
            _storageExitPrompt = null;
            if (yes != prompt.ContinueQuestion)
            {
                state.Party.CompactForPc();
                SourceSounds?.Play(_eventOwner??"storage-close", "SE_PC_OFF");
                Set("StorageMenu");
                _selected = _storageMenuSelection;
            }
        }
        _revision++;
        return true;
    }
}
