using Emerald.Core;

namespace Emerald.Application;

public sealed partial class CampaignMenuSession001
{
    private int _sourceMenuResult005=127;
    public int SourceMenuResult005=>_sourceMenuResult005;
    private int _storageMenuSelection005;
    private int _decorationSelection008;

    private string? SourcePcMessage005()=>_page switch
    {
        "PCMain"=>"Which PC should be accessed?",
        "BedroomPC" or "PlayerPC"=>SourcePcUi005.Text("gText_WhatWouldYouLike").Replace("{PAUSE_UNTIL_PRESS}",""),
        "ItemStorage"=>SourcePcUi005.ItemDescription(_selected),
        "StorageMenu"=>SourcePcUi005.StorageMenu[_selected].Description,
        "PcNotice"=>_notice,
        "Decoration"=>SourcePcUi005.DecorationDescription008(_selected),
        "MailboxAction002"=>$"What would you like to do with\n{_mailboxLetter002!.Author}'s MAIL?",
        "MailboxErase002"=>"The message will be lost.\nIs that okay?",
        _=>null
    };

    private bool HandlePcMenus005(CampaignMenuCommand001 command)
    {
        if(_page=="PCMain")
        {
            if(command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
                _selected=Math.Clamp(_selected+(command==CampaignMenuCommand001.Up?-1:1),0,2);
            else if(command is CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)
            {_sourceMenuResult005=command==CampaignMenuCommand001.Cancel?SourcePcUi005.CancelResult:_selected;Close();}
            else return true;
            _revision++;return true;
        }
        if(_page=="StorageMenu")
        {
            if(command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
                _selected=(_selected+(command==CampaignMenuCommand001.Up?4:1))%5;
            else if(command==CampaignMenuCommand001.Cancel||command==CampaignMenuCommand001.Confirm&&_selected==4)Close();
            else if(command==CampaignMenuCommand001.Confirm)
            {
                _storageMenuSelection005=_selected;
                string option=SourcePcUi005.StorageMenu[_selected].Id;
                if(option=="OPTION_DEPOSIT"&&state.Party.Count==1)
                    PcNotice005(SourcePcUi005.Text("gText_JustOnePkmn"),"StorageMenu");
                else if(option=="OPTION_WITHDRAW"&&state.Party.Count==PartyState.MaxPartySize)
                    PcNotice005(SourcePcUi005.Text("gText_PartyFull"),"StorageMenu");
                else OpenStorage005(option);
            }
            _revision++;return true;
        }
        if(_page=="PcNotice")
        {
            if(command is CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)
            {
                if (_return == "Mailbox002") ReturnMailbox002();
                else
                {
                    Set(_return);
                    if(_return=="StorageMenu")_selected=_storageMenuSelection005;
                    else if(_return=="Decoration")_selected=_decorationSelection008;
                }
            }
            _revision++;return true;
        }
        return HandleStorage005(command);
    }
    private void PcNotice005(string message,string destination)
    {_notice=message.Replace("{PAUSE_UNTIL_PRESS}","");_return=destination;Set("PcNotice");}
}
