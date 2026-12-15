namespace Emerald.Content;

public sealed record ChoiceAction(string Prompt, NativeChoiceOption[] Options, string? CancelOption = null) : NativeAction
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? TextId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool YesNo { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? RepeatOption { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? RepeatTextId { get; init; }

    public const int MinOptions = 2;
    public const int MaxOptions = 5;
    public const int MaxOptionText = 18;
}

public sealed record NativeChoiceOption(string Id, string Text, NativeAction[] Actions);
