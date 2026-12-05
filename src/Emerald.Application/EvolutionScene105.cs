using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Application;

public enum EvolutionPhase105
{
    FadeIn, IntroText, BeforeAnimation, IntroSound, BackdropFade, Transformation, AfterAnimation,
    Congratulations, Stopped, LearnIntro, LearnLimit, LearnQuestion, YesNo, Summary,
    CannotForget, ForgetCount, Forgot, And, Learned, NotLearned, LearnDelay, FadeOut, Completed, LevelUp
}
public sealed record EvolutionCue105(long Sequence, string Kind, string Identity, SpeciesId? Species = null);
public readonly record struct EvolutionAudioFeedback105(long AppliedSequence, bool EffectPlaying, bool CryPlaying);

/// <summary>Source evolution and move learning presentation. Application owns text, identity and particle draws.</summary>
public sealed class EvolutionScene105
{
    private readonly ApplicationGameState _state;
    private readonly BattleEvolutionBatch105? _batch;
    private readonly EvolutionProposal105? _proposal;
    private readonly PartyMoveLearningSession? _levelUpLearning;
    private readonly GameOptions _options;
    private readonly string _playerName;
    private readonly PlayerAvatar _avatar;
    private readonly SourceTextPlayback _text = new();
    private readonly List<EvolutionCue105> _cues = [];
    private readonly List<ushort> _sprayDraws = [];
    private int _phaseTick, _learnDelayTicks;
    private string _forgotten = "";
    private string _learningName = "";
    private bool _canceled;
    private int? _canceledAt;
    private EvolutionAudioFeedback105 _audio;

    public EvolutionScene105(ApplicationGameState state, BattleEvolutionBatch105 batch, GameOptions options,
        string playerName, PlayerAvatar avatar) : this(state, options, playerName, avatar)
    {
        _batch = batch;
        _proposal = batch.Current ?? throw new InvalidOperationException("An evolution proposal is required.");
        BeforeArt = ResolveArt(Before.Pokemon.Species);
        AfterArt = ResolveArt(After.Pokemon.Species);
        Change(EvolutionPhase105.FadeIn);
        Cue("STOP", "");
    }

    internal EvolutionScene105(ApplicationGameState state, PartyMoveLearningSession learning, GameOptions options,
        string playerName, PlayerAvatar avatar) : this(state, options, playerName, avatar)
    {
        _levelUpLearning = learning;
        BeforeArt = ResolveArt(Before.Pokemon.Species);
        Message(EvolutionPhase105.LevelUp, $"{LearnerName} grew to Lv. {Before.Pokemon.Level}!");
        Cue("SE", "MUS_LEVEL_UP");
    }

    private EvolutionScene105(ApplicationGameState state, GameOptions options, string playerName, PlayerAvatar avatar)
    {
        _state = state;
        _options = options;
        _playerName = playerName;
        _avatar = avatar;
    }

    public EvolutionProposal105 Proposal => _proposal ?? throw new InvalidOperationException("This scene only owns move learning.");
    public PartyPokemon Before => _proposal?.Before ?? _levelUpLearning!.Member;
    public PartyPokemon After => _proposal?.After ?? Before;
    private int Slot => _proposal?.Slot ?? _levelUpLearning!.Slot;
    private MoveId? PendingMove => _batch?.PendingMove ?? _levelUpLearning?.PendingMove;
    public EvolutionSpeciesArt105? BeforeArt { get; }
    public EvolutionSpeciesArt105? AfterArt { get; }
    public EvolutionPhase105 Phase { get; private set; }
    public int PhaseTick => _phaseTick;
    public int AnimationTick { get; private set; } = -1;
    public int? CanceledAt => _canceledAt;
    public int ExplicitDraws => _sprayDraws.Count;
    public bool Complete => Phase == EvolutionPhase105.Completed;
    public string Text => _text.Text[.._text.VisibleCharacters];
    public bool TextComplete => _text.Complete;
    public bool Yes { get; private set; } = true;
    public int SelectedMove { get; private set; }
    public int SummaryPage { get; private set; } = 2;
    public IReadOnlyList<EvolutionCue105> Cues => _cues.AsReadOnly();
    public bool AfterVisible => !_canceled && (_batch?.Committed == true || Phase == EvolutionPhase105.AfterAnimation);
    public bool WaitingForConfirmation => _text.Complete && !WaitingForSound && Phase is
        EvolutionPhase105.LevelUp or EvolutionPhase105.Congratulations or EvolutionPhase105.Stopped or EvolutionPhase105.LearnIntro or
        EvolutionPhase105.LearnLimit or EvolutionPhase105.CannotForget or
        EvolutionPhase105.ForgetCount or EvolutionPhase105.Forgot or EvolutionPhase105.And or
        EvolutionPhase105.Learned or EvolutionPhase105.NotLearned;
    private bool WaitingForSound => Phase is EvolutionPhase105.LevelUp or EvolutionPhase105.Congratulations or EvolutionPhase105.Learned
        && _audio.EffectPlaying;
    private string BeforeName => DisplayName(Before);
    private string LearnerName => DisplayName(After);
    private static string DisplayName(PartyPokemon member) => member.Nickname ?? SpeciesCatalog.Get(member.Pokemon.Species).Name;
    private string MoveName => _learningName;
    public SourceEvolutionPresentation105.Frame? Graphics => AnimationTick < 0 ? null
        : SourceEvolutionPresentation105.At(AnimationTick, SourceEvolutionPresentation105.CreateSpray(
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_sprayDraws)), _canceledAt);

    public CampaignMenuView001? MoveSummary => Phase == EvolutionPhase105.Summary
        ? new("Summary", "", [], 0, [], "", 0)
        {
            Summary = CampaignPokemonSummary005.Create(_state.Party.Slots[Slot]!,
                SummaryPage, SelectedMove, null, _state.PlayerIdentity, _playerName, _avatar)
                with { LearningMove = CampaignPokemonSummary005.MoveView005(PendingMove!.Value) }
        } : null;

    public void Tick(EvolutionAudioFeedback105 audio, bool cancelHeld = false, bool otherKeyHeld = false)
    {
        _audio = audio;
        if (Complete || audio.AppliedSequence < (_cues.LastOrDefault()?.Sequence ?? 0)) return;
        _phaseTick++;
        _text.Tick(_options);
        switch (Phase)
        {
            case EvolutionPhase105.FadeIn:
                if (_phaseTick >= SourceEvolutionPresentation105.FadeEndAge(0))
                    Message(EvolutionPhase105.IntroText, $"What?\n{BeforeName} is evolving!");
                break;
            case EvolutionPhase105.IntroText:
                if (_text.Complete)
                {
                    Change(EvolutionPhase105.BeforeAnimation);
                    Cry(BeforeArt, Before.Pokemon.Species);
                }
                break;
            case EvolutionPhase105.BeforeAnimation:
                if (_phaseTick >= AnimationDuration(BeforeArt))
                {
                    Change(EvolutionPhase105.IntroSound);
                    Cue("SE", "MUS_EVOLUTION_INTRO");
                }
                break;
            case EvolutionPhase105.IntroSound:
                if (!audio.EffectPlaying)
                {
                    Change(EvolutionPhase105.BackdropFade);
                    Cue("BGM", "MUS_EVOLUTION");
                }
                break;
            case EvolutionPhase105.BackdropFade:
                if (_phaseTick >= SourceEvolutionPresentation105.FadeEndAge(4))
                {
                    Change(EvolutionPhase105.Transformation);
                    AnimationTick = 0;
                    Cue("SE", "SE_M_MEGA_KICK");
                }
                break;
            case EvolutionPhase105.Transformation:
                AdvanceTransformation(cancelHeld, otherKeyHeld);
                break;
            case EvolutionPhase105.AfterAnimation:
                if (_canceled)
                {
                    if (_phaseTick >= AnimationDuration(BeforeArt))
                        Message(EvolutionPhase105.Stopped, $"Huh? {BeforeName}\nstopped evolving!");
                }
                else if (!audio.CryPlaying)
                {
                    _batch!.Commit();
                    Message(EvolutionPhase105.Congratulations,
                        $"Congratulations! Your {BeforeName}\nevolved into {SpeciesCatalog.Get(After.Pokemon.Species).Name}!");
                    Cue("SE", "MUS_EVOLVED");
                }
                break;
            case EvolutionPhase105.LearnDelay:
                if (!audio.EffectPlaying && ++_learnDelayTicks >= 64) NextMove();
                break;
            case EvolutionPhase105.LearnQuestion:
                if (_text.Complete) { Yes = true; Change(EvolutionPhase105.YesNo); }
                break;
            case EvolutionPhase105.FadeOut:
                if (_phaseTick >= SourceEvolutionPresentation105.FadeEndAge(0))
                {
                    _batch?.Finish(_canceled);
                    Change(EvolutionPhase105.Completed);
                    Cue("RESTORE", "");
                }
                break;
        }
    }

    private void AdvanceTransformation(bool cancelHeld, bool otherKeyHeld)
    {
        int next = AnimationTick + 1;
        if (!_canceled && SourceEvolutionPresentation105.CanCancel(next, cancelHeld, otherKeyHeld))
        {
            _canceled = true;
            _canceledAt = next;
        }
        if (!_canceled && next == SourceEvolutionPresentation105.RestoreTick && !_audio.EffectPlaying)
            return;
        AnimationTick = next;
        if (_canceled)
        {
            if (next == SourceEvolutionPresentation105.CancellationAt(_canceledAt!.Value).FadeStartsAt)
                Cue("STOP", "");
            if (next == SourceEvolutionPresentation105.CancellationAt(_canceledAt.Value).CryStartsAt)
            {
                Change(EvolutionPhase105.AfterAnimation);
                Cry(BeforeArt, Before.Pokemon.Species);
            }
            return;
        }
        int count = SourceEvolutionPresentation105.SprayDrawCountAt(next - SourceEvolutionPresentation105.SprayStart);
        for (int draw = 0; draw < count; draw++) _sprayDraws.Add(_state.Random.Next16());
        string? cue = next switch
        {
            SourceEvolutionPresentation105.ArcStart => "SE_M_BUBBLE_BEAM2",
            SourceEvolutionPresentation105.CircleStart => "SE_SHINY",
            SourceEvolutionPresentation105.SprayStart => "SE_M_PETAL_DANCE",
            SourceEvolutionPresentation105.ExpSoundTick => "SE_EXP",
            _ => null
        };
        if (cue is not null) Cue("SE", cue);
        if (next == SourceEvolutionPresentation105.RestoreTick) Cue("STOP", "");
        if (next == SourceEvolutionPresentation105.PostCryTick)
        {
            Change(EvolutionPhase105.AfterAnimation);
            Cry(AfterArt, After.Pokemon.Species);
        }
    }

    public bool Handle(CampaignMenuCommand001 command)
    {
        if (Complete) return false;
        if (Phase == EvolutionPhase105.YesNo)
        {
            if (command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
            {
                Yes = command == CampaignMenuCommand001.Up;
                Cue("SE", "SE_SELECT");
            }
            else if (command is CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)
            {
                Cue("SE", "SE_SELECT");
                if (command == CampaignMenuCommand001.Cancel || !Yes) Decline();
                else Change(EvolutionPhase105.Summary);
            }
            return true;
        }
        if (Phase == EvolutionPhase105.Summary)
        {
            if (command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
                SelectedMove = (SelectedMove + (command == CampaignMenuCommand001.Up ? 4 : 1)) % 5;
            else if (command is CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)
                SummaryPage = SummaryPage == 2 ? 3 : 2;
            else if (command == CampaignMenuCommand001.Cancel) Decline();
            else if (command == CampaignMenuCommand001.Confirm)
            {
                if (SelectedMove == 4) Decline();
                else if (!SourceMoveLearningRules005.CanForget((MoveId)_state.Party.Slots[Slot]!.Moves[SelectedMove].MoveId))
                    Message(EvolutionPhase105.CannotForget, "HM moves can't be\nforgotten now.");
                else
                {
                    _forgotten = MoveCatalog.Get((MoveId)_state.Party.Slots[Slot]!.Moves[SelectedMove].MoveId).Name;
                    ResolveMove(SelectedMove);
                    Message(EvolutionPhase105.ForgetCount,
                        "One…{PAUSE 10}two…{PAUSE 10}and…{PAUSE 10}{PAUSE 20}{PLAY_SE SE_BALL_BOUNCE_1}ta-da!");
                }
            }
            return true;
        }
        if (command is not (CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)) return false;
        if (!_text.Complete)
        {
            _text.RevealToNextPause();
            return true;
        }
        if (!WaitingForConfirmation) return false;
        Cue("SE", "SE_SELECT");
        switch (Phase)
        {
            case EvolutionPhase105.LevelUp:
            case EvolutionPhase105.Congratulations: NextMove(); break;
            case EvolutionPhase105.Stopped: Change(EvolutionPhase105.FadeOut); break;
            case EvolutionPhase105.LearnIntro:
                Message(EvolutionPhase105.LearnLimit, $"However, {LearnerName} already knows four moves.");
                break;
            case EvolutionPhase105.LearnLimit:
                Message(EvolutionPhase105.LearnQuestion,
                    $"Should another move be forgotten and replaced with {MoveName}?");
                break;
            case EvolutionPhase105.CannotForget: Change(EvolutionPhase105.Summary); break;
            case EvolutionPhase105.ForgetCount:
                Message(EvolutionPhase105.Forgot, $"{LearnerName} forgot {_forgotten}…");
                break;
            case EvolutionPhase105.Forgot: Message(EvolutionPhase105.And, "And…"); break;
            case EvolutionPhase105.And: Learned(); break;
            case EvolutionPhase105.Learned: _learnDelayTicks = 0; Change(EvolutionPhase105.LearnDelay); break;
            case EvolutionPhase105.NotLearned: NextMove(); break;
        }
        return true;
    }

    private void NextMove()
    {
        if ((_batch?.BeginNextMove() ?? _levelUpLearning?.PendingMove) is not { } move)
        { Change(EvolutionPhase105.FadeOut); return; }
        _learningName = MoveCatalog.Get(move).Name;
        SelectedMove = 0;
        SummaryPage = 2;
        if (_state.Party.Slots[Slot]!.Moves.Count == 4)
            Message(EvolutionPhase105.LearnIntro, $"{LearnerName} wants to learn the move {MoveName}.");
        else
        {
            string learned = MoveName;
            ResolveMove();
            Learned(learned);
        }
    }

    private void Learned(string? move = null)
    {
        Message(EvolutionPhase105.Learned, $"{LearnerName} learned {move ?? MoveName}!");
        Cue("RESTORE", "");
        Cue("SE", "MUS_LEVEL_UP");
    }
    private void Decline()
    {
        string move = MoveName;
        ResolveMove(decline: true);
        Message(EvolutionPhase105.NotLearned, $"{LearnerName} did not learn {move}.");
    }
    private void Message(EvolutionPhase105 phase, string text)
    {
        Change(phase);
        _text.Load(text, sound => Cue("SE", sound));
    }

    private void ResolveMove(int? slot = null, bool decline = false)
    {
        if (_batch is not null) _batch.ResolveMove(slot, decline);
        else _levelUpLearning!.Resolve(slot, decline);
    }
    private void Change(EvolutionPhase105 phase) { Phase = phase; _phaseTick = 0; }
    private void Cue(string kind, string identity, SpeciesId? species = null) => _cues.Add(new(_cues.Count + 1, kind, identity, species));

    public static int AnimationDuration(EvolutionSpeciesArt105? art) =>
        (art?.FrontAnimFrames.Sum(frame => frame.Duration) ?? 0) + 2;

    private void Cry(EvolutionSpeciesArt105? art, SpeciesId species)
    {
        string? resource = art?.CryResource ?? SourceCryBoundary001.Resource(species);
        if (resource is not null) Cue("CRY", resource, species);
    }

    private static EvolutionSpeciesArt105? ResolveArt(SpeciesId species)
    {
        if (SourceEvolutionResources105.Art(species) is { } art) return art;
        var front = SourceBattleAppearance002.Original.FirstOrDefault(row =>
            row.Species == (ushort)species && !row.Player && !row.Female);
        if (front is null) return null;
        // Reuse the integrated battle frame track whenever it is complete.
        var (family, _) = SourceKnockoutReaction002.FamiliesFor(species);
        var track = SourceFrontFrameTrack002.For(species, family);
        if (track is null) return null;
        return new((ushort)species, family, track.Steps, front.NormalResource, track.NormalSecondResource,
            front.ShinyResource, track.ShinySecondResource, SourceCryBoundary001.Resource(species));
    }
}
