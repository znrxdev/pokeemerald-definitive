using Emerald.World;

namespace Emerald.Application;

public sealed record AuthoredChoiceSnapshot(string ExecutionId, long Revision, string Prompt,
    IReadOnlyList<EventChoiceOption> Options, int Selection, bool CanCancel);

public sealed partial class WorldEventSession
{
    private int? _choiceAnswer;
    private long _choiceRevision;
    private bool _choiceYes = true;
    private int _authoredChoiceSelection;

    public AuthoredChoiceSnapshot? AuthoredChoice => IsActive && _executor?.Context.PendingChoiceMenu is { } menu
        ? new(_executor.ExecutionId, _choiceRevision, menu.Prompt ?? _dialogue.LastText, menu.Options,
            _authoredChoiceSelection, menu.CancelIndex is not null)
        : null;

    public void NavigateAuthoredChoice(int delta)
    {
        if (AuthoredChoice is not { } choice || delta is not (-1 or 1)) return;
        _authoredChoiceSelection = (_authoredChoiceSelection + delta + choice.Options.Count) % choice.Options.Count;
        _choiceRevision++;
    }

    public EventCommandResult SelectAuthoredChoice(string owner, long revision, bool cancel = false)
    {
        if (AuthoredChoice is not { } choice || choice.ExecutionId != owner || choice.Revision != revision)
            return Result(false, "StaleAuthoredChoice");
        int? selection = cancel ? _executor!.Context.PendingChoiceMenu!.CancelIndex : choice.Selection;
        return selection is { } index ? CommitChoice(index) : Result(false, "ChoiceCancellationDisabled");
    }

    public SourceChoiceSnapshot? Choice => IsActive && _executor?.Context.PendingChoiceVariable is not null
        ? new(_executor.ExecutionId, _choiceRevision, _dialogue.LastText, _choiceYes)
        : null;

    public bool CanConfirmDialogue =>
        IsActive && AuthoredChoice is null && _dialogue.IsOpen && !_dialogue.AutoPrinting && DialogueAwaitsInput();

    private bool DialogueAwaitsInput() =>
        _executor?.Context.Phase is WorldEventPhase.SuspendedForChoice or WorldEventPhase.SuspendedForText ||
        TrainerBattles?.Phase is TrainerCampaignPhase.Intro or TrainerCampaignPhase.DefeatText;

    public void NavigateChoice()
    {
        if (Choice is not null)
        {
            _choiceYes = !_choiceYes;
            _choiceRevision++;
        }
    }

    public EventCommandResult SelectChoice(string owner, long revision, bool? yes = null)
    {
        if (Choice is not { } choice || choice.ExecutionId != owner || choice.Revision != revision)
            return Result(false, "StaleSourceChoice");

        return CommitChoice((yes ?? _choiceYes) ? 1 : 0);
    }

    private EventCommandResult CommitChoice(int answer)
    {
        _choiceAnswer = answer;
        _authoredChoiceSelection = 0;
        _choiceYes = true;
        _choiceRevision++;
        try
        {
            Resume(acknowledged: true);
            return Result(true, "SourceChoiceCommitted");
        }
        catch (Exception ex)
        {
            _choiceAnswer = null;
            return Result(false, "EventFailed: " + Recover(ex));
        }
    }

    private int? ConsumeChoice(string _)
    {
        var answer = _choiceAnswer;
        _choiceAnswer = null;
        return answer;
    }

    public EventCommandResult Confirm(string executionId, long revision)
    {
        if (!IsActive || _executor?.ExecutionId != executionId || _dialogue.Snapshot?.Revision != revision)
            return Result(false, "StaleDialogueAcknowledgement");
        if (AuthoredChoice is not null)
            return Result(false, "ChoiceOwnsInput");
        if (_dialogue.AutoPrinting)
            return Result(false, "SourceAutoPrintingOwnsInput");
        if (_executor.Context.Phase == WorldEventPhase.SuspendedForSound)
            return Result(false, "SoundWaitOwnsInput");
        if (!DialogueAwaitsInput())
            return Result(false, "SourceWaitOwnsInput");

        try
        {
            if (_dialogue.Reveal())
                return Result(true, "TextRevealed");
            if (_executor.Context.Phase == WorldEventPhase.SuspendedForText)
            {
                if (!_dialogue.IsFullyPrinted)
                {
                    Sounds?.Play(executionId, "SE_SELECT");
                    _dialogue.Advance();
                }
                return Result(true, "SourceMessagePrinting");
            }
            if (!_dialogue.Advance())
            {
                Sounds?.Play(executionId, "SE_SELECT");
                return Result(true, "PageAdvanced");
            }

            if (TrainerBattles is { Phase: TrainerCampaignPhase.Intro or TrainerCampaignPhase.DefeatText })
            {
                TrainerBattles.ConfirmDialogue(executionId);
                if (TrainerBattles.Phase == TrainerCampaignPhase.Active)
                    return Result(true, "TrainerBattleActive");
                if (TrainerBattles.Phase == TrainerCampaignPhase.Evolving)
                    return Result(true, "TrainerEvolutionPending");
                Resume(acknowledged: false);
            }
            else
            {
                Resume(acknowledged: true);
            }
            return AcceptedContinuation();
        }
        catch (Exception ex)
        {
            return Result(false, "EventFailed: " + Recover(ex));
        }
    }

    public EventCommandResult CancelDialogue() =>
        Result(false, IsActive ? "CancellationNotAllowedByMessageScript" : "NoActiveEvent");
}

internal sealed class EventDialogueService(EventContentCatalog content, WorldState world, GameOptions options, ApplicationGameState? game = null) : IDialogueService
{
    internal void ApplyOptions(GameOptions value)
    {
        value.Validate();
        options = value;
    }

    private readonly List<string> _history = [];
    private string _executionId = "";
    private string _speaker = "";
    private SourceDialogueEntry? _entry;
    private string[] _pages = [];
    private int _page;
    private long _revision;
    private readonly SourceTextPlayback _playback = new();
    public string LastText { get; private set; } = "";
    public bool IsOpen => _entry is not null;
    public bool AutoPrinting { get; private set; }
    public bool IsFullyPrinted =>
        !IsOpen || _page + 1 == _pages.Length && (!content.SceneServicesEnabled || _playback.Complete);
    public string? CurrentMessage => _entry?.Id;
    public IReadOnlyList<string> History => _history.AsReadOnly();

    public DialogueSnapshot? Snapshot => _entry is null ? null : new(
        _executionId, _revision, _entry.Id, _speaker, _pages[_page], _page + 1, _pages.Length,
        _entry.RawText, _entry.SourcePath,
        VisibleText: content.SceneServicesEnabled ? _playback.Text[.._playback.VisibleCharacters] : null,
        TextComplete: !content.SceneServicesEnabled || _playback.Complete);

    public void Tick()
    {
        if (IsOpen && content.SceneServicesEnabled)
            _playback.Tick(options);
    }

    public bool Reveal()
    {
        if (!content.SceneServicesEnabled || _playback.Complete)
            return false;
        _playback.RevealToNextPause();
        return true;
    }

    internal string? SelectedCutUser { get; set; }

    public void Bind(string executionId, string speaker)
    {
        _executionId = executionId;
        _speaker = speaker;
    }

    public void Show(string id)
        => Begin(id == FieldNotice?.Id ? FieldNotice : content.Dialogue(id), autoPrint: false);

    internal SourceDialogueEntry? FieldNotice { get; set; }

    internal void ShowAutomatically(SourceDialogueEntry entry)
    {
        if (!content.SceneServicesEnabled)
            throw new InvalidOperationException("Source scene text is unavailable.");
        if (IsOpen)
            Close();
        Begin(entry, autoPrint: true);
    }

    private void Begin(SourceDialogueEntry entry, bool autoPrint)
    {
        if (IsOpen)
            throw new InvalidOperationException("Dialogue already open.");
        _entry = entry;
        AutoPrinting = autoPrint;
        bool authored = content.IsAuthoredDialogue(entry.Id);
        string text = content.SceneServicesEnabled && !autoPrint && !authored
            ? SourceTextVariables.Expand(entry.DisplayText, world.TextVariables) : entry.DisplayText;
        if (authored && (text.Contains("{PLAYER}", StringComparison.Ordinal) ||
                         text.Contains("{KUN}", StringComparison.Ordinal)))
            text = text.Replace("{KUN}", "", StringComparison.Ordinal)
                       .Replace("{PLAYER}", world.PlayerName, StringComparison.Ordinal);
        if (game is not null && authored && text.Contains("{CUT_USER}", StringComparison.Ordinal))
            text = text.Replace("{CUT_USER}", SelectedCutUser ?? AuthoredPartyEvents.FindUser(game, Emerald.Content.FieldMove.Cut) ?? "A Pokémon");
        if (authored && text.Contains("{DEWFORD_TREND}", StringComparison.Ordinal))
        {
            var trend = game?.DailyState?.Trends[0] ??
                throw new InvalidOperationException("The campaign has no saved trend record.");
            text = text.Replace("{DEWFORD_TREND}", EasyChatDisplayText.Word(trend.FirstWord) + " " +
                EasyChatDisplayText.Word(trend.SecondWord), StringComparison.Ordinal);
        }
        LastText = text;
        _pages = content.SceneServicesEnabled
            ? SourcePages(text)
            : text.Split('\f').Select(page => page.Replace('\u001b', '\n')).ToArray();
        _page = 0;
        _revision++;
        _history.Add(entry.Id);
        if (content.SceneServicesEnabled)
            _playback.Load(_pages[_page]);
    }

    public bool Advance()
    {
        if (!IsOpen)
            throw new InvalidOperationException("No dialogue.");
        _revision++;
        if (_page + 1 < _pages.Length)
        {
            _page++;
            if (content.SceneServicesEnabled)
                _playback.Load(_pages[_page]);
            return false;
        }
        return true;
    }

    public void Close()
    {
        _entry = null;
        _pages = [];
        AutoPrinting = false;
        _revision++;
    }

    private static string[] SourcePages(string text)
    {
        var pages = new List<string>();
        foreach (string paragraph in text.Split('\f'))
        {
            string? prior = null;
            foreach (string step in paragraph.Split('\u001b'))
            {
                string view = prior is null ? step : prior.Split('\n').Last() + "\n" + step;
                pages.Add(view);
                prior = view;
            }
        }
        return pages.ToArray();
    }
}
