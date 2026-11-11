namespace Emerald.World;

/// <summary>Reviewed ordinary glyph aliases, not script variables. Indices are
/// charmap.txt's original Latin arrow glyphs, not an operating-system font.</summary>
public static class SourceTextGlyphs008
{
    public static IReadOnlyDictionary<string,string> Aliases {get;}=
        new System.Collections.ObjectModel.ReadOnlyDictionary<string,string>(new Dictionary<string,string>(StringComparer.Ordinal)
        {{"UP_ARROW","↑"},{"DOWN_ARROW","↓"},{"LEFT_ARROW","←"},{"RIGHT_ARROW","→"}});
    public static int Index(char character) => character switch
    {
        '↑'=>0x79,'↓'=>0x7A,'←'=>0x7B,'→'=>0x7C,
        '\uE053' or (>= '\uE055' and <= '\uE059') => character - '\uE000',
        _=>-1
    };
}
