using Emerald.Application;
using Godot;

public partial class CampaignServicesOverlay : INativePaletteCanvas
{
    private SourcePaletteFade? _pcFade;
    private CampaignMenuView? _pcFadeFrom;
    private PokemonNicknameView? _pcFadeNickname;
    private bool _pcFadeIn;
    private int _pcFadeReturnDelay;
    private readonly NativePaletteCache _pcPalette=new();
    public bool PcFadeBusy=>_pcFade is not null;
    public PcFadeFrame? PcFadeTrace=>_pcFade is {} fade?new(
        _pcFadeIn?"In":"Out",PcSubscreen(_pcFadeFrom,_pcFadeNickname)!,
        PcSubscreen(View,_nicknameView)!,fade.Background,fade.Sprites,fade.Updates):null;
    public event Action<PcFadeFrame>? PcFadeSampled;

    private static string? PcSubscreen(CampaignMenuView? view,PokemonNicknameView? nickname)=>view?.Page switch
    {
        "StorageSummary"=>"Summary",
        "StorageGiveBag"=>"Bag",
        "Storage"=>nickname?.BoxName==true?"Name":"PC",
        _=>null
    };

    private void ObservePcFade(CampaignMenuView? next,PokemonNicknameView? nickname)
    {
        if(next is null){ResetPcFade();return;}
        if(PcFadeBusy)return;
        string? from=PcSubscreen(View,_nicknameView),to=PcSubscreen(next,nickname);
        if(from is null||to is null||from==to||from!="PC"&&to!="PC")return;
        _pcFadeFrom=View;
        if(from=="PC"&&View?.Storage is {} storage)
            _pcFadeFrom=View with{Storage=storage with{Actions=[],BoxOptions=null,Notice=null}};
        _pcFadeNickname=_nicknameView;
        _pcFadeIn=false;
        _pcFadeReturnDelay=to=="PC"?-1:0;
        _pcFade=new(0,16);
    }

    private void TickPcFade()
    {
        if(_pcFade is not {} fade)return;
        fade.Tick();
        if(PcFadeSampled is {} sampled&&PcFadeTrace is {} trace)sampled(trace);
        if(fade.Active)return;
        if(!_pcFadeIn)
        {
            _pcFadeIn=true;
            _pcFade=new(16,0,_pcFadeReturnDelay);
        }
        else ResetPcFade();
    }

    private void ResetPcFade()
    {
        _pcFade=null;_pcFadeFrom=null;_pcFadeNickname=null;
        _pcPalette.Clear();
    }

    public Texture2D PaletteTexture(Texture2D texture,bool sprite=false)
    {
        int coefficient=PaletteCoefficient(sprite);
        return _pcPalette.Texture(texture,coefficient);
    }

    public Color PaletteColor(Color color,bool sprite=false)
    {
        int coefficient=PaletteCoefficient(sprite);
        return NativePaletteCache.Color(color,coefficient);
    }

    private int PaletteCoefficient(bool sprite)
    {
        if (_pcFade is { } pc) return sprite ? pc.Sprites : pc.Background;
        if (View?.PokedexFieldTransition is { } field) return sprite ? field.SpriteFade : field.BackgroundFade;
        if (View?.KeyItemFieldTransition is { } item) return sprite ? item.SpriteFade : item.BackgroundFade;
        if (View?.Pokedex?.InfoTransition is { } dex) return sprite ? dex.OtherSpriteFade : dex.BackgroundFade;
        return View?.MailPreview is { } mail ? sprite ? mail.SpriteFade : mail.BackgroundFade : 0;
    }

    private new void DrawTexture(Texture2D texture,Vector2 position,Color? modulate=null)=>
        base.DrawTexture(PaletteTexture(texture),position,modulate);
    private new void DrawTextureRectRegion(Texture2D texture,Rect2 rect,Rect2 source,Color? modulate=null,bool transpose=false,bool clipUv=true)=>
        base.DrawTextureRectRegion(PaletteTexture(texture),rect,source,modulate,transpose,clipUv);
    private new void DrawRect(Rect2 rect,Color color,bool filled=true,float width=-1,bool antialiased=false)=>
        base.DrawRect(rect,PaletteColor(color),filled,width,antialiased);
    private void DrawObjTexture(Texture2D texture,Vector2 position)=>base.DrawTexture(PaletteTexture(texture,true),position);
    private void DrawObjRegion(Texture2D texture,Rect2 rect,Rect2 source)=>base.DrawTextureRectRegion(PaletteTexture(texture,true),rect,source);
}

public sealed record PcFadeFrame(string Phase,string From,string To,int Background,int Sprites,int Updates);
