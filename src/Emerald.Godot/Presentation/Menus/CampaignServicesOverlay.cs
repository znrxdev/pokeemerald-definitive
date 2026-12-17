using Godot;
using Emerald.Application;

/// <summary>Native-resolution view of Application menus; never mutates campaign values.</summary>
public partial class CampaignServicesOverlay : Control
{
    public CampaignMenuView? View {get;private set;}
    private SourceBitmapFont _font=null!;
    private NativeWindow _window=null!;
    public int WindowFrame {get;set;}
#if DEBUG
    internal PokedexFieldTransitionView? PokedexFieldRenderedFrame { get; private set; }
#endif
    public override void _Ready(){Size=new(240,160);TextureFilter=TextureFilterEnum.Nearest;MouseFilter=MouseFilterEnum.Ignore;_font=new();_window=new();_source=new();Visible=false;}
    public void Present(CampaignMenuView? view,PokemonNicknameView? nickname=null)
    {
        if (View?.MailPreview is not null && view?.MailPreview is null) _pcPalette.Clear();
        if (View?.Pokedex?.InfoTransition is not null && view?.Pokedex?.InfoTransition is null) _pcPalette.Clear();
        if (View?.PokedexFieldTransition is not null && view?.PokedexFieldTransition is null) _pcPalette.Clear();
        ObservePcFade(view,nickname??view?.Nickname);
        ObservePcPresentation(view);
        if (IsSourceBagPage(view?.Page) && !IsSourceBagPage(View?.Page)) _bagEpoch = _sourceTicks;
        if (view?.Page == "Mailbox002" && View?.Page != "Mailbox002") _mailboxEpoch = _sourceTicks;
        if (IsSourcePartyPage(view?.Page) && !IsSourcePartyPage(View?.Page)) _partyEpoch = _sourceTicks;
        View=view;_nicknameView=nickname??view?.Nickname;Visible=view is not null||_nicknameView is not null;QueueRedraw();
    }
    private static bool IsSourceBagPage(string? page) => page is "Bag" or "GiveBag" or "BagAction" or
        "BattleBagAction" or "Deposit" or "Sell" or "MoveBag" or "SortBag" or "BagSortNotice" or "BerryPlantBag002";

    private static bool IsSourcePartyPage(string? page) => page is "Party" or "PartyAction" or "HeldItem" or
        "Swap" or "ItemTarget" or "GiveTarget" or "MoveHeld" or "PartyNotice" or "ReplaceHeldIntro" or "ReplaceHeld" or
        "PartyMail002" or "MailSend002" or "MailDiscard002" or "MailboxGive002";

    private void Text(string value,int x,int y,int width,bool light=false)=>_font.Draw(this,BattleLayout.Fit(value,width,_font.Measure),x,y,light:light);
    public override void _Draw()
    {
        if(_font is null)return;
#if DEBUG
        PokedexFieldRenderedFrame = View?.PokedexFieldTransition;
#endif
        SourceRenderTicks=_sourceTicks;
        var view=PcFadeBusy&&!_pcFadeIn?_pcFadeFrom:PcPresentedView();
        if(PcFadeBusy&&_pcFadeIn&&view is {Page:"Storage",Storage:{} storage})
            view=view with{Storage=storage with{Notice=null}};
        DrawPage(view,PcFadeBusy&&!_pcFadeIn?_pcFadeNickname:_nicknameView);
        DrawPcScreenWindow();
    }
    private void DrawPage(CampaignMenuView? view,PokemonNicknameView? nickname)
    {
        if(DrawSourceNickname(nickname))return;
        if(view is not{} v)return;
        if(v.Page=="KeyItemField002")return;
        if (v.PokedexFieldTransition?.Phase is PokedexFieldPhase.LoadingDex or PokedexFieldPhase.RestoringField)
        {
            base.DrawRect(new Rect2(0, 0, 240, 160), Colors.Black);
            return;
        }
        if (v.Page == "MailRead002") { DrawMailPreview(v); return; }
        if (v.Page == "MailWrite002") return;
        if(v.Pokedex is { } pokedex){DrawPokedex(v.Avatar,pokedex);return;}
        if(v.Page=="StorageGiveBag"){DrawSourceBag(v with{Page="GiveBag"});return;}
        if(DrawSourceFieldPause(v)||DrawSourceCommerce(v)||DrawSourceBag(v)||DrawSourceParty(v)||DrawSourceMailbox(v)||DrawSourcePc(v)||DrawSourceRelearner(v)||DrawSourceSummary(v))return;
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
        foreach(string line in v.Details.SelectMany(d=>SourceBitmapFont.Wrap(d,218,_font.Measure)).Take(limit))
        {Text(line,10,top,220);top+=16;}
        if(v.Page is "Bag" or "Deposit" or "Sell")Text("<  POCKET  >",131,4,100,true);
        if(v.Page=="Summary")Text("< PAGE >   B: BACK",10,143,220);
    }
}
