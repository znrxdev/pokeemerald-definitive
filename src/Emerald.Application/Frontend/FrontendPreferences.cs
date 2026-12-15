using System.Text.Json;

namespace Emerald.Application;

public enum GameAction { Up, Down, Left, Right, A, B, Start, Select, L, R }
public enum ButtonMode { Normal, LR, LEqualsA }

/// <summary>Physical key names, independent of Godot. Escape remains an emergency cancel.</summary>
public sealed record GameKeyBindings(string Up="Up",string Down="Down",string Left="Left",string Right="Right",
    string A="Z",string B="X",string Start="Enter",string Select="Shift",string L="J",string R="E")
{
    public string KeyFor(GameAction action)=>action switch
    {GameAction.Up=>Up,GameAction.Down=>Down,GameAction.Left=>Left,GameAction.Right=>Right,GameAction.A=>A,GameAction.B=>B,GameAction.Start=>Start,GameAction.Select=>Select,GameAction.L=>L,GameAction.R=>R,_=>throw new ArgumentOutOfRangeException(nameof(action))};
    public static bool Allowed(string key)=>key.Length==1&&key[0]is >= 'A' and <= 'Z'||key is "Up"or"Down"or"Left"or"Right"or"Enter"or"Space"or"Tab"or"Shift"or"Ctrl"or"Backspace";
    public void Validate()
    {
        string[] keys=Enum.GetValues<GameAction>().Select(KeyFor).ToArray();
        if(keys.Any(k=>k is null||!Allowed(k))||keys.Distinct(StringComparer.Ordinal).Count()!=keys.Length)throw new InvalidDataException("Invalid or duplicate physical key bindings.");
    }
    public GameAction? Resolve(string key)
    {
        if(key=="Escape")return GameAction.B;
        foreach(var action in Enum.GetValues<GameAction>())if(KeyFor(action)==key)return action;
        // Backward-compatible alternatives only when no explicit binding owns that key.
        return key switch{"W"when Up=="Up"=>GameAction.Up,"S"when Down=="Down"=>GameAction.Down,"A"when Left=="Left"=>GameAction.Left,"D"when Right=="Right"=>GameAction.Right,"Space"or"Enter"when A=="Z"=>GameAction.A,_=>null};
    }
    public GameKeyBindings Rebind(GameAction action,string key)
    {
        var next=action switch
        {GameAction.Up=>this with{Up=key},GameAction.Down=>this with{Down=key},GameAction.Left=>this with{Left=key},GameAction.Right=>this with{Right=key},GameAction.A=>this with{A=key},GameAction.B=>this with{B=key},GameAction.Start=>this with{Start=key},GameAction.Select=>this with{Select=key},GameAction.L=>this with{L=key},GameAction.R=>this with{R=key},_=>throw new ArgumentOutOfRangeException(nameof(action))};
        next.Validate();return next;
    }
}

public sealed record FrontendPreferences(int Schema=1,GameOptions? Options=null,GameKeyBindings? Bindings=null)
{
    [System.Text.Json.Serialization.JsonIgnore]public GameOptions EffectiveOptions=>Options??new();
    [System.Text.Json.Serialization.JsonIgnore]public GameKeyBindings EffectiveBindings=>Bindings??new();
    public void Validate(){if(Schema!=1)throw new NotSupportedException("Unsupported frontend configuration schema.");EffectiveOptions.Validate();EffectiveBindings.Validate();}
}

/// <summary>Configuration is not campaign state. A validated same-directory temp replaces only its owned file.</summary>
public sealed class FrontendPreferencesStore
{
    public string Path {get;}
    public FrontendPreferencesStore(string directory)=>Path=System.IO.Path.Combine(System.IO.Path.GetFullPath(directory),"frontend-v1.json");
    public FrontendPreferences Load()
    {
        if(!File.Exists(Path))return new();
        var value=JsonSerializer.Deserialize<FrontendPreferences>(File.ReadAllBytes(Path))??throw new InvalidDataException("Empty frontend configuration.");value.Validate();return value;
    }

    public void Save(FrontendPreferences value)
    {
        value.Validate();Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        string temporary=Path+"."+Guid.NewGuid().ToString("N")+".pending";byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(value,new JsonSerializerOptions{WriteIndented=true});
        using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(bytes);stream.Flush(flushToDisk:true);}
        var verified=JsonSerializer.Deserialize<FrontendPreferences>(File.ReadAllBytes(temporary))!;verified.Validate();
        if(File.Exists(Path))File.Replace(temporary,Path,null);else File.Move(temporary,Path,overwrite:false);
    }
}
