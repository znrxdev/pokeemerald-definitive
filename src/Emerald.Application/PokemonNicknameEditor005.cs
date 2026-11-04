using Emerald.Core;

namespace Emerald.Application;

public sealed record PokemonNicknameView005(SpeciesId Species, string SpeciesName,
    string Text, int Page, int Column, int Row, BattleDisplayGender001 Gender)
{
    public bool BoxName { get; init; }
    public bool WaldaPhrase { get; init; }
}

/// <summary>The original nickname keyboard is transient input, not a second party or save owner.</summary>
public sealed class PokemonNicknameEditor005(bool boxName = false, string? waldaPhrase = null)
{
    public static readonly string[][] Keys =
    [
        ["ABCDEF .", "GHIJKL ,", "MNOPQRS ", "TUVWXYZ "],
        ["abcdef .", "ghijkl ,", "mnopqrs ", "tuvwxyz "],
        ["01234 ", "56789 ", "!?♂♀/-", "…“”‘' "]
    ];
    public static readonly int[][] Columns =
    [
        [0,12,24,56,68,80,92,123],
        [0,12,24,56,68,80,92,123],
        [0,22,44,66,88,110]
    ];
    private int _lastKeyboardRow;
    public bool IsWaldaPhrase => waldaPhrase is not null;
    public string Text { get; private set; } = waldaPhrase ?? "";
    public int Page { get; private set; }
    public int Column { get; private set; }
    public int Row { get; private set; }
    public bool Complete { get; private set; }
    public string? Result { get; private set; }
    public int ColumnCount => Page == 2 ? 6 : 8;

    public bool Type(char character)
    {
        if (Complete || Text.Length >= (IsWaldaPhrase ? WaldaWallpaper005.PhraseLength : boxName ? 8 : NicknameRules.MaxLength) ||
            !Keys.SelectMany(page => page).Any(row => row.Contains(character))) return false;
        Text += character;
        return true;
    }

    public void Delete()
    {
        if (!Complete && Text.Length > 0) Text = Text[..^1];
    }

    public void ChangePage()
    {
        if (Complete) return;
        bool button = Column == ColumnCount;
        Page = (Page + 1) % 3;
        Column = button ? ColumnCount : Math.Min(Column, ColumnCount-1);
        if (!button) Row = Math.Min(Row, 3);
    }

    public void Move(int dx, int dy)
    {
        if (Complete || Math.Abs(dx)+Math.Abs(dy) != 1) return;
        int previous = Column;
        Column = (Column + dx + ColumnCount + 1) % (ColumnCount+1);
        Row += dy;
        if (dx != 0)
        {
            if (Column == ColumnCount)
            {
                _lastKeyboardRow = Row;
                Row = new[] { 0,1,1,2 }[Row];
            }
            else if (previous == ColumnCount) Row = Row == 1 ? _lastKeyboardRow : Row == 0 ? 0 : 3;
        }
        int rows = Column == ColumnCount ? 3 : 4;
        Row = (Row+rows)%rows;
        if (Column == ColumnCount && Row == 0) _lastKeyboardRow = 1;
        if (Column == ColumnCount && Row == 2) _lastKeyboardRow = 2;
    }

    public void Handle(CampaignMenuCommand001 command)
    {
        switch(command)
        {
            case CampaignMenuCommand001.Up: Move(0,-1); break;
            case CampaignMenuCommand001.Down: Move(0,1); break;
            case CampaignMenuCommand001.Left: Move(-1,0); break;
            case CampaignMenuCommand001.Right: Move(1,0); break;
            case CampaignMenuCommand001.Confirm: Activate(); break;
            case CampaignMenuCommand001.Cancel: Delete(); break;
            case CampaignMenuCommand001.Select: ChangePage(); break;
            case CampaignMenuCommand001.Start: Column=ColumnCount; Row=2; break;
        }
    }

    public void Activate()
    {
        if (Complete) return;
        if (Column < ColumnCount) Type(Keys[Page][Row][Column]);
        else if (Row == 0) ChangePage();
        else if (Row == 1) Delete();
        else Submit();
    }

    public void Submit()
    {
        if (Complete) return;
        if (!IsWaldaPhrase && !string.IsNullOrWhiteSpace(Text)) NicknameRules.Validate(Text);
        Result = (IsWaldaPhrase ? Text.Length == 0 : string.IsNullOrWhiteSpace(Text)) ? null : Text;
        Complete = true;
    }

    public void Abandon() { if (!Complete) { Result = null; Complete = true; } }

    public PokemonNicknameView005 Snapshot(PartyPokemon member)
    {
        var species = SpeciesCatalog.Get(member.Pokemon.Species);
        return new(member.Pokemon.Species, species.Name, Text, Page, Column, Row,
            BattleCardData001.Gender(member.Personality,species.GenderRatio));
    }

    public PokemonNicknameView005 BoxSnapshot005() =>
        new(default, "", Text, Page, Column, Row, BattleDisplayGender001.Genderless) { BoxName = true };

    public PokemonNicknameView005 WaldaSnapshot005() =>
        new(default, "", Text, Page, Column, Row, BattleDisplayGender001.Genderless) { WaldaPhrase = true };
}
