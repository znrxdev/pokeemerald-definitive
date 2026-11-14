using Godot;
using Emerald.Application;

/// <summary>Native-resolution view of Application menus; never mutates campaign values.</summary>
public partial class CampaignServicesOverlay001 : Control
{
    public CampaignMenuView001? View {get;private set;}
    private SourceBitmapFont066 _font=null!;
    private NativeWindow001 _window=null!;
    public int WindowFrame {get;set;}
#if DEBUG
    internal PokedexFieldTransitionView002? PokedexFieldRenderedFrame002 { get; private set; }
#endif
    public override void _Ready(){Size=new(240,160);TextureFilter=TextureFilterEnum.Nearest;MouseFilter=MouseFilterEnum.Ignore;_font=new();_window=new();_source=new();Visible=false;}
    public void Present(CampaignMenuView001? view,PokemonNicknameView005? nickname=null)
    {
        if (View?.MailPreview002 is not null && view?.MailPreview002 is null) _pcPalette005.Clear();
        if (View?.Pokedex?.InfoTransition002 is not null && view?.Pokedex?.InfoTransition002 is null) _pcPalette005.Clear();
        if (View?.PokedexFieldTransition002 is not null && view?.PokedexFieldTransition002 is null) _pcPalette005.Clear();
        ObservePcFade005(view,nickname??view?.Nickname);
        ObservePcPresentation005(view);
        if(view?.Page is "Bag"or"GiveBag"or"BagAction"or"BattleBagAction"or"Deposit"or"Sell"or"MoveBag"or"SortBag"or"BagSortNotice"or"BerryPlantBag002"&&View?.Page is not("Bag"or"GiveBag"or"BagAction"or"BattleBagAction"or"Deposit"or"Sell"or"MoveBag"or"SortBag"or"BagSortNotice"or"BerryPlantBag002"))_bagEpoch001=_sourceTicks;
        if (view?.Page == "Mailbox002" && View?.Page != "Mailbox002") _mailboxEpoch002 = _sourceTicks;
        if (IsSourcePartyPage001(view?.Page) && !IsSourcePartyPage001(View?.Page)) _partyEpoch001 = _sourceTicks;
        View=view;_nicknameView005=nickname??view?.Nickname;Visible=view is not null||_nicknameView005 is not null;QueueRedraw();
    }
    private static bool IsSourcePartyPage001(string? page) => page is "Party" or "PartyAction" or "HeldItem" or
        "Swap" or "ItemTarget" or "GiveTarget" or "MoveHeld" or "PartyNotice" or "ReplaceHeldIntro" or "ReplaceHeld" or
        "PartyMail002" or "MailSend002" or "MailDiscard002" or "MailboxGive002";

    private void Text(string value,int x,int y,int width,bool light=false)=>_font.Draw(this,BattleLayout001.Fit(value,width,_font.Measure),x,y,light:light);
    public override void _Draw()
    {
        if(_font is null)return;
#if DEBUG
        PokedexFieldRenderedFrame002 = View?.PokedexFieldTransition002;
#endif
        SourceRenderTicks001=_sourceTicks;
        var view=PcFadeBusy005&&!_pcFadeIn005?_pcFadeFrom005:PcPresentedView005();
        if(PcFadeBusy005&&_pcFadeIn005&&view is {Page:"Storage",Storage:{} storage})
            view=view with{Storage=storage with{Notice=null}};
        DrawPage005(view,PcFadeBusy005&&!_pcFadeIn005?_pcFadeNickname005:_nicknameView005);
        DrawPcScreenWindow005();
    }
    private void DrawPage005(CampaignMenuView001? view,PokemonNicknameView005? nickname)
    {
        if(DrawSourceNickname005(nickname))return;
        if(view is not{} v)return;
        if(v.Page=="KeyItemField002")return;
        if (v.PokedexFieldTransition002?.Phase is PokedexFieldPhase002.LoadingDex or PokedexFieldPhase002.RestoringField)
        {
            base.DrawRect(new Rect2(0, 0, 240, 160), Colors.Black);
            return;
        }
        if (v.Page == "MailRead002") { DrawMailPreview002(v); return; }
        if (v.Page == "MailWrite002") return;
        if(v.Pokedex is { } pokedex){DrawPokedex002(v.Avatar,pokedex);return;}
        if(v.Page=="StorageGiveBag"){DrawSourceBag001(v with{Page="GiveBag"});return;}
        if(DrawSourceFieldPause008(v)||DrawSourceCommerce005(v)||DrawSourceBag001(v)||DrawSourceParty001(v)||DrawSourceMailbox002(v)||DrawSourcePc005(v)||DrawSourceRelearner005(v)||DrawSourceSummary005(v))return;
        DrawRect(new(0,0,240,160),new Color("d8e8d0"));
        DrawRect(new(0,0,240,23),new Color("386858"));Text(v.Title,10,4,222,true);
        if(v.Entries.Count>0)
        {
            int count=v.Page=="Party"?6:v.Details.Count>0?5:7;
            int start=v.Selection/count*count;
            _window.Draw(this,new(4,25,232,count*16+8),WindowFrame);
            for(int i=start;i<Math.Min(v.Entries.Count,start+count);i++)
            {
                int y=29+(i-start)*16;if(i==v.Selection)SourceCursor(10,y,standard:true);
                Text(v.Entries[i],21,y,209);
            }
            if(start>0)Text("^",225,26,9);
            if(start+count<v.Entries.Count)Text("v",225,29+(count-1)*16,9);
        }
        int top=v.Entries.Count==0?29:119;
        int limit=v.Entries.Count==0?7:2;
        foreach(string line in v.Details.SelectMany(d=>FrontendCanvas001.Wrap(d,218,_font.Measure)).Take(limit))
        {Text(line,10,top,220);top+=16;}
        if(v.Page is "Bag" or "Deposit" or "Sell")Text("<  POCKET  >",131,4,100,true);
        if(v.Page=="Summary")Text("< PAGE >   B: BACK",10,143,220);
    }
}
