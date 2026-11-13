using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class CampaignServicesOverlay001
{
    private bool? _pcOpening005;
    private int _pcScreenTick005;
    private CampaignMenuView001? _pcClosingView005;
    private (uint Personality, SpeciesId Species)? _pcPortraitIdentity005;
    private int _pcMosaicElapsed005 = SourcePcVisualRules005.PortraitMosaicTicks;
    private int? _pcPartyTick005;
    private bool _pcPartyOpening005;
    private StorageView005? _pcPartyPrevious005;
    private readonly Dictionary<(string Portrait,int Size),Texture2D> _pcMosaicTextures005=[];

    public bool PcScreenBusy005 => _pcOpening005.HasValue || _pcPartyTick005.HasValue || PcCursorBusy005 || PcFadeBusy005;
    public bool PcMosaicBusy005 => _pcMosaicElapsed005 < SourcePcVisualRules005.PortraitMosaicTicks;
    public PcScreenWindow005? PcWindow005 => _pcOpening005 is {} opening
        ? SourcePcVisualRules005.ScreenWindow(opening,_pcScreenTick005) : null;
    public bool? PcOpening005 => _pcOpening005;
    public int PcMosaicSize005 => SourcePcVisualRules005.PortraitMosaicSize(_pcMosaicElapsed005);
    public int? PcPartyOffset005 => _pcPartyTick005 is {} tick ? _pcPartyOpening005?-160+8*tick:-8*tick : null;

    private void ObservePcPresentation005(CampaignMenuView001? next)
    {
        if (next is null)
        {
            _pcOpening005 = null;
            _pcClosingView005 = null;
            _pcMosaicElapsed005 = SourcePcVisualRules005.PortraitMosaicTicks;
            _pcPortraitIdentity005 = null;
            _pcPartyTick005 = null;
            _pcPartyPrevious005 = null;
            _pcCursorPrevious005 = _pcCursorTarget005 = null;
            return;
        }
        if (next?.Page == "Storage" && View?.Page == "StorageMenu")
        {
            _pcOpening005 = true;
            _pcScreenTick005 = 0;
            _pcClosingView005 = null;
            _pcMosaicElapsed005 = SourcePcVisualRules005.PortraitMosaicTicks;
            _pcPortraitIdentity005 = PortraitIdentity005(next.Storage);
        }
        else if (View?.Page == "Storage" && next?.Page == "StorageMenu")
        {
            _pcOpening005 = false;
            _pcScreenTick005 = 0;
            _pcClosingView005 = View with { Storage = View.Storage! with { ExitPrompt = null, Notice = null } };
        }
        else if (next?.Page == "Storage" && View?.Page == "Storage" &&
                 next.Storage is { Withdrawal: null } current && View.Storage is { Withdrawal: null } previous &&
                 current.PartyVisible != previous.PartyVisible)
        {
            _pcPartyTick005 = 0;
            _pcPartyOpening005 = current.PartyVisible;
            _pcPartyPrevious005 = previous;
        }
        else if (next is not null && BeginPcCursor005(next)) { }
        else if (next?.Page == "Storage" && View?.Page == "Storage" &&
                 _pcPartyTick005 is null &&
                 !PcCursorBusy005 &&
                 next.Storage?.BoxScroll is null &&
                 PortraitIdentity005(next.Storage) != _pcPortraitIdentity005)
        {
            _pcPortraitIdentity005 = PortraitIdentity005(next.Storage);
            _pcMosaicElapsed005 = 0;
        }
    }

    private static (uint,SpeciesId)? PortraitIdentity005(StorageView005? view)
    {
        var member = view?.Held ?? view?.Selected;
        return member is null ? null : (member.Personality,member.Pokemon.Species);
    }

    private void TickPcPresentation005()
    {
        TickPcFade005();
        if (_pcOpening005.HasValue && ++_pcScreenTick005 >= SourcePcVisualRules005.ScreenEffectTicks)
        {
            _pcOpening005 = null;
            _pcClosingView005 = null;
        }
        if (PcMosaicBusy005) _pcMosaicElapsed005++;
        TickPcCursor005();
        if (_pcPartyTick005 is { } partyTick)
        {
            _pcPartyTick005 = partyTick + 1 < 20 ? partyTick + 1 : null;
            if (_pcPartyTick005 is null)
            {
                if (_pcPartyPrevious005 is {} from && View?.Storage is {} to &&
                    (from.Area!=to.Area||from.Position!=to.Position))
                {
                    _pcCursorPrevious005=from;
                    _pcCursorTarget005=to;
                    _pcCursorElapsed005=0;
                }
                _pcPartyPrevious005 = null;
            }
        }
    }

    private CampaignMenuView001? PcPresentedView005()
    {
        var view = _pcClosingView005 ?? View;
        if (_pcCursorPrevious005 is {} previousCursor && view?.Storage is {} cursorStorage)
            return view with { Storage = cursorStorage with
            { Area=previousCursor.Area, Position=previousCursor.Position, Selected=previousCursor.Selected } };
        if (_pcPartyTick005 is not { } tick || view?.Storage is not { } storage || _pcPartyPrevious005 is not { } previous)
            return view;
        int offset = _pcPartyOpening005 ? -160 + 8*tick : -8*tick;
        return view with { Storage = storage with
        {
            PartyVisible = true, Party = _pcPartyOpening005 ? storage.Party : previous.Party,
            Area = previous.Area, Position = previous.Position, Selected = previous.Selected,
            Withdrawal = new(offset,0)
        }};
    }

    private void DrawPcScreenWindow005()
    {
        if (_pcOpening005 is not { } opening) return;
        var window = SourcePcVisualRules005.ScreenWindow(opening,_pcScreenTick005);
        DrawRect(new(0,0,240,window.Top),Colors.Black);
        DrawRect(new(0,window.Bottom,240,160-window.Bottom),Colors.Black);
        DrawRect(new(0,window.Top,window.Left,window.Bottom-window.Top),Colors.Black);
        DrawRect(new(window.Right,window.Top,240-window.Right,window.Bottom-window.Top),Colors.Black);
        if (window.White)
            DrawRect(new(window.Left,window.Top,window.Right-window.Left,window.Bottom-window.Top),Colors.White);
    }

    private Texture2D StoragePortrait005(PartyPokemon member)
    {
        var species = SpeciesCatalog.Get(member.Pokemon.Species);
        var gender = BattleCardData001.Gender(member.Personality, species.GenderRatio);
        string portrait = SourceBattleSpecies002.PortraitKey(species.Id, gender, PokemonAppearanceRules002.IsShiny(member)==true);
        var original = SummaryTexture005(portrait);
        int size = SourcePcVisualRules005.PortraitMosaicSize(_pcMosaicElapsed005);
        if (size == 1) return original;
        var key = (portrait,size);
        if (_pcMosaicTextures005.TryGetValue(key,out var cached)) return cached;
        using var source = original.GetImage();
        using var picture = Image.CreateEmpty(64,64,false,Image.Format.Rgba8);
        picture.Fill(Colors.Transparent);
        for (int y=0;y<64;y++)
        for (int x=0;x<64;x++)
        {
            // The native renderer mosaics global OBJ coordinates. The
            // original display sprite's top-left is (8,16).
            int sx=(x+8)/size*size-8, sy=(y+16)/size*size-16;
            if(sx>=0&&sy>=0) picture.SetPixel(x,y,source.GetPixel(sx,sy));
        }
        return _pcMosaicTextures005[key]=ImageTexture.CreateFromImage(picture);
    }
}
