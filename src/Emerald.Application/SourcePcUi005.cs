using System.Text.Json;
namespace Emerald.Application;

public sealed record SourceStorageOption005(string Id,string Label,string Description);
public static partial class SourcePcUi005
{
    private sealed record Document(int Schema,int PcBehavior,int CancelResult,Dictionary<string,string> Strings,
        string[] ItemDescriptions,SourceStorageOption005[] StorageMenu);
    private static readonly Document Data=Load();
    private static Document Load()
    {
        using var stream=typeof(SourcePcUi005).Assembly.GetManifestResourceStream("Emerald.Application.Data.pc-ui-005.json")
            ??throw new InvalidDataException("PC source data is absent.");
        var data=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("PC source data is empty.");
        if(data.Schema!=1||data.PcBehavior!=0x83||data.CancelResult!=127||data.ItemDescriptions.Length!=4||
            !data.StorageMenu.Select(o=>o.Id).SequenceEqual(["OPTION_MOVE_MONS","OPTION_DEPOSIT","OPTION_WITHDRAW","OPTION_MOVE_ITEMS","OPTION_EXIT"]))
            throw new InvalidDataException("Unrepresented PC configuration or menu order.");
        return data;
    }
    public static int PcBehavior=>Data.PcBehavior;
    public static int CancelResult=>Data.CancelResult;
    public static IReadOnlyList<SourceStorageOption005> StorageMenu=>Array.AsReadOnly(Data.StorageMenu);
    public static string ItemDescription(int selection)=>Data.ItemDescriptions[selection];
    public static string Text(string name)=>Data.Strings[name];
    public static IReadOnlyList<string> DecorationEntries008=>new[]{Text("gText_Decorate"),Text("gText_PutAway"),Text("gText_Toss2"),Text("gText_Cancel")};
    public static string DecorationDescription008(int selected)=>Text(new[]{"gText_PutOutSelectedDecorItem","gText_StoreChosenDecorInPC","gText_ThrowAwayUnwantedDecors","gText_GoBackPrevMenu"}[selected]);
}
