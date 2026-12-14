namespace Emerald.Content;

public sealed record ChoiceAction(string Prompt, NativeChoiceOption[] Options, string? CancelOption = null) : NativeAction
{
    public const int MinOptions = 2;
    public const int MaxOptions = 5;
    public const int MaxOptionText = 18;
}

public sealed record NativeChoiceOption(string Id, string Text, NativeAction[] Actions);
