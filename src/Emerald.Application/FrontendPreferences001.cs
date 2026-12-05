using System.Text.Json;

namespace Emerald.Application;

public enum GameAction001 { Up, Down, Left, Right, A, B, Start, Select, L, R }
public enum ButtonMode001 { Normal, LR, LEqualsA }

/// <summary>Physical key names, independent of Godot. Escape remains an emergency cancel.</summary>
public sealed record GameKeyBindings001(string Up="Up",string Down="Down",string Left="Left",string Right="Right",
    string A="Z",string B="X",string Start="Enter",string Select="Shift",string L="J",string R="E")
{
    public string KeyFor(GameAction001 action)=>action switch
    {GameAction001.Up=>Up,GameAction001.Down=>Down,GameAction001.Left=>Left,GameAction001.Right=>Right,GameAction001.A=>A,GameAction001.B=>B,GameAction001.Start=>Start,GameAction001.Select=>Select,GameAction001.L=>L,GameAction001.R=>R,_=>throw new ArgumentOutOfRangeException(nameof(action))};
    public static bool Allowed(string key)=>key.Length==1&&key[0]is >= 'A' and <= 'Z'||key is "Up"or"Down"or"Left"or"Right"or"Enter"or"Space"or"Tab"or"Shift"or"Ctrl"or"Backspace";
    public void Validate()
    {
        string[] keys=Enum.GetValues<GameAction001>().Select(KeyFor).ToArray();
        if(keys.Any(k=>k is null||!Allowed(k))||keys.Distinct(StringComparer.Ordinal).Count()!=keys.Length)throw new InvalidDataException("Invalid or duplicate physical key bindings.");
    }
    public GameAction001? Resolve(string key)
    {
        if(key=="Escape")return GameAction001.B;
        foreach(var action in Enum.GetValues<GameAction001>())if(KeyFor(action)==key)return action;
        // Backward-compatible alternatives only when no explicit binding owns that key.
        return key switch{"W"when Up=="Up"=>GameAction001.Up,"S"when Down=="Down"=>GameAction001.Down,"A"when Left=="Left"=>GameAction001.Left,"D"when Right=="Right"=>GameAction001.Right,"Space"or"Enter"when A=="Z"=>GameAction001.A,_=>null};
    }
    public GameKeyBindings001 Rebind(GameAction001 action,string key)
    {
        var next=action switch
        {GameAction001.Up=>this with{Up=key},GameAction001.Down=>this with{Down=key},GameAction001.Left=>this with{Left=key},GameAction001.Right=>this with{Right=key},GameAction001.A=>this with{A=key},GameAction001.B=>this with{B=key},GameAction001.Start=>this with{Start=key},GameAction001.Select=>this with{Select=key},GameAction001.L=>this with{L=key},GameAction001.R=>this with{R=key},_=>throw new ArgumentOutOfRangeException(nameof(action))};
        next.Validate();return next;
    }
}

public sealed record FrontendPreferences001(int Schema=1,GameOptions? Options=null,GameKeyBindings001? Bindings=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool DeveloperModeUnlocked { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]public GameOptions EffectiveOptions=>Options??new();
    [System.Text.Json.Serialization.JsonIgnore]public GameKeyBindings001 EffectiveBindings=>Bindings??new();
    public void Validate(){if(Schema!=1)throw new NotSupportedException("Unsupported frontend configuration schema.");EffectiveOptions.Validate();EffectiveBindings.Validate();}
}

/// <summary>Configuration is not campaign state. A validated same-directory temp replaces only its owned file.</summary>
public sealed class FrontendPreferencesStore001
{
    public string Path {get;}
    public FrontendPreferencesStore001(string directory)=>Path=System.IO.Path.Combine(System.IO.Path.GetFullPath(directory),"frontend-v1.json");
    public FrontendPreferences001 Load()
    {
        if(!File.Exists(Path))return new();
        var value=JsonSerializer.Deserialize<FrontendPreferences001>(File.ReadAllBytes(Path))??throw new InvalidDataException("Empty frontend configuration.");value.Validate();return value;
    }

    public bool TryUnlockDeveloperMode(string code)
    {
        if (!string.Equals(code.Trim(), "DEVMODE", StringComparison.OrdinalIgnoreCase))
            return false;

        var preferences = Load();
        if (!preferences.DeveloperModeUnlocked)
            Save(preferences with { DeveloperModeUnlocked = true });
        return true;
    }

    public void Save(FrontendPreferences001 value)
    {
        value.Validate();Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        string temporary=Path+"."+Guid.NewGuid().ToString("N")+".pending";byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(value,new JsonSerializerOptions{WriteIndented=true});
        using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(bytes);stream.Flush(flushToDisk:true);}
        var verified=JsonSerializer.Deserialize<FrontendPreferences001>(File.ReadAllBytes(temporary))!;verified.Validate();
        if(File.Exists(Path))File.Replace(temporary,Path,null);else File.Move(temporary,Path,overwrite:false);
    }
}
