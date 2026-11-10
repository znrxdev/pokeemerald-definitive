using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal static class SourceFieldItemText002
{
    private sealed record Document(int Schema,Dictionary<string,string> Messages,int[] FieldUnavailableItems);
    private static readonly Document Data=Load();
    private static Document Load()
    {
        using var stream=typeof(SourceFieldItemText002).Assembly.GetManifestResourceStream("Emerald.Application.Data.field-item-text-002.json")
            ??throw new InvalidDataException("Source field-item messages are absent.");
        var data=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty field-item messages.");
        if(data.Schema!=1 || !data.FieldUnavailableItems.SequenceEqual([121,122,125]) ||
            !data.Messages.ContainsKey("gText_DadsAdvice"))throw new InvalidDataException("Unreviewed field-item configuration.");
        return data;
    }

    internal static bool IsBattleOnly(ItemId item)=>Data.FieldUnavailableItems.Contains((ushort)item);
    internal static string DadsAdvice(string player)=>Data.Messages["gText_DadsAdvice"].Replace("{PLAYER}",player,StringComparison.Ordinal);
}
