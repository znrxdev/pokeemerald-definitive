using Emerald.Core;

namespace Emerald.Application;

public sealed partial class CampaignMenuSession
{
    private int? _summarySelectedMove;
    private int? _summarySwapFrom;
    public PokemonNicknameEditor? NicknameEditor { get; private set; }

    public bool SubmitSummaryNickname(long revision)
    {
        if (_page != "SummaryRename" || revision != _revision || NicknameEditor is not { Complete:true } editor) return false;
        if (editor.Result is { } name) state.Party.UpdateSlot(_partySlot, mon => mon.WithNickname(name));
        NicknameEditor = null;
        Set("Summary");
        return true;
    }

    private CampaignPokemonSummary SummaryView() => CampaignPokemonSummary.Create(
        state.Party.Slots[_partySlot]!, _summaryPage, _summarySelectedMove, _summarySwapFrom,
        state.PlayerIdentity, playerName?.Invoke(), CurrentAvatar) with
        { LearningMove = _page == "SummaryRelearnPick" && _reminder?.PendingMove is {} pending ? CampaignPokemonSummary.MoveView(pending) : null };

    private bool HandleSummary(CampaignMenuCommand command)
    {
        if (_page == "SummaryRename" && NicknameEditor is { } editor)
        {
            editor.Handle(command);
            if (editor.Complete) SubmitSummaryNickname(_revision);
            else _revision++;
            return true;
        }
        if (_page != "Summary") return false;
        if (command == CampaignMenuCommand.Start && _summaryPage >= 2 && _summarySelectedMove is null)
        {
            StartRelearner();
            return true;
        }
        var member = state.Party.Slots[_partySlot]!;
        if (_summarySelectedMove is { } selected)
        {
            int index = selected;
            if (command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
            {
                int[] positions = _summarySwapFrom is null
                    ? Enumerable.Range(0, member.Moves.Count).Append(4).ToArray()
                    : Enumerable.Range(0, member.Moves.Count).ToArray();
                int position = Array.IndexOf(positions, selected);
                index = positions[(position + (command == CampaignMenuCommand.Up ? positions.Length - 1 : 1)) % positions.Length];
            }
            else if (command == CampaignMenuCommand.Cancel)
            {
                if (_summarySwapFrom is { } from)
                {
                    index = from;
                    _summarySwapFrom = null;
                }
                else _summarySelectedMove = null;
            }
            else if (command == CampaignMenuCommand.Confirm)
            {
                if (_summarySwapFrom is { } from)
                {
                    var moves = member.Moves.ToArray();
                    (moves[from], moves[selected]) = (moves[selected], moves[from]);
                    state.Party.UpdateSlot(_partySlot, mon => mon with { Moves = Array.AsReadOnly(moves) });
                    _summarySwapFrom = null;
                    index = from;
                }
                else if (selected == 4) _summarySelectedMove = null;
                else if (member.Moves.Count > 1) _summarySwapFrom = selected;
            }
            if (_summarySelectedMove is not null) _summarySelectedMove = index;
        }
        else if (command is CampaignMenuCommand.Left or CampaignMenuCommand.Right)
            _summaryPage = Math.Clamp(_summaryPage + (command == CampaignMenuCommand.Left ? -1 : 1), 0, 3);
        else if (command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
        {
            int index = Array.IndexOf(Slots, _partySlot) + (command == CampaignMenuCommand.Up ? -1 : 1);
            if (index >= 0 && index < Slots.Length) _partySlot = Slots[index];
        }
        else if (command == CampaignMenuCommand.Cancel) ReturnToPartySlot(_partySlot);
        else if (command == CampaignMenuCommand.Confirm && _summaryPage >= 2 && member.Moves.Count > 0)
            _summarySelectedMove = 0;
        else if (command == CampaignMenuCommand.Confirm && _summaryPage == 0)
        {
            if (SummaryView().CanRename)
            {
                NicknameEditor = new();
                Set("SummaryRename");
            }
            else ReturnToPartySlot(_partySlot);
        }
        _revision++;
        return true;
    }
}
