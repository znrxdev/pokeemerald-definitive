using Emerald.World;

namespace Emerald.Application;

public sealed partial class CampaignMenuSession
{
    private const string PokenavEntry = "POKéNAV";
    private const string MatchCallEnabled = "FLAG_HAS_MATCH_CALL";
    private const string StoneRegistered = "FLAG_ENABLE_MR_STONE_POKENAV";
    private const string CoastPackage = "legacy-route104:";
    private const string TutorialPage = "PokenavTutorial";
    private const string CallPage = "MatchCallMessage";

    private sealed record MatchContact(string Name, string Location, params string[] Pages);
    private int _contactIndex;
    private int _callPageIndex;
    private MatchContact? _callingContact;

    internal IReadOnlyList<WorldAuthoredTrainer> MatchCallTrainers { get; set; } = [];
    internal Action<string>? SetPokenavFlag { get; init; }
    internal Func<string?>? PokenavRegion { get; init; }
    internal FieldRegionMapSession? PokenavMap { get; private set; }

    private bool PokenavAvailable => Flag("FLAG_SYS_POKENAV_GET") || Flag("FLAG_RECEIVED_POKENAV");
    private bool Flag(string flag) => hasFlag?.Invoke(flag) == true;
    private bool CoastFlag(string flag) => Flag(NativeWorldAdapter.FlagKey(CoastPackage + flag));

    private MatchContact[] PokenavContacts()
    {
        bool letterDelivered = Flag("FLAG_DELIVERED_STEVEN_LETTER") || CoastFlag("delivered-steven-letter");
        var contacts = new List<MatchContact>
        {
            new("MR. STONE", "Rustboro City", Flag("FLAG_RECEIVED_EXP_SHARE")
                ? "EXP. SHARE can help another Pokémon on your team grow."
                : letterDelivered
                    ? "Thank you for delivering the letter. Come see me at Devon when you're in town."
                    : "Your first Match Call reached Devon. Take my letter to Steven in Granite Cave.")
        };
        if (EventOwned) return contacts.ToArray();
        if (Flag("FLAG_ENABLE_NORMAN_MATCH_CALL") || CoastFlag("norman-call"))
            contacts.Add(new("DAD", "Petalburg City", Flag("FLAG_BADGE02_GET")
                ? "You earned your second Badge! Keep looking after your team."
                : "Take your time on the islands. How is your team getting along?"));
        if (Flag("FLAG_ENABLE_PROF_BIRCH_MATCH_CALL"))
            contacts.Add(new("PROF. BIRCH", "Littleroot Town", "Try a different habitat if you want to see Pokémon you haven't recorded yet."));
        if (Flag("FLAG_ENABLE_MOM_MATCH_CALL"))
            contacts.Add(new("MOM", "Littleroot Town", "You can always come home for a rest."));
        if (Flag("FLAG_REGISTERED_STEVEN_POKENAV") || CoastFlag("registered-steven-pokenav"))
            contacts.Add(new("STEVEN", "Location unknown", "Keep an eye on the rocks when you explore. Caves can hide more than you expect."));
        if (Flag("FLAG_ENABLE_RIVAL_MATCH_CALL"))
            contacts.Add(new(CurrentAvatar == PlayerAvatar.May ? "BRENDAN" : "MAY", "Traveling",
                Flag("FLAG_BADGE02_GET") ? "You beat the Dewford Gym? I'll keep training my team, too." :
                "I'm looking for Pokémon for my team. Tell me what you find on your travels!"));
        if (Flag("FLAG_ENABLE_ROXANNE_MATCH_CALL"))
            contacts.Add(new("ROXANNE", "Rustboro City", "Have you visited the Trainers' School? You'll find field advice there."));
        if (Flag("FLAG_ENABLE_BRAWLY_MATCH_CALL") || CoastFlag("registered-brawly-pokenav"))
            contacts.Add(new("BRAWLY", "Dewford Town", "Stay on your feet and keep training. It takes practice to find your rhythm."));
        AddTrainerContacts(contacts);
        foreach (var trainer in MatchCallTrainers)
        {
            if (trainer.Definition.MatchCall is { } call && Flag(trainer.DefeatFlag) &&
                (call.RegistrationFlag is null || Flag(call.RegistrationFlag)))
                contacts.Add(new(trainer.Definition.Name.ToUpperInvariant(), call.Location, call.Pages));
        }
        return contacts.ToArray();
    }

    private string[] PokenavEntries() => _page switch
    {
        "Pokenav" => ["HOENN MAP", "MATCH CALL", "CANCEL"],
        "PokenavStartTutorial" => [PokedexEntry, "POKéMON", "BAG", PokenavEntry,
            playerName?.Invoke() ?? "PLAYER", "SAVE", "OPTION", "EXIT"],
        "MatchCall" => PokenavContacts().Select(contact => contact.Name).Append("CANCEL").ToArray(),
        "MatchCallAction" => ["CALL", "CANCEL"],
        _ => []
    };

    private string PokenavTitle() => _page switch
    {
        "MatchCall" or TutorialPage => "MATCH CALL",
        "MatchCallAction" or CallPage => _callingContact?.Name ?? "MATCH CALL",
        _ => PokenavEntry
    };

    private string[] PokenavDetails() => _page switch
    {
        "Pokenav" when _selected == 0 => ["Browse the map of Hoenn."],
        "Pokenav" when _selected == 1 && !Flag(MatchCallEnabled) => ["Activation available at Devon."],
        "Pokenav" when _selected == 1 && !Flag(StoneRegistered) => ["Start by calling Mr. Stone."],
        "Pokenav" when _selected == 1 => ["Call the people you've registered."],
        "MatchCall" => PokenavContacts().ElementAtOrDefault(_selected) is { } contact ? [contact.Location] : [],
        "MatchCallAction" when _callingContact is { } contact => [contact.Location],
        TutorialPage => ["Select MR. STONE, then CALL.", "Try your first call with Devon."],
        CallPage when _callingContact is { } contact => [contact.Pages[_callPageIndex]],
        _ => []
    };

    private void SelectPokenav(string label)
    {
        switch (_page)
        {
            case "Pokenav" when label == "HOENN MAP":
                PokenavMap = new("pokenav", PokenavRegion?.Invoke(), CurrentAvatar,
                    Flag("FLAG_LANDMARK_BATTLE_FRONTIER"), Flag("FLAG_LANDMARK_SOUTHERN_ISLAND"),
                    allowUnknownOrigin: true);
                break;
            case "Pokenav":
                if (!Flag(MatchCallEnabled))
                    Notice("Devon hasn’t enabled Match Call.\nSpeak to the scientist in Rustboro.", "Pokenav");
                else
                    Set(Flag(StoneRegistered) ? "MatchCall" : TutorialPage);
                break;
            case "MatchCall":
                _contactIndex = _selected;
                _callingContact = PokenavContacts()[_selected];
                Set("MatchCallAction");
                break;
            case "MatchCallAction":
                if (_contactIndex == 0)
                {
                    SetPokenavFlag?.Invoke(MatchCallEnabled);
                    SetPokenavFlag?.Invoke(StoneRegistered);
                }
                SourceSounds?.Play("pokenav", "SE_SELECT");
                _callPageIndex = 0;
                Set(CallPage);
                break;
        }
    }

    private bool HandlePokenav(CampaignMenuCommand command)
    {
        if (PokenavMap is not null) return true;
        if (_page is not (TutorialPage or CallPage)) return false;
        if (command is not (CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)) return true;

        if (_page == TutorialPage)
        {
            if (command == CampaignMenuCommand.Confirm)
                Set("MatchCall");
            else if (!EventOwned)
            {
                Set("Pokenav");
                _selected = 1;
            }
        }
        else if (command == CampaignMenuCommand.Confirm && _callingContact is { } contact &&
            _callPageIndex + 1 < contact.Pages.Length)
        {
            _callPageIndex++;
            _revision++;
        }
        else if (EventOwned)
            Close();
        else
            ReturnToContacts();
        return true;
    }

    private void ReturnToContacts()
    {
        Set("MatchCall");
        _selected = Math.Min(_contactIndex, Entries.Length - 2);
        _callingContact = null;
    }

    private bool TickPokenavMap()
    {
        if (PokenavMap is not { } map) return false;
        map.Tick();
        if (map.Complete)
        {
            PokenavMap = null;
            _revision++;
        }
        return true;
    }
}
