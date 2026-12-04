using System.Text.Json;
using System.Text.RegularExpressions;
using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class CampaignServicesOverlay001
{
    private const string SummaryRoot005 = "res://SummaryArt005/";
    private JsonDocument? _summaryLayout005;
    private readonly Dictionary<string, Texture2D> _summaryTextures005 = [];
    private readonly Dictionary<(SpeciesId, BattleDisplayGender001, bool), Texture2D?> _speciesPortraits = [];
    private static readonly int[][] SummaryColors005 = [[1,2],[3,4],[5,6],[7,8],[9,10],[11,12],[13,14],[7,8]];
    private void EnsureSummaryArt005()
    {
        if(_summaryLayout005 is not null)return;
        _summaryLayout005=JsonDocument.Parse(Godot.FileAccess.GetFileAsString(SummaryRoot005+"layout.json"));
        _source.RegisterFont("narrower",SummaryRoot005+"font-narrower-mask.png",
            JsonSerializer.Deserialize<int[]>(Godot.FileAccess.GetFileAsString(SummaryRoot005+"font-narrower-widths.json"))!);
    }

    private Texture2D SummaryTexture005(string name)
    {
        if (!_summaryTextures005.TryGetValue(name, out var texture))
            _summaryTextures005[name] = texture = GD.Load<Texture2D>(SummaryRoot005 + name + ".png")
                ?? throw new InvalidDataException("Original Summary art is absent: " + name);
        return texture;
    }

    private Texture2D? SpeciesPortrait(SpeciesId species, BattleDisplayGender001 gender, bool shiny)
    {
        var key = (species, gender, shiny);
        if (!_speciesPortraits.TryGetValue(key, out var texture))
            _speciesPortraits[key] = texture = SpeciesPortraitTexture.Find(species, gender, shiny);
        return texture;
    }

    private Color SummaryColor005(int index, int bank = 6)
    {
        var color = _summaryLayout005!.RootElement.GetProperty(bank == 8 ? "PpPalette" : "Palette")[bank == 8 ? index : bank*16+index];
        return new(color[0].GetInt32()/255f, color[1].GetInt32()/255f, color[2].GetInt32()/255f);
    }

    private string SummaryFitFont005(string text, int width) =>
        new[] { "normal", "narrow", "narrower" }.FirstOrDefault(font => _source.Measure(text, font) <= width) ?? "narrower";

    private void SummaryText005(string text, int x, int y, int color = 0, int? width = null, int bank = 6)
    {
        var colors = color < SummaryColors005.Length ? SummaryColors005[color] : SummaryColors005[color-9];
        string font = width is { } fit ? SummaryFitFont005(text, fit) : "normal";
        _source.Text(this, text, x, y, font, SummaryColor005(colors[0],bank), SummaryColor005(colors[1],bank));
    }

    private void SummaryRight005(string text, int right, int y, int color = 0, int bank = 6)
        => SummaryText005(text, right-_source.Measure(text), y, color, bank:bank);

    private void SummaryTile005(int number, int bank, int x, int y)
    {
        int columns = _summaryLayout005!.RootElement.GetProperty("TilesWidth").GetInt32()/8;
        DrawTextureRectRegion(SummaryTexture005("tiles-p"+bank), new(x,y,8,8), new(number%columns*8,number/columns*8,8,8));
    }

    private bool DrawSourceSummary005(CampaignMenuView001 view)
    {
        if (view.Page is not ("Summary" or "SummaryRelearnPick") || view.Summary is not { } summary) return false;
        EnsureSummaryArt005();
        var member = summary.Member;
        bool selecting = summary.SelectedMove is not null;
        bool details = selecting && (summary.SelectedMove != 4 || summary.LearningMove is not null);
        int status = CampaignSourceUi001.StatusIcon(member.CurrentHp,member.Status.Condition);
        if (status < 0 && (member.Pokerus.GetValueOrDefault() & 15) != 0) status = 5;
        int shiny = summary.Shiny == true ? 1 : 0;
        DrawTexture(SummaryTexture005($"page-{summary.Page}-select{(details?1:0)}-shiny{shiny}-status{(status>=0?1:0)}"),Vector2.Zero);
        if(summary.LearningMove is not null)DrawTexture(RelearnerTexture005("pagination-source-"+summary.Page),new(88,0));
        else DrawTexture(SummaryTexture005("pagination-"+summary.Page),new(88,0));
        if (SpeciesPortrait(member.Pokemon.Species, summary.Gender, shiny == 1) is { } portrait)
            DrawObjTexture005(portrait, new(8,32));
        if(member.Origin005 is {} marked)DrawObjRegion005(StorageTexture005("markings-summary"),new(44,22,32,8),new(0,marked.Markings*8,32,8));
        if (summary.HoennDex is { } dex) SummaryText005("\uE108 "+dex.ToString("D3"),8,17,shiny==1?7:1);
        SummaryText005(summary.DisplayName,8,97,1,63);
        if (!details)
        {
            SummaryText005("/",8,113,1);
            SummaryText005(summary.SpeciesName,14,113,1,63);
            SummaryText005("\uE034"+member.Pokemon.Level,32,129,1);
            if (summary.Gender != BattleDisplayGender001.Genderless)
                SummaryText005(summary.Gender==BattleDisplayGender001.Male?"♂":"♀",65,129,
                    summary.Gender==BattleDisplayGender001.Male?3:4);
        }
        if (member.Origin005?.BallId == 1 && !details) DrawObjTexture005(SummaryTexture005("poke-ball"),new(8,128));
        if (status >= 0 && !details)
        {
            SummaryText005("STATUS",2,145,1);
            DrawObjRegion005(_source.Texture("party-status-icons-source"),new(48,148,32,8),new(0,status*8,32,8));
        }
        if (member.Pokerus is > 0 && (member.Pokerus.Value & 15) == 0) SummaryTile005(0x2C,0,24,136);
        string title = CampaignSummaryMetadata005.Instance.Text(new[]{"gText_PkmnInfo","gText_PkmnSkills","gText_BattleMoves","gText_ContestMoves"}[summary.Page]);
        SummaryText005(title,2,1,1);
        if (summary.Page == 0) DrawSummaryInfo005(summary);
        else if (summary.Page == 1) DrawSummarySkills005(summary);
        else DrawSummaryMoves005(summary,details);
        if(view.Relearner?.PickerNotice is {} notice)
        {_source.Window(this,new(8,120,224,32),WindowFrame);SourceText(notice,8,121,standard:true);}
        return true;
    }

    private void DrawSummaryInfo005(CampaignPokemonSummary005 summary)
    {
        string prompt=summary.CanRename?"RENAME":"CANCEL";
        int promptX=176+Math.Max(0,62-_source.Measure(prompt));
        DrawTexture(SummaryTexture005("a_button"),new(Math.Max(176,promptX-16),0));
        SummaryText005(prompt,promptX,1,0,bank:7);
        var origin = summary.Member.Origin005;
        SummaryText005("OT/",88,33,1);
        SummaryText005(origin?.TrainerName ?? "-------",88+_source.Measure("OT/"),33,origin?.TrainerGender==1?6:5,66);
        SummaryRight005("\uE107\uE108"+(summary.Member.OriginalTrainerId is { } id?(id&65535).ToString("D5"):"-----"),232,33,1);
        SummaryText005("TYPE/",88,49);
        for (int i=0;i<summary.Types.Count;i++) DrawObjTexture005(SummaryTexture005("type-"+summary.Types[i].ToString().ToLowerInvariant()),new(120+i*40,48));
        SummaryText005(summary.Ability.Name,88,73,1);
        SummaryText005(summary.Ability.Description,88,89,0,144);
        if (origin is null)
        {
            SummaryText005("Acquisition data absent\nin this legacy save.",88,113,0,144);
            return;
        }
        string memo=CampaignSummaryMetadata005.Instance.Text(summary.MemoTemplate)
            .Replace("{DYNAMIC 2}",summary.Nature.Name,StringComparison.Ordinal)
            .Replace("{DYNAMIC 3}",origin.MetLevel.ToString(),StringComparison.Ordinal)
            .Replace("{DYNAMIC 4}",summary.MetLocation??"",StringComparison.Ordinal)
            .Replace("{DYNAMIC 5}","",StringComparison.Ordinal).Replace("{LV_2}","\uE105",StringComparison.Ordinal);
        int x=88,y=113;Color foreground=SummaryColor005(1),shadow=SummaryColor005(2);
        foreach (string part in Regex.Split(memo,@"(\{DYNAMIC [01]\}|\n)"))
        {
            if(part=="{DYNAMIC 0}"){foreground=SummaryColor005(5);shadow=SummaryColor005(6);}
            else if(part=="{DYNAMIC 1}"){foreground=SummaryColor005(1);shadow=SummaryColor005(2);}
            else if(part=="\n"){x=88;y+=16;}
            else{_source.Text(this,part,x,y,"normal",foreground,shadow);x+=_source.Measure(part);}
        }
    }

    private void DrawSummarySkills005(CampaignPokemonSummary005 summary)
    {
        var member=summary.Member;var stats=summary.Stats;
        string held=member.HeldItem is {} item?CampaignItemServices001.Describe(item).Name:"NONE";
        SummaryText005(held,80,33,0,72);
        SummaryText005(member.Origin005 is {RibbonCount:>0} origin?origin.RibbonCount.ToString():"NONE",160,33,0,72);
        string[] labels=["HP","ATTACK","DEFENSE","SP. ATK","SP. DEF","SPEED"];
        int[] numbers=[stats.Hp,stats.Attack,stats.Defense,stats.SpecialAttack,stats.SpecialDefense,stats.Speed];
        string[] keys=["STAT_HP","STAT_ATK","STAT_DEF","STAT_SPATK","STAT_SPDEF","STAT_SPEED"];
        for(int i=0;i<6;i++)
        {
            int y=57+i%3*16,left=i<3?86:178,width=i<3?42:36;
            SummaryText005(labels[i],left+Math.Max(0,(width-_source.Measure(labels[i]))/2),y,1);
            string value=i==0?$"{member.CurrentHp,3}/{stats.Hp,3}":numbers[i].ToString().PadLeft(i<3?7:3);
            int color=summary.Nature.Up==summary.Nature.Down?1:summary.Nature.Up==keys[i]?5:summary.Nature.Down==keys[i]?8:1;
            _source.Text(this,value,i<3?132:218,y,"normal",SummaryColor005(color),SummaryColor005(2));
        }
        SummaryText005("EXP. POINTS",86,113,1);
        SummaryText005("NEXT LV.",86,129,1);
        SummaryRight005(summary.Experience.Total.ToString(),236,113);
        SummaryRight005((summary.Experience.AtLevelCap?0:summary.Experience.NextLevelStart-summary.Experience.Total).ToString(),236,129);
        int ticks=summary.ExperiencePixels;
        for(int i=0;i<8;i++){SummaryTile005(0x62+Math.Clamp(ticks,0,8),2,168+i*8,144);ticks=Math.Max(0,ticks-8);}
    }

    private void DrawSummaryMoves005(CampaignPokemonSummary005 summary,bool details)
    {
        if(summary.SelectedMove is {} activeSelection)
        {
            if(summary.SwapFrom is {} originSelection)SummaryMoveSelector005(originSelection,true);
            if(_sourceTicks%32<=24)SummaryMoveSelector005(activeSelection,false);
        }
        string prompt=summary.LearningMove is not null||summary.LockedMoves&&summary.SelectedMove is not null?"CANCEL":summary.SelectedMove is null?"INFO":"SWITCH";
        int promptX=176+Math.Max(0,62-_source.Measure(prompt));
        DrawTexture(SummaryTexture005(summary.LearningMove is not null||summary.LockedMoves&&summary.SelectedMove is not null?"b_button":"a_button"),new(Math.Max(176,promptX-16),0));
        SummaryText005(prompt,promptX,1,0,bank:7);
        if(!summary.LockedMoves && summary.SelectedMove is null && CampaignMenuSession001.EligibleReminders005(summary.Member).Count>0)
        {
            string relearn=" RELEARN";
            int left=232-_source.Measure(relearn,"small");
            DrawTexture(RelearnerTexture005("start-keypad"),new(left-24,20));
            _source.Text(this,relearn,left,20,"small",
                _source.Color("StandardMenuPalette",1),_source.Color("StandardMenuPalette",2));
        }
        for(int i=0;i<4;i++)
        {
            int y=33+i*16;
            if(i>=summary.Moves.Count){SummaryText005("-",120,y,1);SummaryText005("--",210,y,12,bank:8);continue;}
            var move=summary.Moves[i];SummaryText005(move.Name,120,y,1,72);
            string type=summary.Page==2?move.Type.ToString():move.ContestCategory;
            DrawObjTexture005(SummaryTexture005("type-"+type.ToLowerInvariant()),new(85,32+i*16));
            int ppState=SourcePpState005(move.Pp,move.MaxPp)+9;
            SummaryRight005($"\uE106{move.Pp,2}/{move.MaxPp,2}",236,y,ppState,8);
        }
        if(summary.SelectedMove is not {} selected)return;
        if(summary.LearningMove is {} learning)
        {
            SummaryText005(learning.Name,120,97,1,72);
            DrawObjTexture005(SummaryTexture005("type-"+(summary.Page==2?learning.Type.ToString():learning.ContestCategory).ToLowerInvariant()),new(85,96));
            SummaryRight005($"\uE106{learning.Pp,2}/{learning.MaxPp,2}",236,97,12,8);
        }
        else SummaryText005("CANCEL",120,97,1);
        if(!details)return;
        var chosen=selected==4?summary.LearningMove!:summary.Moves[selected];
        SummaryText005(summary.Page==2?chosen.Description:chosen.ContestDescription,86,121,0,154);
        if(summary.Page==2)
        {
            SummaryText005("POWER",8,121,1);SummaryText005("ACCURACY",8,137,1);
            SummaryRight005(chosen.Power<2?"---":chosen.Power.ToString(),80,121);
            SummaryRight005(chosen.Accuracy==0?"---":chosen.Accuracy.ToString(),80,137);
            int category=chosen.Category switch{"Physical"=>0,"Special"=>1,_=>2};
            DrawObjRegion005(SummaryTexture005("category_icons"),new(40,120,16,16),new(0,category*16,16,16));
        }
        else
        {
            SummaryText005("APPEAL",8,121,1);SummaryText005("JAM",8,137,1);
            for(int i=0;i<8;i++)
            {
                SummaryTile005(i<chosen.Appeal?0x3A:0x39,1,48+i%4*8,120+i/4*8);
                SummaryTile005(i<chosen.Jam?0x3C:0x3D,1,48+i%4*8,136+i/4*8);
            }
        }
    }

    private void SummaryMoveSelector005(int row,bool origin)
    {
        var texture=SummaryTexture005("move_select");
        int left=origin?6:4,middle=origin?7:5;
        for(int i=0;i<10;i++)
        {
            int tile=i is 0 or 9?left:middle;
            var target=new Rect2(81+i*16+(i==9?16:0),32+row*16,i==9?-16:16,16);
            DrawTextureRectRegion(texture,target,new(0,tile*16,16,16));
        }
    }

    private static int SourcePpState005(int current,int maximum)
    {
        if(current==maximum)return 3;
        if(maximum<=2)return current>1?3:2-current;
        if(maximum<=7)return current>2?3:2-current;
        if(current==0)return 2;
        if(current<=maximum/4)return 1;
        return current>maximum/2?3:0;
    }
}
