using System.Text.Json;

namespace Emerald.Core;

public sealed record DewfordTrendState002(byte Trendiness, byte Maximum, bool Gaining,
    ushort RandomValue, ushort FirstWord, ushort SecondWord);

/// <summary>The original five saved trends, with the native comparison order
/// and shared stream consumption. No clock, saves or implicit legacy defaults.</summary>
public static class DewfordTrendRules002
{
    private sealed record Group(int Id, int Count);
    private sealed record Configuration(int Schema, int Count, Dictionary<string,Group> Groups,
        Dictionary<string,string> SourceHashes, string EasyChatSHA256);
    private static readonly Configuration Source = Load();

    private static Configuration Load()
    {
        using var stream = typeof(DewfordTrendRules002).Assembly.GetManifestResourceStream(
            "Emerald.Core.Data.daily-trends-rules-002.json")
            ?? throw new InvalidDataException("The source Dewford profile is absent.");
        var source = JsonSerializer.Deserialize<Configuration>(stream);
        if (source is not { Schema:1, Count:5, Groups.Count:3, SourceHashes.Count:10, EasyChatSHA256.Length:64 } ||
            source.Groups.GetValueOrDefault("CONDITIONS") != new Group(10,69) ||
            source.Groups.GetValueOrDefault("LIFESTYLE") != new Group(12,45) ||
            source.Groups.GetValueOrDefault("HOBBIES") != new Group(13,54) ||
            !source.SourceHashes["src/dewford_trend.c"].Equals(
                "B08A1C62534A666C29FB5A9E736458B28A70F10CB8992F53665B1B0B470F8F1B",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unreviewed source Dewford rules.");
        return source;
    }

    public static IReadOnlyList<DewfordTrendState002> Initialize(ref Sfc32Random random)
    {
        var pending = random;
        var rows = new DewfordTrendState002[Source.Count];
        for (int index = 0; index < rows.Length; index++)
        {
            ushort first = PickWord("CONDITIONS",ref pending);
            string group = (pending.Next16() & 1) != 0 ? "LIFESTYLE" : "HOBBIES";
            ushort second = PickWord(group,ref pending);
            bool gaining = (pending.Next16() & 1) != 0;
            int value = pending.Next16() % 98;
            if (value > 50)
            {
                value = pending.Next16() % 98;
                if (value > 80) value = pending.Next16() % 98;
            }
            rows[index] = new((byte)(pending.Next16() % (value + 1) + 30),
                (byte)(value + 30),gaining,pending.Next16(),first,second);
        }
        Sort(rows,ref pending);
        random = pending;
        return Array.AsReadOnly(rows);
    }

    private static ushort PickWord(string group,ref Sfc32Random random)
    {
        var source = Source.Groups[group];
        // Native generation indexes the packed source word, not the localized
        // display order used by the Easy Chat editor.
        return checked((ushort)((source.Id << 9) | random.Next16() % source.Count));
    }

    public static void Validate(IReadOnlyList<DewfordTrendState002> rows)
    {
        if (rows is null || rows.Count != Source.Count || rows.Any(row => row is null || row.Maximum is 0 or >127 ||
            row.Trendiness > 127 || !SourceEasyChatCatalog002.Original.Words.ContainsKey(row.FirstWord) ||
            !SourceEasyChatCatalog002.Original.Words.ContainsKey(row.SecondWord)))
            throw new InvalidDataException("Dewford requires five explicit, valid source trends.");
    }

    public static IReadOnlyList<DewfordTrendState002> Advance(IReadOnlyList<DewfordTrendState002> previous,
        ushort days,ref Sfc32Random random)
    {
        Validate(previous);
        var rows = previous.ToArray();
        if (days == 0) return Array.AsReadOnly(rows); // Source does not even sort.
        var pending = random;
        for (int index = 0; index < rows.Length; index++)
        {
            var row = rows[index];
            uint amount = (uint)days * 5;
            uint current = row.Trendiness;
            bool gaining = row.Gaining;
            if (!gaining)
            {
                if (current >= unchecked((ushort)amount))
                {
                    // Native u32 subtraction assigns to a seven-bit bitfield;
                    // large elapsed-day values retain that truncation.
                    current = unchecked(current - amount) & 127;
                    rows[index] = row with { Trendiness=(byte)current,Gaining=current == 0 };
                    continue;
                }
                amount -= current;
                current = 0;
                gaining = true;
            }
            uint value = current + amount;
            if (unchecked((ushort)value) > row.Maximum)
            {
                uint remainder = value % row.Maximum;
                gaining = ((value / row.Maximum ^ 1) & 1) != 0;
                current = gaining ? remainder : row.Maximum - remainder;
            }
            else
            {
                current = value;
                if ((current & 127) == row.Maximum) gaining = false;
            }
            rows[index] = row with { Trendiness=(byte)(current & 127),Gaining=gaining };
        }
        Sort(rows,ref pending);
        random = pending;
        return Array.AsReadOnly(rows);
    }

    private static void Sort(DewfordTrendState002[] rows,ref Sfc32Random random)
    {
        for (int left = 0; left < rows.Length; left++)
        for (int right = left + 1; right < rows.Length; right++)
        {
            var first = rows[right];
            var second = rows[left];
            bool swap = first.Trendiness != second.Trendiness ? first.Trendiness > second.Trendiness
                : first.Maximum != second.Maximum ? first.Maximum > second.Maximum
                : (random.Next16() & 1) != 0;
            if (swap) (rows[left],rows[right]) = (rows[right],rows[left]);
        }
    }
}
