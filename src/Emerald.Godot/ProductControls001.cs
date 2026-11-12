using Godot;
using Emerald.Application;
using System.Text.Json;

public static class ProductControls001
{
    public static bool HandleWindowShortcut(InputEventKey key)
    {
        var physical = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        if (physical != Key.F11 || !key.AltPressed) return false;
        if (key.Pressed && !key.Echo)
        {
            bool fullscreen = DisplayServer.WindowGetMode() is DisplayServer.WindowMode.Fullscreen
                or DisplayServer.WindowMode.ExclusiveFullscreen;
            DisplayServer.WindowSetMode(fullscreen ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
        }
        return true;
    }
    public static GameKeyBindings001 Load(string[] args)
    {
        string? saves=args.FirstOrDefault(a=>a.StartsWith("--save-dir="))?.Split('=',2)[1];
        string directory=args.FirstOrDefault(a=>a.StartsWith("--preferences-dir="))?.Split('=',2)[1]??(saves is not null?Path.Combine(saves,"config"):ProjectSettings.GlobalizePath("user://config"));
        try{return new FrontendPreferencesStore001(directory).Load().EffectiveBindings;}
        catch(Exception ex)when(ex is IOException or JsonException or InvalidDataException or NotSupportedException){GD.Print("CONTROLS_CONFIG_REJECTED "+ex.Message);return new();}
    }
    public static Key Normalize(GameKeyBindings001 bindings,Key physical,GameOptions? options=null)
    {
        if(physical is Key.F2 or Key.F3 or Key.F5 or Key.F9)return physical;
        var action=bindings.Resolve(physical.ToString());if(action==GameAction001.L&&options?.ButtonMode==ButtonMode001.LEqualsA)action=GameAction001.A;
        return action switch{GameAction001.Up=>Key.Up,GameAction001.Down=>Key.Down,GameAction001.Left=>Key.Left,GameAction001.Right=>Key.Right,GameAction001.A=>Key.Z,GameAction001.B=>Key.X,GameAction001.Start=>Key.Enter,GameAction001.Select=>Key.Shift,_=>Key.None};
    }
    public static Key Physical(GameKeyBindings001 bindings,Key logical)=>logical switch
    {Key.Up=>Enum.Parse<Key>(bindings.Up),Key.Down=>Enum.Parse<Key>(bindings.Down),Key.Left=>Enum.Parse<Key>(bindings.Left),Key.Right=>Enum.Parse<Key>(bindings.Right),Key.Z=>Enum.Parse<Key>(bindings.A),Key.X=>Enum.Parse<Key>(bindings.B),Key.Enter=>Enum.Parse<Key>(bindings.Start),Key.Shift=>Enum.Parse<Key>(bindings.Select),_=>logical};
}
