using System.Text.Json;
namespace Emerald.Application;

public enum PlayerAvatar : byte { Brendan, May }
public enum FrontendPhase { Title, MainMenu, Options, Dialogue, Gender, NameEntry, NameConfirmation, ReadyForTruck, ContinueRequested, Opening, DeveloperScenarios }
public enum OptionsTab { Battle, Sound, Controls, Text }
public enum TextSpeed : byte { Slow, Mid, Fast, Instant }
public sealed record GameOptions(TextSpeed TextSpeed=TextSpeed.Mid,int WindowFrame=0,bool MonoSound=true,bool ShiftBattleStyle=true,bool BattleScenes=true,ButtonMode ButtonMode=ButtonMode.Normal, int MusicVolume=100, int SoundEffectsVolume=100)
{
    public int CharacterDelay => TextSpeed switch { TextSpeed.Slow=>8,TextSpeed.Mid=>4,_=>1 };
    public void Validate(){if(!Enum.IsDefined(TextSpeed)||!Enum.IsDefined(ButtonMode)||WindowFrame is <0 or >19 || MusicVolume is <0 or >100 || SoundEffectsVolume is <0 or >100)throw new InvalidDataException("Invalid original options value.");}
}
public sealed record FrontendContent(Dictionary<string,string> Texts,Dictionary<string,string> SourceHashes);
public sealed record PlayerProfile(string Name,PlayerAvatar Avatar);
public sealed record FrontendSnapshot(long Tick,FrontendPhase Phase,int MenuSelection,string? MessageId,int Page,int VisibleCharacters,int PauseRemaining,
    PlayerAvatar Avatar,string Name,bool ConfirmYes,GameOptions Options);

/// <summary>Fuente main_menu.c/birch_speech.inc; presentation and IO remain outside this clock/state owner.</summary>
public sealed class FrontendSession
{
    private readonly FrontendContent _content;
    private readonly Func<bool>? _readDeveloperAccess;
    private readonly string[] _speech=["gText_Birch_Welcome","gText_ThisIsAPokemon","gText_Birch_MainSpeech","gText_Birch_AndYouAre","gText_Birch_BoyOrGirl"];
    private readonly SourceTextPlayback _playback=new();
    private long _tick;private int _speechIndex=-1,_page,_selection;
    private FrontendPhase _phase=FrontendPhase.Title;private string? _message;private PlayerAvatar _avatar;private string _name="";private bool _yes=true;
    public GameOptions Options{get;private set;}
    public FrontendSnapshot Snapshot=>new(_tick,_phase,_selection,_message,_page,_playback.VisibleCharacters,_playback.PauseRemaining,_avatar,_name,_yes,Options);
    public bool CanContinue {get;}
    public bool DeveloperLauncher { get; }
    public bool DeveloperOptionsAvailable => _readDeveloperAccess?.Invoke() == true;
    private int PersonalMenuEntryCount => CanContinue ? 3 : 2;
    private int MainMenuEntryCount => (DeveloperLauncher ? 1 : PersonalMenuEntryCount) + (DeveloperOptionsAvailable ? 1 : 0);
    public StartupSequence Opening {get;}=new();
    public const int MusicVolumeOptionIndex = 6;
    public const int SoundEffectsVolumeOptionIndex = 7;
    public const int ControlsOptionIndex = 8;
    public const int EnterCodeOptionIndex = 9;
    public const int SaveOptionIndex = EnterCodeOptionIndex + 1;
    public const int ResetControlsOptionIndex = 11;
    public OptionsTab ActiveOptionTab { get; private set; } = OptionsTab.Text;
    public bool ControlResetPending { get; private set; }
    public static IReadOnlyList<int> RowsFor(OptionsTab tab) => tab switch
    {
        OptionsTab.Battle => [1, 2, SaveOptionIndex],
        OptionsTab.Sound => [3, MusicVolumeOptionIndex, SoundEffectsVolumeOptionIndex, SaveOptionIndex],
        OptionsTab.Controls => [4, ControlsOptionIndex, ResetControlsOptionIndex, EnterCodeOptionIndex, SaveOptionIndex],
        _ => [0, 5, SaveOptionIndex]
    };
    public void MoveOptionTab()
    {
        ActiveOptionTab = (OptionsTab)(((int)ActiveOptionTab + 1) % 4);
        OptionSelection = RowsFor(ActiveOptionTab)[0];
    }
    public void MoveOptionRow(int direction)
    {
        int[] rows = [.. RowsFor(ActiveOptionTab)];
        int row = Array.IndexOf(rows, OptionSelection);
        OptionSelection = rows[(Math.Max(row, 0) + direction % rows.Length + rows.Length) % rows.Length];
    }
    public void BeginControlReset() => ControlResetPending = true;
    public GameKeyBindings FinishControlReset(bool confirm, GameKeyBindings current)
    {
        if (!ControlResetPending)
            return current;
        ControlResetPending = false;
        if (!confirm)
            return current;
        Options = Options with { ButtonMode = ButtonMode.Normal };
        return new();
    }
    public bool EnterCodeSelected => OptionSelection == EnterCodeOptionIndex;
    public int OptionSelection {get;private set;}
    public void MoveOption(int direction)
    {
        int count = SaveOptionIndex + 1;
        OptionSelection = (OptionSelection + direction % count + count) % count;
    }
    public void ChangeOption(int direction)
    {
        if(direction is not(-1 or 1))throw new ArgumentOutOfRangeException(nameof(direction));
        Options=OptionSelection switch
        {
            0=>Options with{TextSpeed=(TextSpeed)(((int)Options.TextSpeed+direction+4)%4)},
            1=>Options with{BattleScenes=!Options.BattleScenes},2=>Options with{ShiftBattleStyle=!Options.ShiftBattleStyle},
            3=>Options with{MonoSound=!Options.MonoSound},4=>Options with{ButtonMode=(ButtonMode)(((int)Options.ButtonMode+direction+3)%3)},
            5=>Options with{WindowFrame=(Options.WindowFrame+direction+20)%20},
            MusicVolumeOptionIndex => Options with { MusicVolume = Math.Clamp(Options.MusicVolume + direction * 10, 0, 100) },
            SoundEffectsVolumeOptionIndex => Options with { SoundEffectsVolume = Math.Clamp(Options.SoundEffectsVolume + direction * 10, 0, 100) },
            _=>Options
        };Options.Validate();
    }
    public string CurrentPage=>_message is null?"":_playback.Text;
    public string VisibleText=>CurrentPage[..Math.Min(_playback.VisibleCharacters,CurrentPage.Length)];
    public PlayerProfile Profile=>_phase==FrontendPhase.ReadyForTruck?new(_name,_avatar):throw new InvalidOperationException("New-game introduction not confirmed.");
    public FrontendSession(FrontendContent content,GameOptions? options=null,bool canContinue=false,bool playOpening=false,
        bool developerLauncher=false,Func<bool>? readDeveloperAccess=null)
    {
        _content=content;_readDeveloperAccess=readDeveloperAccess;DeveloperLauncher=developerLauncher;CanContinue=canContinue&&!developerLauncher;Options=options??new();Options.Validate();
        if(developerLauncher)_phase=FrontendPhase.MainMenu;
        else if(playOpening)_phase=FrontendPhase.Opening;
        foreach(string id in _speech.Concat(["gText_Birch_WhatsYourName","gText_Birch_SoItsPlayer","gText_Birch_YourePlayer","gText_Birch_AreYouReady"]))
            if(!content.Texts.ContainsKey(id))throw new InvalidDataException("Original intro text unavailable: "+id);
    }
    // A field caller borrows the same editor and rules; it does not enter or
    // restart the introduction, create identity, or construct a campaign owner.
    public static FrontendSession ForFieldOptions(FrontendContent content,GameOptions options)
        =>new(content,options){_phase=FrontendPhase.Options};

    public bool OpenDeveloperScenarios()
    {
        if (!DeveloperOptionsAvailable) return false;
        _phase = FrontendPhase.DeveloperScenarios;
        return true;
    }
    public void ReplayOpeningFromTitle()
    {
        if (_phase != FrontendPhase.Title)
            throw new InvalidOperationException("Only the title can replay the opening.");
        Opening.Reset();
        _phase = FrontendPhase.Opening;
    }
    private string[] Pages(string id)=>_content.Texts[id].Replace("{PLAYER}",_name,StringComparison.Ordinal).Replace("{KUN}","",StringComparison.Ordinal)
        .Replace("\\l","\\n",StringComparison.Ordinal).Replace("\\n","\n",StringComparison.Ordinal).TrimEnd('$').Split("\\p",StringSplitOptions.RemoveEmptyEntries);
    private void LoadPage()=>_playback.Load(Pages(_message!)[_page]);
    private void Message(string id){_message=id;_page=0;LoadPage();_phase=FrontendPhase.Dialogue;}
    public void Tick()
    {
        _tick++;if(_phase==FrontendPhase.Opening){Opening.Tick();if(Opening.Scene==StartupScene.Complete)_phase=FrontendPhase.Title;return;}if(_phase!=FrontendPhase.Dialogue)return;
        _playback.Tick(Options);
    }
    public void Navigate(int direction)
    {
        if(direction is not (-1 or 1))throw new ArgumentOutOfRangeException(nameof(direction));
        if(_phase==FrontendPhase.MainMenu)_selection=(_selection+direction+MainMenuEntryCount)%MainMenuEntryCount;
        else if(_phase==FrontendPhase.Gender)_avatar=_avatar==PlayerAvatar.Brendan?PlayerAvatar.May:PlayerAvatar.Brendan;
        else if(_phase==FrontendPhase.NameConfirmation)_yes=!_yes;
        else if(_phase==FrontendPhase.Options)Options=Options with{TextSpeed=(TextSpeed)(((int)Options.TextSpeed+direction+4)%4)};
    }
    public void Cancel()
    {
        if(_phase==FrontendPhase.Options)_phase=FrontendPhase.MainMenu;
        else if(_phase==FrontendPhase.DeveloperScenarios)_phase=FrontendPhase.MainMenu;
        else if(_phase==FrontendPhase.MainMenu&&!DeveloperLauncher)_phase=FrontendPhase.Title;
        else if(_phase==FrontendPhase.NameConfirmation)RejectName();
    }
    private void RejectName()
    {
        _speechIndex=4;
        _name="";
        _message=null;
        _phase=FrontendPhase.Gender;
    }
    public bool SubmitName(string name)
    {
        if(_phase!=FrontendPhase.NameEntry)throw new InvalidOperationException("Name input outside source naming phase.");
        name=name.Trim();
        if(name.Length is <1 or >7 || name.Any(c=>!char.IsLetterOrDigit(c)))return false;
        _name=name;_yes=true;Message("gText_Birch_SoItsPlayer");return true;
    }
    public void Confirm()
    {
        switch(_phase)
        {
            case FrontendPhase.Opening:Opening.Skip();_phase=FrontendPhase.Title;return;
            case FrontendPhase.Title:_phase=FrontendPhase.MainMenu;return;
            case FrontendPhase.MainMenu:
                if(DeveloperLauncher)
                {
                    if(_selection!=0||!OpenDeveloperScenarios())_phase=FrontendPhase.Options;
                    return;
                }
                if(_selection>=PersonalMenuEntryCount)
                {
                    if(!OpenDeveloperScenarios()){_selection=PersonalMenuEntryCount-1;_phase=FrontendPhase.Options;}
                    return;
                }
                if(CanContinue&&_selection==0){_phase=FrontendPhase.ContinueRequested;return;}
                if(_selection==(CanContinue?2:1)){_phase=FrontendPhase.Options;return;}
                _name="";_avatar=PlayerAvatar.Brendan;_speechIndex=0;Message(_speech[0]);return;
            case FrontendPhase.Options:_phase=FrontendPhase.MainMenu;return;
            case FrontendPhase.Gender:Message("gText_Birch_WhatsYourName");return;
            case FrontendPhase.NameConfirmation:
                if(!_yes){RejectName();return;}
                Message("gText_Birch_YourePlayer");return;
            case FrontendPhase.Dialogue:
                if(!_playback.Complete){_playback.RevealToNextPause();return;}
                if(_page+1<Pages(_message!).Length){_page++;LoadPage();return;}
                if(_message=="gText_Birch_WhatsYourName"){_phase=FrontendPhase.NameEntry;_message=null;return;}
                if(_message=="gText_Birch_SoItsPlayer"){_phase=FrontendPhase.NameConfirmation;return;}
                if(_message=="gText_Birch_YourePlayer"){Message("gText_Birch_AreYouReady");return;}
                if(_message=="gText_Birch_AreYouReady"){_phase=FrontendPhase.ReadyForTruck;return;}
                if(++_speechIndex<_speech.Length)Message(_speech[_speechIndex]);else{_phase=FrontendPhase.Gender;_message=null;}
                return;
        }
    }
}
