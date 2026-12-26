using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

/// <summary>Owns the Day Care interaction while the event holds field input.</summary>
internal sealed class DayCareEvent(ApplicationGameState game) : IEventDayCare
{
    private enum Page { Services, Deposit, Withdraw, ConfirmWithdrawal, Receipt }
    private string? _execution;
    private Page _page;
    private EventChoiceMenu? _menu;
    private int _withdrawalSlot;

    public EventChoiceMenu? Continue(string execution, int? selection)
    {
        if (_execution is null)
        {
            _execution = execution;
            return Services();
        }
        if (_execution != execution || _menu is null)
            throw new InvalidOperationException("Another event owns the Day Care interaction.");
        if (selection is not int index)
            return _menu;
        if (index < 0 || index > _menu.Options.Length)
            throw new InvalidOperationException("The Day Care choice is stale.");
        int target = index == _menu.Options.Length ? -1 : _menu.Options[index].Target;

        return _page switch
        {
            Page.Services => target switch
            {
                0 => DepositChoices(),
                1 => WithdrawalChoices(),
                _ => Leave(execution)
            },
            Page.Deposit => target < 0 ? Services() : Receipt(game.DayCare.Deposit(target), "Pokémon left for training."),
            Page.Withdraw => target < 0 ? Services() : ConfirmWithdrawal(target),
            Page.ConfirmWithdrawal => target < 0 ? WithdrawalChoices() :
                Receipt(game.DayCare.Withdraw(_withdrawalSlot), "Your Pokémon returned to the party."),
            Page.Receipt => target < 0 ? Leave(execution) : Services(),
            _ => throw new InvalidOperationException("Unknown Day Care page.")
        };
    }

    public void Cancel(string execution)
    {
        if (_execution != execution) return;
        _execution = null;
        _menu = null;
    }

    private EventChoiceMenu? Leave(string execution)
    {
        Cancel(execution);
        return null;
    }

    private EventChoiceMenu Services()
    {
        string relationship = game.DayCare.Compatibility switch
        {
            BreedingCompatibility.High => "They get along very well.",
            BreedingCompatibility.Medium => "They seem to get along.",
            BreedingCompatibility.Low => "They don't get along well.",
            BreedingCompatibility.Incompatible => "They prefer to play apart.",
            BreedingCompatibility.Unknown => "Compatibility unknown.",
            _ => "We train Pokémon as you walk."
        };
        return Show(Page.Services, relationship + "\nEgg services unavailable.",
            [new("Leave a Pokémon", 0), new("Take a Pokémon back", 1), new("Exit", -1)]);
    }

    private EventChoiceMenu DepositChoices()
    {
        var party = game.Party.Slots.Select((member, slot) => (member, slot))
            .Where(row => row.member is not null)
            .Select(row => new EventChoiceOption(MemberName(row.member!), row.slot)).ToArray();
        return party.Length == 0 ? Receipt(DayCareResult.NoPokemon, "") :
            Show(Page.Deposit, "Which Pokémon shall we train?", party);
    }

    private EventChoiceMenu WithdrawalChoices()
    {
        var residents = game.DayCare.Slots.Select((resident, slot) => (resident, slot))
            .Where(row => row.resident is not null)
            .Select(row => new EventChoiceOption(MemberName(row.resident!.Pokemon) + $"  +{row.resident.LevelsGained} Lv", row.slot))
            .Append(new("Back", -1)).ToArray();
        return residents.Length == 1 ? Receipt(DayCareResult.NoPokemon, "") :
            Show(Page.Withdraw, "Which Pokémon would you like back?", residents);
    }

    private EventChoiceMenu ConfirmWithdrawal(int slot)
    {
        var resident = game.DayCare.Slots[slot] ?? throw new InvalidOperationException("The Day Care slot is empty.");
        _withdrawalSlot = slot;
        string prompt = resident.BlockedMove is null ? $"Take {MemberName(resident.Pokemon)} back for {resident.Cost}?" :
            $"Training paused before an unavailable move. Pay {resident.Cost}?";
        return Show(Page.ConfirmWithdrawal, prompt, [new("Pay and take back", 0), new("Back", -1)]);
    }

    private EventChoiceMenu Receipt(DayCareResult result, string success) => Show(Page.Receipt, result switch
    {
        DayCareResult.Success => success,
        DayCareResult.NoPokemon => "There is no Pokémon to select.",
        DayCareResult.DayCareFull => "Both training spaces are occupied.",
        DayCareResult.LastUsablePokemon => "Keep one usable Pokémon in your party.",
        DayCareResult.PartyFull => "Make space in your party first.",
        DayCareResult.NotEnoughMoney => "You don't have enough money.",
        DayCareResult.UnsupportedPokemon => "We can't train that Pokémon here.",
        _ => throw new ArgumentOutOfRangeException(nameof(result))
    }, [new("Continue", 0), new("Exit", -1)]);

    private EventChoiceMenu Show(Page page, string prompt, EventChoiceOption[] choices)
    {
        _page = page;
        return _menu = new(choices, choices.Length) { Prompt = prompt };
    }

    private static string MemberName(PartyPokemon member) => member.Nickname ?? SpeciesCatalog.Get(member.Pokemon.Species).Name;
}
