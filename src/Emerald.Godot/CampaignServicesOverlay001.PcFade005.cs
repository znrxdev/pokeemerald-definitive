using Emerald.Application;
using Godot;

public partial class CampaignServicesOverlay001 : INativePaletteCanvas005
{
    private SourcePaletteFade005? _pcFade005;
    private CampaignMenuView001? _pcFadeFrom005;
    private PokemonNicknameView005? _pcFadeNickname005;
    private bool _pcFadeIn005;
    private int _pcFadeReturnDelay005;
    private readonly NativePaletteCache008 _pcPalette005=new();
    public bool PcFadeBusy005=>_pcFade005 is not null;
    public PcFadeFrame005? PcFadeTrace005=>_pcFade005 is {} fade?new(
        _pcFadeIn005?"In":"Out",PcSubscreen005(_pcFadeFrom005,_pcFadeNickname005)!,
        PcSubscreen005(View,_nicknameView005)!,fade.Background,fade.Sprites,fade.Updates):null;
    public event Action<PcFadeFrame005>? PcFadeSampled005;

    private static string? PcSubscreen005(CampaignMenuView001? view,PokemonNicknameView005? nickname)=>view?.Page switch
    {
        "StorageSummary"=>"Summary",
        "StorageGiveBag"=>"Bag",
        "Storage"=>nickname?.BoxName==true?"Name":"PC",
        _=>null
    };

    private void ObservePcFade005(CampaignMenuView001? next,PokemonNicknameView005? nickname)
    {
        if(next is null){ResetPcFade005();return;}
        if(PcFadeBusy005)return;
        string? from=PcSubscreen005(View,_nicknameView005),to=PcSubscreen005(next,nickname);
        if(from is null||to is null||from==to||from!="PC"&&to!="PC")return;
        _pcFadeFrom005=View;
        if(from=="PC"&&View?.Storage is {} storage)
            _pcFadeFrom005=View with{Storage=storage with{Actions=[],BoxOptions=null,Notice=null}};
        _pcFadeNickname005=_nicknameView005;
        _pcFadeIn005=false;
        _pcFadeReturnDelay005=to=="PC"?-1:0;
        _pcFade005=new(0,16);
    }

    private void TickPcFade005()
    {
        if(_pcFade005 is not {} fade)return;
        fade.Tick();
        if(PcFadeSampled005 is {} sampled&&PcFadeTrace005 is {} trace)sampled(trace);
        if(fade.Active)return;
        if(!_pcFadeIn005)
        {
            _pcFadeIn005=true;
            _pcFade005=new(16,0,_pcFadeReturnDelay005);
        }
        else ResetPcFade005();
    }

    private void ResetPcFade005()
    {
        _pcFade005=null;_pcFadeFrom005=null;_pcFadeNickname005=null;
        _pcPalette005.Clear();
    }

    public Texture2D PaletteTexture005(Texture2D texture,bool sprite=false)
    {
        int coefficient=PaletteCoefficient002(sprite);
        return _pcPalette005.Texture(texture,coefficient);
    }

    public Color PaletteColor005(Color color,bool sprite=false)
    {
        int coefficient=PaletteCoefficient002(sprite);
        return NativePaletteCache008.Color(color,coefficient);
    }

    private int PaletteCoefficient002(bool sprite)
    {
        if (_pcFade005 is { } pc) return sprite ? pc.Sprites : pc.Background;
        if (View?.PokedexFieldTransition002 is { } field) return sprite ? field.SpriteFade : field.BackgroundFade;
        if (View?.KeyItemFieldTransition002 is { } item) return sprite ? item.SpriteFade : item.BackgroundFade;
        if (View?.Pokedex?.InfoTransition002 is { } dex) return sprite ? dex.OtherSpriteFade : dex.BackgroundFade;
        return View?.MailPreview002 is { } mail ? sprite ? mail.SpriteFade : mail.BackgroundFade : 0;
    }

    private new void DrawTexture(Texture2D texture,Vector2 position,Color? modulate=null)=>
        base.DrawTexture(PaletteTexture005(texture),position,modulate);
    private new void DrawTextureRectRegion(Texture2D texture,Rect2 rect,Rect2 source,Color? modulate=null,bool transpose=false,bool clipUv=true)=>
        base.DrawTextureRectRegion(PaletteTexture005(texture),rect,source,modulate,transpose,clipUv);
    private new void DrawRect(Rect2 rect,Color color,bool filled=true,float width=-1,bool antialiased=false)=>
        base.DrawRect(rect,PaletteColor005(color),filled,width,antialiased);
    private void DrawObjTexture005(Texture2D texture,Vector2 position)=>base.DrawTexture(PaletteTexture005(texture,true),position);
    private void DrawObjRegion005(Texture2D texture,Rect2 rect,Rect2 source)=>base.DrawTextureRectRegion(PaletteTexture005(texture,true),rect,source);
}

public sealed record PcFadeFrame005(string Phase,string From,string To,int Background,int Sprites,int Updates);
