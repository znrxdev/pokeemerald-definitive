namespace Emerald.Core;

/// <summary>The letter itself, independent of the current carrier or mailbox position.</summary>
public sealed class WrittenMail002
{
    public const int WordCount = 9;
    public ItemId Item { get; }
    public ushort Species { get; }
    public string Author { get; }
    public uint AuthorTrainerId { get; }
    public IReadOnlyList<ushort> Words { get; }

    public WrittenMail002(ItemId item, ushort species, string author, uint authorTrainerId, IReadOnlyList<ushort> words)
    {
        if (item != ItemId.OrangeMail ||
            !(species is >= 30000 and < 30028 || CompleteSpeciesCatalog.TryGet(species, out _)) ||
            author is not { Length: >= 1 and <= 7 } || !author.All(char.IsLetterOrDigit) ||
            words is not { Count: WordCount } || words.All(id => id == SourceEasyChatCatalog002.EmptyWord) ||
            words.Any(id => id != SourceEasyChatCatalog002.EmptyWord && !SourceEasyChatCatalog002.Original.Words.ContainsKey(id)))
            throw new InvalidDataException("Invalid source Orange Mail letter.");
        Item = item;
        Species = species;
        Author = author;
        AuthorTrainerId = authorTrainerId;
        Words = Array.AsReadOnly(words.ToArray());
    }

    public static ushort SpeciesOf(PartyPokemon carrier)
    {
        ushort species = (ushort)carrier.Pokemon.Species;
        if (species != 201) return species;
        uint pid = carrier.Personality;
        uint form = ((pid >> 18 & 0xC0) | (pid >> 12 & 0x30) | (pid >> 6 & 0xC) | (pid & 3)) % 28;
        return (ushort)(30000 + form);
    }
}
