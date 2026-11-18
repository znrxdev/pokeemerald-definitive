using System.Text.Json;
using Emerald.Battle;

namespace Emerald.Application;

public sealed record AbilityPopupFrame106(bool Visible, int X, int Y, bool Sound);
public sealed record AbilityPopupView106(long Sequence, int Actor, string Name, string Ability, int Tick);

/// <summary>Shared native two-OBJ popup, independent of any specific ability's rules.</summary>
public static class SourceAbilityPopup106
{
    private static readonly JsonDocument Manifest = Load();
    public static JsonElement Source => Manifest.RootElement;
    public static string Resource => Source.GetProperty("Resource").GetString()!;
    public static string Sound => Source.GetProperty("Sound").GetString()!;
    public static int DestroyTick => Source.GetProperty("DestroyTick").GetInt32();
    public static int IntroPause => Source.GetProperty("IntroPause").GetInt32();
    public static int MessageTimeout => Source.GetProperty("MessageTimeout").GetInt32();

    public static AbilityPopupFrame106 At(int actor, int tick, bool doubles = false)
    {
        if (actor < 0 || actor >= (doubles ? 4 : 2)) throw new ArgumentOutOfRangeException(nameof(actor));
        var position = Source.GetProperty(doubles ? "Doubles" : "Singles")[actor];
        int distance = tick < 32 ? 4 * (tick + 1) : tick < 82 ? 128 : Math.Max(0, 128 - 4 * (tick - 81));
        int shift = (actor & 1) == 0 ? distance - 128 : 128 - distance;
        return new(tick >= 0 && tick < DestroyTick, position[0].GetInt32() - 32 + shift,
            position[1].GetInt32() - 16, tick == Source.GetProperty("SoundTick").GetInt32());
    }

    public static string Possessive(string nickname) => nickname +
        (nickname.EndsWith('S') || nickname.EndsWith('s') ? "'" : "'s");

    private static JsonDocument Load()
    {
        using var stream = typeof(SourceAbilityPopup106).Assembly.GetManifestResourceStream(
            "Emerald.Application.Data.ability-popup-106.json")
            ?? throw new InvalidDataException("Missing source ability popup.");
        var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        if (root.GetProperty("Schema").GetInt32() != 1 || root.GetProperty("Width").GetInt32() != 128 ||
            root.GetProperty("Height").GetInt32() != 32 || root.GetProperty("DestroyTick").GetInt32() != 115 ||
            root.GetProperty("SoundTick").GetInt32() != 3)
            throw new InvalidDataException("Unreviewed ability popup.");
        return document;
    }
}

/// <summary>Source pause, existing text clock and timeout before status-icon acknowledgement.</summary>
public sealed class AbilityCurePresentation106
{
    private readonly string[] _printing;
    public AbilityCurePresentation106(EndTurnAbility106 result, string nickname, string prefix, GameOptions options)
    {
        if (!result.Check.Cured) throw new ArgumentException("Only a committed cure has a presentation.", nameof(result));
        Result = result;
        Name = nickname;
        Message = SourceShedSkinRules106.CureMessage(result.Check.Before.Condition, prefix + nickname);
        var text = new SourceTextPlayback();
        text.Load(Message);
        var rows = new List<string> { "" };
        for (int tick = 0; !text.Complete && tick < 4096; tick++)
        {
            text.Tick(options);
            rows.Add(text.Text[..text.VisibleCharacters]);
        }
        if (!text.Complete) throw new InvalidDataException("Unbounded ability cure text.");
        _printing = rows.ToArray();
    }
    public EndTurnAbility106 Result { get; }
    public string Name { get; }
    public string Ability => Result.Ability switch
    {
        BattleState.HydrationAbility067 => "Hydration",
        ushort ability when ability == SourceShedSkinRules106.Ability => "Shed Skin",
        _ => throw new NotSupportedException("Status cure popup unavailable for ability " + Result.Ability)
    };
    public string Message { get; }
    public int PrintTicks => _printing.Length - 1;
    public int IconTick => SourceAbilityPopup106.IntroPause + PrintTicks + SourceAbilityPopup106.MessageTimeout;
    public int Duration => IconTick + 1;
    public string TextAt(int tick, string previous) => tick < SourceAbilityPopup106.IntroPause ? previous
        : _printing[Math.Clamp(tick - SourceAbilityPopup106.IntroPause, 0, _printing.Length - 1)];
}
