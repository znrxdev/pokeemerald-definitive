using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Emerald.Core;

public sealed record EasyChatWord002(ushort Id, string Symbol, string Text, bool Enabled,
    string SourcePath, int SourceLine);
public sealed record EasyChatGroup002(byte Id, string Symbol, string Name, IReadOnlyList<ushort> Order);
public sealed record EasyChatAlphabet002(string Name, IReadOnlyList<IReadOnlyList<ushort>> Alternatives);

/// <summary>Explicit facts supplied by the campaign owner. A missing historical
/// Pokédex or trendy bitfield must not be inferred from a campaign milestone.</summary>
public sealed record EasyChatUnlocks002(IReadOnlySet<int> SeenNational, bool GameClear = false,
    bool National = false, bool TrendySayings = false, IReadOnlySet<int>? UnlockedTrendyIndices = null);

/// <summary>The configured source vocabulary and original ordering. This is
/// not the Battle move catalog and it grants no executable Battle handlers.</summary>
public sealed class SourceEasyChatCatalog002
{
    public const ushort EmptyWord = ushort.MaxValue;
    private const string Resource = "Emerald.Core.Data.easy-chat-catalog-002.json";
    private static readonly Lazy<SourceEasyChatCatalog002> Source = new(() =>
    {
        using var stream = typeof(SourceEasyChatCatalog002).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidDataException("The source Easy Chat projection is absent.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    });

    public static SourceEasyChatCatalog002 Original => Source.Value;
    public IReadOnlyDictionary<ushort, EasyChatWord002> Words { get; }
    public IReadOnlyList<EasyChatGroup002> Groups { get; }
    public IReadOnlyList<EasyChatAlphabet002> Alphabet { get; }
    public IReadOnlyList<ushort> DefaultProfile { get; }
    public IReadOnlyDictionary<string, string> SourceHashes { get; }

    private sealed record Group(byte Id, string Symbol, string Name, ushort[] Order);
    private sealed record Letter(string Name, ushort[][] Alternatives);
    private sealed record Document(int Schema, int PackingBits, int EmptyWord, Group[] Groups,
        EasyChatWord002[] Words, Letter[] Alphabet, ushort[] DefaultProfile,
        Dictionary<string, string> SourceHashes, Dictionary<string, string> ReusedInputs, string Scope);

    private SourceEasyChatCatalog002(Document value)
    {
        if (value.Schema != 1 || value.PackingBits != 9 || value.EmptyWord != EmptyWord ||
            value.Groups is not { Length: 22 } || value.Words is not { Length: > 0 } ||
            value.Alphabet is not { Length: 27 } || value.DefaultProfile is not { Length: 4 } ||
            value.SourceHashes is not { Count: > 0 } || value.ReusedInputs is not { Count: > 0 } ||
            value.SourceHashes.Values.Concat(value.ReusedInputs.Values).Any(hash =>
                hash is null || !Regex.IsMatch(hash, "\\A[0-9a-fA-F]{64}\\z")))
            throw new InvalidDataException("Invalid Easy Chat schema or provenance.");
        if (value.Words.Any(word => word is null || word.Id == EmptyWord || word.Id >> 9 >= 22 ||
                string.IsNullOrWhiteSpace(word.Symbol) || string.IsNullOrWhiteSpace(word.Text) ||
                word.Text.Any(character => character is >= 'a' and <= 'z') ||
                string.IsNullOrWhiteSpace(word.SourcePath) ||
                !word.SourcePath.StartsWith("src/data/easy_chat/", StringComparison.Ordinal) || word.SourceLine <= 0) ||
            value.Words.Select(word => word.Id).Distinct().Count() != value.Words.Length)
            throw new InvalidDataException("Invalid or duplicated source Easy Chat word.");
        var words = value.Words.ToDictionary(word => word.Id);
        if (value.Groups.Any(group => group is null || string.IsNullOrWhiteSpace(group.Symbol) ||
                string.IsNullOrWhiteSpace(group.Name) || group.Order is not { Length: > 0 } ||
                group.Order.Distinct().Count() != group.Order.Length ||
                group.Order.Any(id => id >> 9 != group.Id || !words.ContainsKey(id))) ||
            !value.Groups.Select(group => (int)group.Id).Order().SequenceEqual(Enumerable.Range(0, 22)) ||
            !value.Groups.SelectMany(group => group.Order).Order().SequenceEqual(words.Keys.Order()))
            throw new InvalidDataException("Incomplete group or source word-order permutation.");
        if (value.Alphabet.Any(letter => letter is null || letter.Alternatives is null ||
                letter.Alternatives.Any(options => options is not { Length: 1 or 2 } ||
                    options.Distinct().Count() != options.Length || options.Any(id => !words.ContainsKey(id)) ||
                    options.Length == 2 && words[options[0]].Text != words[options[1]].Text)) ||
            !value.Alphabet.Select(letter => letter.Name).Order(StringComparer.Ordinal).SequenceEqual(
                new[] { "Others" }.Concat(Enumerable.Range('A', 26).Select(value => ((char)value).ToString())).Order(StringComparer.Ordinal)) ||
            value.DefaultProfile.Any(id => !words.ContainsKey(id)))
            throw new InvalidDataException("Invalid alphabet alternatives or default profile.");

        Words = new ReadOnlyDictionary<ushort, EasyChatWord002>(words);
        Groups = Array.AsReadOnly(value.Groups.OrderBy(group => group.Id).Select(group =>
            new EasyChatGroup002(group.Id, group.Symbol, group.Name, Array.AsReadOnly(group.Order.ToArray()))).ToArray());
        Alphabet = Array.AsReadOnly(value.Alphabet.Select(letter => new EasyChatAlphabet002(letter.Name,
            Array.AsReadOnly(letter.Alternatives.Select(options =>
                (IReadOnlyList<ushort>)Array.AsReadOnly(options.ToArray())).ToArray()))).ToArray());
        DefaultProfile = Array.AsReadOnly(value.DefaultProfile.ToArray());
        SourceHashes = new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(value.SourceHashes, StringComparer.Ordinal));
    }

    public static SourceEasyChatCatalog002 Parse(string json)
    {
        var value = JsonSerializer.Deserialize<Document>(json, new JsonSerializerOptions
        { PropertyNameCaseInsensitive = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow })
            ?? throw new InvalidDataException("Empty Easy Chat projection.");
        return new(value);
    }

    public IReadOnlyList<EasyChatGroup002> AvailableGroups(EasyChatUnlocks002 facts)
    {
        ValidateFacts(facts);
        return Groups.Where(group => GroupAvailable(group.Id, facts)).ToArray();
    }

    public IReadOnlyList<EasyChatWord002> WordsInGroup(byte group, EasyChatUnlocks002 facts)
    {
        if (group >= Groups.Count) throw new ArgumentOutOfRangeException(nameof(group));
        ValidateFacts(facts);
        return Groups[group].Order.Where(id => WordAvailable(id, facts)).Select(id => Words[id]).ToArray();
    }

    public IReadOnlyList<EasyChatWord002> WordsByLetter(int letter, EasyChatUnlocks002 facts)
    {
        if (letter < 0 || letter >= Alphabet.Count) throw new ArgumentOutOfRangeException(nameof(letter));
        ValidateFacts(facts);
        var result = new List<EasyChatWord002>();
        foreach (var alternatives in Alphabet[letter].Alternatives)
            foreach (ushort id in alternatives)
                if (WordAvailable(id, facts)) { result.Add(Words[id]); break; }
        return result;
    }

    public bool CanSelect(ushort id, EasyChatUnlocks002 facts)
    {
        ValidateFacts(facts);
        return id == EmptyWord || Words.ContainsKey(id) && WordAvailable(id, facts);
    }

    public string Text(ushort id) => id == EmptyWord ? "" : Words.TryGetValue(id, out var word)
        ? word.Text : throw new ArgumentOutOfRangeException(nameof(id));

    private static void ValidateFacts(EasyChatUnlocks002 facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(facts.SeenNational);
        if (facts.SeenNational.Any(number => number < 1 || number > PokedexCatalog002.Original.National.Count) ||
            facts.TrendySayings && facts.UnlockedTrendyIndices is null ||
            facts.UnlockedTrendyIndices?.Any(index => index is < 0 or > 32) == true)
            throw new ArgumentException("Missing or invalid Easy Chat unlock facts.", nameof(facts));
    }

    private static bool GroupAvailable(byte group, EasyChatUnlocks002 facts) => group switch
    {
        0 => facts.SeenNational.Count > 0,
        >= 1 and <= 16 => true,
        >= 17 and <= 19 => facts.GameClear,
        20 => facts.TrendySayings,
        21 => facts.National,
        _ => false
    };

    private bool WordAvailable(ushort id, EasyChatUnlocks002 facts)
    {
        var word = Words[id];
        byte group = (byte)(id >> 9);
        if (!GroupAvailable(group, facts)) return false;
        return group switch
        {
            0 => PokedexCatalog002.Original.Species.TryGetValue((ushort)(id & 511), out var species) &&
                facts.SeenNational.Contains(species.NationalNumber),
            // Effective source returns TRUE for the entire national group;
            // its extra restricted-species GET_SEEN call has no returned value.
            21 or 18 or 19 => true,
            20 => facts.UnlockedTrendyIndices!.Contains(id & 511),
            _ => word.Enabled
        };
    }
}
