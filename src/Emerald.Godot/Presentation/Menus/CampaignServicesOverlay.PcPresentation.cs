using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class CampaignServicesOverlay
{
    private bool? _pcOpening;
    private int _pcScreenTick;
    private CampaignMenuView? _pcClosingView;
    private (uint Personality, SpeciesId Species)? _pcPortraitIdentity;
    private int _pcMosaicElapsed = SourcePcVisualRules.PortraitMosaicTicks;
    private int? _pcPartyTick;
    private bool _pcPartyOpening;
    private StorageView? _pcPartyPrevious;
    private readonly Dictionary<(string Portrait,int Size),Texture2D> _pcMosaicTextures=[];

    public bool PcScreenBusy => _pcOpening.HasValue || _pcPartyTick.HasValue || PcCursorBusy || PcFadeBusy;
    public bool PcMosaicBusy => _pcMosaicElapsed < SourcePcVisualRules.PortraitMosaicTicks;
    public PcScreenWindow? PcWindow => _pcOpening is {} opening
        ? SourcePcVisualRules.ScreenWindow(opening,_pcScreenTick) : null;
    public bool? PcOpening => _pcOpening;
    public int PcMosaicSize => SourcePcVisualRules.PortraitMosaicSize(_pcMosaicElapsed);
    public int? PcPartyOffset => _pcPartyTick is {} tick ? _pcPartyOpening?-160+8*tick:-8*tick : null;

    private void ObservePcPresentation(CampaignMenuView? next)
    {
        if (next is null)
        {
            _pcOpening = null;
            _pcClosingView = null;
            _pcMosaicElapsed = SourcePcVisualRules.PortraitMosaicTicks;
            _pcPortraitIdentity = null;
            _pcPartyTick = null;
            _pcPartyPrevious = null;
            _pcCursorPrevious = _pcCursorTarget = null;
            return;
        }
        if (next?.Page == "Storage" && View?.Page == "StorageMenu")
        {
            _pcOpening = true;
            _pcScreenTick = 0;
            _pcClosingView = null;
            _pcMosaicElapsed = SourcePcVisualRules.PortraitMosaicTicks;
            _pcPortraitIdentity = PortraitIdentity(next.Storage);
        }
        else if (View?.Page == "Storage" && next?.Page == "StorageMenu")
        {
            _pcOpening = false;
            _pcScreenTick = 0;
            _pcClosingView = View with { Storage = View.Storage! with { ExitPrompt = null, Notice = null } };
        }
        else if (next?.Page == "Storage" && View?.Page == "Storage" &&
                 next.Storage is { Withdrawal: null } current && View.Storage is { Withdrawal: null } previous &&
                 current.PartyVisible != previous.PartyVisible)
        {
            _pcPartyTick = 0;
            _pcPartyOpening = current.PartyVisible;
            _pcPartyPrevious = previous;
        }
        else if (next is not null && BeginPcCursor(next)) { }
        else if (next?.Page == "Storage" && View?.Page == "Storage" &&
                 _pcPartyTick is null &&
                 !PcCursorBusy &&
                 next.Storage?.BoxScroll is null &&
                 PortraitIdentity(next.Storage) != _pcPortraitIdentity)
        {
            _pcPortraitIdentity = PortraitIdentity(next.Storage);
            _pcMosaicElapsed = 0;
        }
    }

    private static (uint,SpeciesId)? PortraitIdentity(StorageView? view)
    {
        var member = view?.Held ?? view?.Selected;
        return member is null ? null : (member.Personality,member.Pokemon.Species);
    }

    private void TickPcPresentation()
    {
        TickPcFade();
        if (_pcOpening.HasValue && ++_pcScreenTick >= SourcePcVisualRules.ScreenEffectTicks)
        {
            _pcOpening = null;
            _pcClosingView = null;
        }
        if (PcMosaicBusy) _pcMosaicElapsed++;
        TickPcCursor();
        if (_pcPartyTick is { } partyTick)
        {
            _pcPartyTick = partyTick + 1 < 20 ? partyTick + 1 : null;
            if (_pcPartyTick is null)
            {
                if (_pcPartyPrevious is {} from && View?.Storage is {} to &&
                    (from.Area!=to.Area||from.Position!=to.Position))
                {
                    _pcCursorPrevious=from;
                    _pcCursorTarget=to;
                    _pcCursorElapsed=0;
                }
                _pcPartyPrevious = null;
            }
        }
    }

    private CampaignMenuView? PcPresentedView()
    {
        var view = _pcClosingView ?? View;
        if (_pcCursorPrevious is {} previousCursor && view?.Storage is {} cursorStorage)
            return view with { Storage = cursorStorage with
            { Area=previousCursor.Area, Position=previousCursor.Position, Selected=previousCursor.Selected } };
        if (_pcPartyTick is not { } tick || view?.Storage is not { } storage || _pcPartyPrevious is not { } previous)
            return view;
        int offset = _pcPartyOpening ? -160 + 8*tick : -8*tick;
        return view with { Storage = storage with
        {
            PartyVisible = true, Party = _pcPartyOpening ? storage.Party : previous.Party,
            Area = previous.Area, Position = previous.Position, Selected = previous.Selected,
            Withdrawal = new(offset,0)
        }};
    }

    private void DrawPcScreenWindow()
    {
        if (_pcOpening is not { } opening) return;
        var window = SourcePcVisualRules.ScreenWindow(opening,_pcScreenTick);
        DrawRect(new(0,0,240,window.Top),Colors.Black);
        DrawRect(new(0,window.Bottom,240,160-window.Bottom),Colors.Black);
        DrawRect(new(0,window.Top,window.Left,window.Bottom-window.Top),Colors.Black);
        DrawRect(new(window.Right,window.Top,240-window.Right,window.Bottom-window.Top),Colors.Black);
        if (window.White)
            DrawRect(new(window.Left,window.Top,window.Right-window.Left,window.Bottom-window.Top),Colors.White);
    }

    private Texture2D? StoragePortrait(PartyPokemon member)
    {
        var species = SpeciesCatalog.Get(member.Pokemon.Species);
        var gender = BattleCardData.Gender(member.Personality, species.GenderRatio);
        if (SpeciesPortrait(species.Id, gender, PokemonAppearanceRules.IsShiny(member) == true) is not { } original)
            return null;
        int size = SourcePcVisualRules.PortraitMosaicSize(_pcMosaicElapsed);
        if (size == 1) return original;
        var key = (original.ResourcePath,size);
        if (_pcMosaicTextures.TryGetValue(key,out var cached)) return cached;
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
        return _pcMosaicTextures[key]=ImageTexture.CreateFromImage(picture);
    }
}
