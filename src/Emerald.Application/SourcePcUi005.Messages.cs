using System.Text.Json;
namespace Emerald.Application;

public static partial class SourcePcUi005
{
    private sealed record StorageMessage(string Text,string Format);
    private sealed record StorageMessages(int Schema,Dictionary<string,StorageMessage> Messages);
    private static readonly StorageMessages NativeMessages005=LoadStorageMessages005();
    private static StorageMessages LoadStorageMessages005()
    {
        using var input=typeof(SourcePcUi005).Assembly.GetManifestResourceStream("Emerald.Application.Data.storage-messages-005.json")
            ??throw new InvalidDataException("Native storage messages absent.");
        var data=JsonSerializer.Deserialize<StorageMessages>(input)??throw new InvalidDataException("Empty storage messages.");
        if(data.Schema!=1||data.Messages.Count!=31)throw new InvalidDataException("Unexpected native storage message table.");
        return data;
    }
    public static string StorageMessage005(string id,string? parameter=null)
    {
        var row=NativeMessages005.Messages[id];
        if(!row.Text.Contains("{DYNAMIC 0}",StringComparison.Ordinal))return row.Text;
        return row.Text.Replace("{DYNAMIC 0}",parameter??throw new ArgumentException("Native message requires a bound value.",nameof(parameter)),StringComparison.Ordinal);
    }
}
