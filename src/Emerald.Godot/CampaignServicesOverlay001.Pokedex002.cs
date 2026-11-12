using System.Globalization;
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class CampaignServicesOverlay001
{
    private const string DexRoot002 = "res://PokedexOriginal002/";
    private readonly Dictionary<string, Texture2D> _dexTextures002 = new(StringComparer.Ordinal);
    private DexAssets002? _dexAssets002;
    private DexAssets002 DexAssets => _dexAssets002 ??= ReadDexAssets002();
    public string PokedexPlayerName002 { get; set; } = "";
    public IReadOnlyList<float> PokedexWaveform002 { get; set; } = [];

    private sealed record DexSprite002(string? Footprint);
    private sealed record DexAssets002(int Schema, Dictionary<int, DexSprite002> Sprites,
        Dictionary<int, int> GlowTiles);

    private static DexAssets002 ReadDexAssets002()
    {
        var asset = JsonSerializer.Deserialize<DexAssets002>(Godot.FileAccess.GetFileAsString(DexRoot002 + "manifest-source.json"));
        return asset is { Schema: 3, Sprites.Count: > 0, GlowTiles.Count: > 0 } ? asset
            : throw new InvalidDataException("The original Pokédex presentation manifest is missing or invalid.");
    }

    private Texture2D DexTexture(string name)
    {
        if (_dexTextures002.TryGetValue(name, out var texture)) return texture;
        return _dexTextures002[name] = GD.Load<Texture2D>(DexRoot002 + name + ".png") ??
            throw new InvalidDataException("Missing original Pokédex texture: " + name);
    }

    private void DexArt(string name, int x, int y) => DrawTexture(DexTexture(name), new(x, y));
    private void DexObjArt(string name, int x, int y) => DrawObjTexture005(DexTexture(name), new(x, y));

    private void DexText(string value, int x, int y, int width = 240, bool narrow = false)
    {
        string font = narrow ? "narrow" : "normal";
        _source.Text(this, value, x, y, font, _source.Color("StandardMenuPalette", 2),
            _source.Color("StandardMenuPalette", 3), new Rect2(x, 0, width, 160));
    }

    private void DexCenter(string text, int y)
        => DexText(text, Math.Max(0, (240 - _source.Measure(text)) / 2), y);

    private void DrawPokedex002(PlayerAvatar avatar, PokedexView002 dex)
    {
        string mode = dex.SearchResults ? "results" : dex.Settings.Mode == PokedexMode002.National ? "national" : "hoenn";
        if (dex.InfoTransition002 is { Phase: PokedexInfoTransitionPhase002.Loading } loading)
        {
            base.DrawRect(new Rect2(0, 0, 240, 160), Colors.Black);
            if (loading.Kind == PokedexInfoTransitionKind002.Open) DrawDexOpeningMon002(dex, loading);
            else if (loading.Kind == PokedexInfoTransitionKind002.SubPage)
                DrawDexTabBar002(loading.DestinationBar ? loading.Destination!.Value : dex.Page, mode, dex.InfoTab);
            return;
        }
        switch (dex.Page)
        {
            case PokedexPage002.List:
            case PokedexPage002.Results:
            case PokedexPage002.StartMenu:
                DrawDexList(dex, mode);
                if (dex.InfoTransition002 is { Phase: PokedexInfoTransitionPhase002.Moving } moving)
                    DrawDexOpeningMon002(dex, moving);
                break;
            case PokedexPage002.Search:
                DrawDexSearch(dex.Search!, dex.NationalUnlocked);
                break;
            case PokedexPage002.Info:
                DrawDexInfo(dex.Info!, mode, dex.InfoTab, dex.NationalUnlocked,
                    dex.InfoTransition002?.Kind == PokedexInfoTransitionKind002.Open);
                break;
            case PokedexPage002.Area:
                DrawDexArea(dex.Habitat!);
                DrawDexTabBar002(PokedexPage002.Area, mode, 0);
                break;
            case PokedexPage002.Cry:
                DrawDexCry(dex, mode);
                break;
            case PokedexPage002.Size:
                DrawDexSize(dex.Info!, mode, avatar);
                break;
        }
    }

    private void DrawDexTabBar002(PokedexPage002 page, string mode, int infoTab)
    {
        string name = page == PokedexPage002.Info ? $"bar-main-{mode}-{infoTab}"
            : $"bar-submenu-{mode}-{page - PokedexPage002.Area}";
        var texture = DexTexture(name);
        // Source palettes 2 and 4 are excluded while switching these pages.
        if (View?.Pokedex?.InfoTransition002?.Kind == PokedexInfoTransitionKind002.SubPage)
            base.DrawTexture(texture, Vector2.Zero);
        else
            DrawTexture(texture, Vector2.Zero);
    }

    private void DrawDexOpeningMon002(PokedexView002 dex, PokedexInfoTransitionView002 opening)
    {
        // The selected OBJ moves in front of BG1 and keeps its palette.
        int number = dex.Rows[dex.Selection].NationalNumber;
        base.DrawTexture(DexTexture($"species/{number}"), new Vector2(opening.CenterX - 32, opening.CenterY - 32));
    }

    private void DrawDexList(PokedexView002 dex, string mode)
    {
        DexArt("underlay-r34-" + mode, 0, 0);
        for (int i = Math.Max(0, dex.Selection - 5); i <= Math.Min(dex.Rows.Count - 1, dex.Selection + 5); i++)
        {
            var row = dex.Rows[i];
            int y = 73 + (i - dex.Selection) * 16 + dex.ScrollOffset;
            if (y is >= -8 and < 152)
            {
                if (row.Caught) DexArt("caught-ball", 136, y);
                string number = row.DisplayNumber.ToString(dex.NationalUnlocked ? "D4" : "D3", CultureInfo.InvariantCulture);
                DexText(number, 144, y, 30, narrow: true);
                DexText(row.Name, dex.NationalUnlocked ? 181 : 176, y, dex.NationalUnlocked ? 44 : 50, narrow: true);
            }

            if (i == dex.Selection && dex.InfoTransition002 is { Phase: PokedexInfoTransitionPhase002.Moving }) continue;
            var pose=SourcePokedexMotion002.Carousel(i-dex.Selection,dex.ScrollOffset);
            if(!pose.Visible)continue;
            float height=64*256f/pose.AffineY;
            var destination = new Rect2(64, pose.CenterY - height / 2, 64, height);
            // Native BG1 masks the frame after OBJ3 and BG2 have been drawn.
            var visible = destination.Intersection(new Rect2(0, 0, 240, 160));
            if (!visible.HasArea()) continue;
            DrawObjRegion005(DexTexture($"species/{(row.Seen ? row.NationalNumber : 0)}"), visible,
                new Rect2(0, (visible.Position.Y - destination.Position.Y) * 64 / height, 64, visible.Size.Y * 64 / height));
        }
        DexArt("frame-r34-" + mode, 0, 0);
        DrawDexObjWindow002(dex,mode);
        if (!dex.SearchResults)
        {
            DexObjArt("label-seen", 0, 24);
            DexObjArt("label-own", 0, dex.NationalUnlocked ? 60 : 56);
            if (dex.NationalUnlocked)
            {
                DexObjArt("label-hoenn", 1, 37);
                DexObjArt("label-national", 1, 47);
                DexObjArt("label-hoenn", 1, 73);
                DexObjArt("label-national", 1, 83);
                DexDigits(dex.RegionalSeen, 56, 45, true);
                DexDigits(dex.Seen, 56, 55, true);
                DexDigits(dex.RegionalCaught, 56, 81, true);
                DexDigits(dex.Caught, 56, 91, true);
            }
            else
            {
                DexDigits(dex.Seen, 40, 48);
                DexDigits(dex.Caught, 40, 80);
            }
        }

        DexObjArt("button-start", 0, 112);
        DexObjArt("label-menu", 32, 112);
        if (!dex.SearchResults)
        {
            DexObjArt("button-select", 0, 136);
            DexObjArt("label-search", 32, 136);
        }
        if (dex.MenuOffset == 0 && dex.Page!=PokedexPage002.StartMenu)
        {
            if (dex.Selection > 0) DexObjArt("arrow", 180, -4 + SourcePokedexMotion002.ArrowOffset(dex.ListAnimationTick002,false));
            if (dex.Selection < dex.Rows.Count - 1)
            {
                DrawSetTransform(new(180, 164 + SourcePokedexMotion002.ArrowOffset(dex.ListAnimationTick002,true)), 0, new(1, -1));
                DexObjArt("arrow", 0, 0);
                DrawSetTransform(Vector2.Zero);
            }
        }
        DexObjArt("scroll", 226, 12 + dex.Selection * 120 / Math.Max(1, dex.Rows.Count - 1));
        if (dex.MenuOffset > 0)
        {
            int y = 160 - dex.MenuOffset;
            DexArt((dex.SearchResults ? "start-results-full-" : "start-main-") + mode, 0, y);
            if (dex.Page == PokedexPage002.StartMenu)
                DexObjArt("start-cursor", 135, y + 8 + dex.MenuSelection * 16);
        }
    }

    private void DexDigits(int value, int right, int centerY, bool national = false)
    {
        foreach (char digit in value.ToString(CultureInfo.InvariantCulture).Reverse())
        {
            DexObjArt((national ? "digit-national-" : "digit-") + digit, right - 4, centerY - 8);
            right -= national ? 7 : 8;
        }
    }

    private void DrawDexInfo(PokedexInfo002 info, string mode, int tab, bool national, bool preserveMonPalette)
    {
        DexArt("info-" + mode, 0, 0);
        DrawDexTabBar002(PokedexPage002.Info, mode, tab);
        var species = DexTexture($"species/{info.NationalNumber}");
        var speciesPosition = new Vector2(16, 24);
        if (preserveMonPalette) base.DrawTexture(species, speciesPosition);
        else DrawObjTexture005(species, speciesPosition);
        if (info.Caught && DexAssets.Sprites[info.NationalNumber].Footprint is not null)
            DexArt($"footprints/{info.NationalNumber}", 197, 64);
        DexText("No " + info.DisplayNumber.ToString(national ? "D4" : "D3", CultureInfo.InvariantCulture), 96, 25);
        DexText(info.Name, national ? 138 : 132, 25);
        DexText((info.Category ?? "?????") + " POKéMON", 100, 41);
        DexText("HT", 96, 57); DexText("WT", 96, 73);
        if (info.HeightDecimeters is int height && info.WeightHectograms is int weight)
        {
            int tenthInches = height * 10000 / 254;
            if (tenthInches % 10 >= 5) tenthInches += 10;
            int tenthPounds = (int)((long)weight * 10000000 / 453592);
            if (tenthPounds % 10 >= 5) tenthPounds += 10;
            DexText($"{tenthInches / 120}'{tenthInches % 120 / 10:D2}\"", 129, 57);
            DexText($"{tenthPounds / 100}.{tenthPounds / 10 % 10} lbs.", 129, 73);
        }
        else
        {
            DexText("??'??\"", 129, 57);
            DexText("????.? lbs.", 129, 73);
        }
        if (info.Description is { } description)
        {
            int y = 95;
            int x = Math.Max(0, (240 - _source.Measure(description)) / 2);
            foreach (string line in description.Split('\n'))
            {
                DexText(line, x, y, 240 - x);
                y += 16;
            }
        }
    }

    private void DrawDexArea(PokedexHabitatView002 habitat)
    {
        DexArt("area-map-hoenn", 0, 0);
        if (habitat.Cells.Count == 0 && habitat.Markers.Count == 0)
        {
            for (int i = 0; i < 3; i++)
                DrawObjRegion005(DexTexture("area-unknown"), new(144 + 32 * i, 124, 32, 32), new(0, 32 * i, 32, 32));
            return;
        }
        var flags = new Dictionary<(int X, int Y), int>();
        foreach (var cell in habitat.Cells) flags[(cell.X, cell.Y)] = 256;
        (int X, int Y, int Bit)[] neighbors =
            [(8,0,1),(-8,0,2),(0,8,4),(0,-8,8),(-8,-8,16),(-8,8,32),(8,-8,64),(8,8,128)];
        foreach (var cell in habitat.Cells)
        foreach (var (x, y, bit) in neighbors)
        {
            var key = (cell.X + x, cell.Y + y);
            int prior = flags.GetValueOrDefault(key);
            if (prior != 256) flags[key] = prior | bit;
        }
        var glow = new Color(1, 1, 1, 0.55f + 0.40f * Mathf.Sin(_sourceTicks * Mathf.Tau / 64));
        foreach (var (point, mask) in flags)
        {
            int tile = DexAssets.GlowTiles[mask];
            DrawTextureRectRegion(DexTexture("area-glow"), new(point.X, point.Y, 8, 8),
                new(tile % 4 * 8, tile / 4 * 8, 8, 8), glow);
        }
        if (habitat.Cells.Count == 0 || _sourceTicks % 64 >= 32)
            foreach (var marker in habitat.Markers) DexObjArt("area-marker", marker.X - 8, marker.Y - 8);
    }

    private void DrawDexCry(PokedexView002 dex, string mode)
    {
        var info = dex.Info!;
        DexArt("cry-" + mode, 0, 0);
        if (dex.CryArrowActive002 is { } active)
        {
            Color color = active ? new("94e700") : new("7bad00");
            // LoadPalette writes this BG entry before the alternating fade.
            // A sprite-only fade update leaves the newly written color intact.
            bool spriteFadeTick = dex.InfoTransition002 is { Phase: PokedexInfoTransitionPhase002.FadingIn } fade &&
                fade.BackgroundFade == fade.OtherSpriteFade;
            base.DrawTexture(DexTexture("cry-play-arrow-mask"), new Vector2(113, 74),
                spriteFadeTick ? color : PaletteColor005(color));
        }
        DrawDexTabBar002(PokedexPage002.Cry, mode, 0);
        DexObjArt($"species/{info.NationalNumber}", 16, 24);
        DexText("CRY OF", 82, 33, 70);
        DexText(info.Name, 82, 49, 70, narrow: true);
        base.DrawTextureRect(PaletteTexture005(DexTexture("cry-screen-bg")), new(96, 96, 144, 56), true);
        DexArt("cry-meter", 144, 24);
        float peak = 0;
        Color waveformColor = PaletteColor005(new Color("e6ff52"));
        var previous = new Vector2(96, 123);
        for (int x = 0; x < 144; x++)
        {
            float sample = x < PokedexWaveform002.Count ? PokedexWaveform002[x] : 0;
            var next = new Vector2(96 + x, 123 - sample * 24);
            if (x > 0) DrawLine(previous, next, waveformColor);
            previous = next;
            if (x >= 126) peak = Math.Max(peak, Math.Abs(sample));
        }
        DrawSetTransform(new(184, 62), (-0.9f + peak * 1.8f));
        DexObjArt("cry-meter-needle", -32, -32);
        DrawSetTransform(Vector2.Zero);
    }

    private void DrawDexSize(PokedexInfo002 info, string mode, PlayerAvatar avatar)
    {
        DexArt("size-" + mode, 0, 0);
        DrawDexTabBar002(PokedexPage002.Size, mode, 0);
        DexSilhouette(DexTexture($"species/{info.NationalNumber}"), 88, info.PokemonScale, info.PokemonOffset);
        DexSilhouette(DexTexture(avatar == PlayerAvatar.May ? "size-may" : "size-brendan"), 152, info.TrainerScale, info.TrainerOffset);
        DexCenter("SIZE COMPARED TO " + PokedexPlayerName002, 121);
    }

    private void DexSilhouette(Texture2D texture, int x, int scale, int offset)
    {
        if (scale <= 0) throw new InvalidDataException("Invalid source Pokédex size scale.");
        // Source OAM affine matrices are inverse-scale transforms in Q8.
        var size = texture.GetSize() * (256f / scale);
        var destination = new Rect2(new Vector2(x, 56 + offset) - size / 2, size);
        var visible = destination.Intersection(new Rect2(x - 32, 24 + offset, 64, 64));
        if (visible.HasArea())
            base.DrawTextureRectRegion(PaletteTexture005(texture, sprite: true), visible,
                new((visible.Position - destination.Position) * (scale / 256f),
                visible.Size * (scale / 256f)), Colors.Black);
    }

    private void DrawDexSearch(PokedexSearchView002 search, bool national)
    {
        DexArt(national ? "search-national" : "search-hoenn", 0, 0);
        Rect2[] fields = [new(0,16,40,16),new(0,32,40,16),new(0,48,40,16),
            new(88,48,48,16),new(0,64,40,16),new(0,80,40,16),new(0,national ? 96 : 80,40,16)];
        Rect2 highlight = search.Field < 0 ? new(48 * search.Top, 0, 40, 16) : fields[search.Field];
        DrawRect(highlight.Grow(-1), new Color("ffff9c"), false);
        DexText(search.Values[0], 45, 17, 86);
        DexText(search.Values[1], 45, 33, 86);
        DexText(search.Values[2], 45, 49, 38, narrow: true);
        DexText(search.Values[3], 93, 49, 38, narrow: true);
        DexText(search.Values[4], 45, 65, 86, narrow: true);
        if (national) DexText(search.Values[5], 45, 81, 86);
        if (search.Editing)
        {
            _source.Window(this, new(144, 8, 88, 104), 0);
            int start = Math.Clamp(search.Option - 3, 0, Math.Max(0, search.Choices.Count - 6));
            for (int i = start; i < Math.Min(start + 6, search.Choices.Count); i++)
            {
                int y = 9 + (i - start) * 16;
                if (i == search.Option) SourceCursor(144, y, standard: true);
                DexText(search.Choices[i], 152, y, 80, narrow: true);
            }
        }
        DexText(search.Notice ?? search.Description, 8, 121, 224);
    }
}
