using Emerald.Application;
using Godot;

internal static class GameAudioVolume
{
    public static StringName MusicBus => EnsureBus("GameMusicVolume");
    public static StringName EffectsBus => EnsureBus("GameEffectsVolume");

    public static void Apply(GameOptions options)
    {
        SetLevel(MusicBus, options.MusicVolume);
        SetLevel(EffectsBus, options.SoundEffectsVolume);
    }

    private static StringName EnsureBus(string name)
    {
        if (AudioServer.GetBusIndex(name) >= 0)
            return name;

        AudioServer.AddBus();
        int index = AudioServer.BusCount - 1;
        AudioServer.SetBusName(index, name);
        AudioServer.SetBusSend(index, "Master");
        return name;
    }

    private static void SetLevel(StringName name, int percent)
    {
        int index = AudioServer.GetBusIndex(name);
        // El bus conserva la mezcla y los fundidos de cada reproductor; al silenciar no se detienen.
        AudioServer.SetBusMute(index, percent == 0);
        AudioServer.SetBusVolumeDb(index, percent == 0 ? 0f : Mathf.LinearToDb(percent / 100f));
    }
}
