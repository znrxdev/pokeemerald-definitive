using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Application;

public enum EvolutionPhase
{
    FadeIn, IntroText, BeforeAnimation, IntroSound, BackdropFade, Transformation, AfterAnimation,
    Congratulations, Stopped, LearnIntro, LearnLimit, LearnQuestion, YesNo, Summary,
    CannotForget, ForgetCount, Forgot, And, Learned, NotLearned, LearnDelay, FadeOut, Completed, LevelUp
}
public sealed record EvolutionCue(long Sequence, string Kind, string Identity, SpeciesId? Species = null);
public readonly record struct EvolutionAudioFeedback(long AppliedSequence, bool EffectPlaying, bool CryPlaying);

/// <summary>Source evolution and move learning presentation. Application owns text, identity and particle draws.</summary>
public sealed class EvolutionScene
{
    private readonly ApplicationGameState _state;
    private readonly BattleEvolutionBatch? _batch;
    private readonly EvolutionProposal? _proposal;
    private readonly PartyMoveLearningSession? _levelUpLearning;
    private readonly GameOptions _options;
    private readonly string _playerName;
    private readonly PlayerAvatar _avatar;
    private readonly SourceTextPlayback _text = new();
    private readonly List<EvolutionCue> _cues = [];
    private readonly List<ushort> _sprayDraws = [];
    private int _phaseTick, _learnDelayTicks;
    private string _forgotten = "";
    private string _learningName = "";
    private bool _canceled;
    private int? _canceledAt;
    private EvolutionAudioFeedback _audio;

    public EvolutionScene(ApplicationGameState state, BattleEvolutionBatch batch, GameOptions options,
        string playerName, PlayerAvatar avatar) : this(state, options, playerName, avatar)
    {
        _batch = batch;
        _proposal = batch.Current ?? throw new InvalidOperationException("An evolution proposal is required.");
        BeforeArt = ResolveArt(Before.Pokemon.Species);
        AfterArt = ResolveArt(After.Pokemon.Species);
        Change(EvolutionPhase.FadeIn);
        Cue("STOP", "");
    }

    internal EvolutionScene(ApplicationGameState state, PartyMoveLearningSession learning, GameOptions options,
        string playerName, PlayerAvatar avatar) : this(state, options, playerName, avatar)
    {
        _levelUpLearning = learning;
        BeforeArt = ResolveArt(Before.Pokemon.Species);
        Message(EvolutionPhase.LevelUp, $"{LearnerName} grew to Lv. {Before.Pokemon.Level}!");
        Cue("SE", "MUS_LEVEL_UP");
    }

    private EvolutionScene(ApplicationGameState state, GameOptions options, string playerName, PlayerAvatar avatar)
    {
        _state = state;
        _options = options;
        _playerName = playerName;
        _avatar = avatar;
    }

    public EvolutionProposal Proposal => _proposal ?? throw new InvalidOperationException("This scene only owns move learning.");
    public PartyPokemon Before => _proposal?.Before ?? _levelUpLearning!.Member;
    public PartyPokemon After => _proposal?.After ?? Before;
    private int Slot => _proposal?.Slot ?? _levelUpLearning!.Slot;
    private MoveId? PendingMove => _batch?.PendingMove ?? _levelUpLearning?.PendingMove;
    public EvolutionSpeciesArt? BeforeArt { get; }
    public EvolutionSpeciesArt? AfterArt { get; }
    public EvolutionPhase Phase { get; private set; }
    public int PhaseTick => _phaseTick;
    public int AnimationTick { get; private set; } = -1;
    public int? CanceledAt => _canceledAt;
    public int ExplicitDraws => _sprayDraws.Count;
    public bool Complete => Phase == EvolutionPhase.Completed;
    public string Text => _text.Text[.._text.VisibleCharacters];
    public bool TextComplete => _text.Complete;
    public bool Yes { get; private set; } = true;
    public int SelectedMove { get; private set; }
    public int SummaryPage { get; private set; } = 2;
    public IReadOnlyList<EvolutionCue> Cues => _cues.AsReadOnly();
    public bool AfterVisible => !_canceled && (_batch?.Committed == true || Phase == EvolutionPhase.AfterAnimation);
    public bool WaitingForConfirmation => _text.Complete && !WaitingForSound && Phase is
        EvolutionPhase.LevelUp or EvolutionPhase.Congratulations or EvolutionPhase.Stopped or EvolutionPhase.LearnIntro or
        EvolutionPhase.LearnLimit or EvolutionPhase.CannotForget or
        EvolutionPhase.ForgetCount or EvolutionPhase.Forgot or EvolutionPhase.And or
        EvolutionPhase.Learned or EvolutionPhase.NotLearned;
    private bool WaitingForSound => Phase is EvolutionPhase.LevelUp or EvolutionPhase.Congratulations or EvolutionPhase.Learned
        && _audio.EffectPlaying;
    private string BeforeName => DisplayName(Before);
    private string LearnerName => DisplayName(After);
    private static string DisplayName(PartyPokemon member) => member.Nickname ?? SpeciesCatalog.Get(member.Pokemon.Species).Name;
    private string MoveName => _learningName;
    public SourceEvolutionPresentation.Frame? Graphics => AnimationTick < 0 ? null
        : SourceEvolutionPresentation.At(AnimationTick, SourceEvolutionPresentation.CreateSpray(
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_sprayDraws)), _canceledAt);

    public CampaignMenuView? MoveSummary => Phase == EvolutionPhase.Summary
        ? new("Summary", "", [], 0, [], "", 0)
        {
            Summary = CampaignPokemonSummary.Create(_state.Party.Slots[Slot]!,
                SummaryPage, SelectedMove, null, _state.PlayerIdentity, _playerName, _avatar)
                with { LearningMove = CampaignPokemonSummary.MoveView(PendingMove!.Value) }
        } : null;

    public void Tick(EvolutionAudioFeedback audio, bool cancelHeld = false, bool otherKeyHeld = false)
    {
        _audio = audio;
        if (Complete || audio.AppliedSequence < (_cues.LastOrDefault()?.Sequence ?? 0)) return;
        _phaseTick++;
        _text.Tick(_options);
        switch (Phase)
        {
            case EvolutionPhase.FadeIn:
                if (_phaseTick >= SourceEvolutionPresentation.FadeEndAge(0))
                    Message(EvolutionPhase.IntroText, $"What?\n{BeforeName} is evolving!");
                break;
            case EvolutionPhase.IntroText:
                if (_text.Complete)
                {
                    Change(EvolutionPhase.BeforeAnimation);
                    Cry(BeforeArt, Before.Pokemon.Species);
                }
                break;
            case EvolutionPhase.BeforeAnimation:
                if (_phaseTick >= AnimationDuration(BeforeArt))
                {
                    Change(EvolutionPhase.IntroSound);
                    Cue("SE", "MUS_EVOLUTION_INTRO");
                }
                break;
            case EvolutionPhase.IntroSound:
                if (!audio.EffectPlaying)
                {
                    Change(EvolutionPhase.BackdropFade);
                    Cue("BGM", "MUS_EVOLUTION");
                }
                break;
            case EvolutionPhase.BackdropFade:
                if (_phaseTick >= SourceEvolutionPresentation.FadeEndAge(4))
                {
                    Change(EvolutionPhase.Transformation);
                    AnimationTick = 0;
                    Cue("SE", "SE_M_MEGA_KICK");
                }
                break;
            case EvolutionPhase.Transformation:
                AdvanceTransformation(cancelHeld, otherKeyHeld);
                break;
            case EvolutionPhase.AfterAnimation:
                if (_canceled)
                {
                    if (_phaseTick >= AnimationDuration(BeforeArt))
                        Message(EvolutionPhase.Stopped, $"Huh? {BeforeName}\nstopped evolving!");
                }
                else if (!audio.CryPlaying)
                {
                    _batch!.Commit();
                    Message(EvolutionPhase.Congratulations,
                        $"Congratulations! Your {BeforeName}\nevolved into {SpeciesCatalog.Get(After.Pokemon.Species).Name}!");
                    Cue("SE", "MUS_EVOLVED");
                }
                break;
            case EvolutionPhase.LearnDelay:
                if (!audio.EffectPlaying && ++_learnDelayTicks >= 64) NextMove();
                break;
            case EvolutionPhase.LearnQuestion:
                if (_text.Complete) { Yes = true; Change(EvolutionPhase.YesNo); }
                break;
            case EvolutionPhase.FadeOut:
                if (_phaseTick >= SourceEvolutionPresentation.FadeEndAge(0))
                {
                    _batch?.Finish(_canceled);
                    Change(EvolutionPhase.Completed);
                    Cue("RESTORE", "");
                }
                break;
        }
    }

    private void AdvanceTransformation(bool cancelHeld, bool otherKeyHeld)
    {
        int next = AnimationTick + 1;
        if (!_canceled && SourceEvolutionPresentation.CanCancel(next, cancelHeld, otherKeyHeld))
        {
            _canceled = true;
            _canceledAt = next;
        }
        if (!_canceled && next == SourceEvolutionPresentation.RestoreTick && !_audio.EffectPlaying)
            return;
        AnimationTick = next;
        if (_canceled)
        {
            if (next == SourceEvolutionPresentation.CancellationAt(_canceledAt!.Value).FadeStartsAt)
                Cue("STOP", "");
            if (next == SourceEvolutionPresentation.CancellationAt(_canceledAt.Value).CryStartsAt)
            {
                Change(EvolutionPhase.AfterAnimation);
                Cry(BeforeArt, Before.Pokemon.Species);
            }
            return;
        }
        int count = SourceEvolutionPresentation.SprayDrawCountAt(next - SourceEvolutionPresentation.SprayStart);
        for (int draw = 0; draw < count; draw++) _sprayDraws.Add(_state.Random.Next16());
        string? cue = next switch
        {
            SourceEvolutionPresentation.ArcStart => "SE_M_BUBBLE_BEAM2",
            SourceEvolutionPresentation.CircleStart => "SE_SHINY",
            SourceEvolutionPresentation.SprayStart => "SE_M_PETAL_DANCE",
            SourceEvolutionPresentation.ExpSoundTick => "SE_EXP",
            _ => null
        };
        if (cue is not null) Cue("SE", cue);
        if (next == SourceEvolutionPresentation.RestoreTick) Cue("STOP", "");
        if (next == SourceEvolutionPresentation.PostCryTick)
        {
            Change(EvolutionPhase.AfterAnimation);
            Cry(AfterArt, After.Pokemon.Species);
        }
    }

    public bool Handle(CampaignMenuCommand command)
    {
        if (Complete) return false;
        if (Phase == EvolutionPhase.YesNo)
        {
            if (command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
            {
                Yes = command == CampaignMenuCommand.Up;
                Cue("SE", "SE_SELECT");
            }
            else if (command is CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)
            {
                Cue("SE", "SE_SELECT");
                if (command == CampaignMenuCommand.Cancel || !Yes) Decline();
                else Change(EvolutionPhase.Summary);
            }
            return true;
        }
        if (Phase == EvolutionPhase.Summary)
        {
            if (command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
                SelectedMove = (SelectedMove + (command == CampaignMenuCommand.Up ? 4 : 1)) % 5;
            else if (command is CampaignMenuCommand.Left or CampaignMenuCommand.Right)
                SummaryPage = SummaryPage == 2 ? 3 : 2;
            else if (command == CampaignMenuCommand.Cancel) Decline();
            else if (command == CampaignMenuCommand.Confirm)
            {
                if (SelectedMove == 4) Decline();
                else if (!SourceMoveLearningRules005.CanForget((MoveId)_state.Party.Slots[Slot]!.Moves[SelectedMove].MoveId))
                    Message(EvolutionPhase.CannotForget, "HM moves can't be\nforgotten now.");
                else
                {
                    _forgotten = MoveCatalog.Get((MoveId)_state.Party.Slots[Slot]!.Moves[SelectedMove].MoveId).Name;
                    ResolveMove(SelectedMove);
                    Message(EvolutionPhase.ForgetCount,
                        "One…{PAUSE 10}two…{PAUSE 10}and…{PAUSE 10}{PAUSE 20}{PLAY_SE SE_BALL_BOUNCE_1}ta-da!");
                }
            }
            return true;
        }
        if (command is not (CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)) return false;
        if (!_text.Complete)
        {
            _text.RevealToNextPause();
            return true;
        }
        if (!WaitingForConfirmation) return false;
        Cue("SE", "SE_SELECT");
        switch (Phase)
        {
            case EvolutionPhase.LevelUp:
            case EvolutionPhase.Congratulations: NextMove(); break;
            case EvolutionPhase.Stopped: Change(EvolutionPhase.FadeOut); break;
            case EvolutionPhase.LearnIntro:
                Message(EvolutionPhase.LearnLimit, $"However, {LearnerName} already knows four moves.");
                break;
            case EvolutionPhase.LearnLimit:
                Message(EvolutionPhase.LearnQuestion,
                    $"Should another move be forgotten and replaced with {MoveName}?");
                break;
            case EvolutionPhase.CannotForget: Change(EvolutionPhase.Summary); break;
            case EvolutionPhase.ForgetCount:
                Message(EvolutionPhase.Forgot, $"{LearnerName} forgot {_forgotten}…");
                break;
            case EvolutionPhase.Forgot: Message(EvolutionPhase.And, "And…"); break;
            case EvolutionPhase.And: Learned(); break;
            case EvolutionPhase.Learned: _learnDelayTicks = 0; Change(EvolutionPhase.LearnDelay); break;
            case EvolutionPhase.NotLearned: NextMove(); break;
        }
        return true;
    }

    private void NextMove()
    {
        if ((_batch?.BeginNextMove() ?? _levelUpLearning?.PendingMove) is not { } move)
        { Change(EvolutionPhase.FadeOut); return; }
        _learningName = MoveCatalog.Get(move).Name;
        SelectedMove = 0;
        SummaryPage = 2;
        if (_state.Party.Slots[Slot]!.Moves.Count == 4)
            Message(EvolutionPhase.LearnIntro, $"{LearnerName} wants to learn the move {MoveName}.");
        else
        {
            string learned = MoveName;
            ResolveMove();
            Learned(learned);
        }
    }

    private void Learned(string? move = null)
    {
        Message(EvolutionPhase.Learned, $"{LearnerName} learned {move ?? MoveName}!");
        Cue("RESTORE", "");
        Cue("SE", "MUS_LEVEL_UP");
    }
    private void Decline()
    {
        string move = MoveName;
        ResolveMove(decline: true);
        Message(EvolutionPhase.NotLearned, $"{LearnerName} did not learn {move}.");
    }
    private void Message(EvolutionPhase phase, string text)
    {
        Change(phase);
        _text.Load(text, sound => Cue("SE", sound));
    }

    private void ResolveMove(int? slot = null, bool decline = false)
    {
        if (_batch is not null) _batch.ResolveMove(slot, decline);
        else _levelUpLearning!.Resolve(slot, decline);
    }
    private void Change(EvolutionPhase phase) { Phase = phase; _phaseTick = 0; }
    private void Cue(string kind, string identity, SpeciesId? species = null) => _cues.Add(new(_cues.Count + 1, kind, identity, species));

    public static int AnimationDuration(EvolutionSpeciesArt? art) =>
        (art?.FrontAnimFrames.Sum(frame => frame.Duration) ?? 0) + 2;

    private void Cry(EvolutionSpeciesArt? art, SpeciesId species)
    {
        string? resource = art?.CryResource ?? SourceCryBoundary.Resource(species);
        if (resource is not null) Cue("CRY", resource, species);
    }

    private static EvolutionSpeciesArt? ResolveArt(SpeciesId species)
    {
        if (SourceEvolutionResources.Art(species) is { } art) return art;
        var front = SourceBattleAppearance.Original.FirstOrDefault(row =>
            row.Species == (ushort)species && !row.Player && !row.Female);
        if (front is null) return null;
        // Reuse the integrated battle frame track whenever it is complete.
        var (family, _) = SourceKnockoutReaction.FamiliesFor(species);
        var track = SourceFrontFrameTrack.For(species, family);
        if (track is null) return null;
        return new((ushort)species, family, track.Steps, front.NormalResource, track.NormalSecondResource,
            front.ShinyResource, track.ShinySecondResource, SourceCryBoundary.Resource(species));
    }
}
