using Emerald.Core;

namespace Emerald.Application;

public sealed partial class CampaignMenuSession001
{
    private int? _summarySelectedMove005;
    private int? _summarySwapFrom005;
    public PokemonNicknameEditor005? NicknameEditor005 { get; private set; }

    public bool SubmitSummaryNickname005(long revision)
    {
        if (_page != "SummaryRename" || revision != _revision || NicknameEditor005 is not { Complete:true } editor) return false;
        if (editor.Result is { } name) state.Party.UpdateSlot(_partySlot, mon => mon.WithNickname(name));
        NicknameEditor005 = null;
        Set("Summary");
        return true;
    }

    private CampaignPokemonSummary005 SummaryView005() => CampaignPokemonSummary005.Create(
        state.Party.Slots[_partySlot]!, _summaryPage, _summarySelectedMove005, _summarySwapFrom005,
        state.PlayerIdentity, playerName?.Invoke(), CurrentAvatar005) with
        { LearningMove = _page == "SummaryRelearnPick" && _reminder005?.PendingMove is {} pending ? CampaignPokemonSummary005.MoveView005(pending) : null };

    private bool HandleSummary005(CampaignMenuCommand001 command)
    {
        if (_page == "SummaryRename" && NicknameEditor005 is { } editor)
        {
            editor.Handle(command);
            if (editor.Complete) SubmitSummaryNickname005(_revision);
            else _revision++;
            return true;
        }
        if (_page != "Summary") return false;
        if (command == CampaignMenuCommand001.Start && _summaryPage >= 2 && _summarySelectedMove005 is null)
        {
            StartRelearner005();
            return true;
        }
        var member = state.Party.Slots[_partySlot]!;
        if (_summarySelectedMove005 is { } selected)
        {
            int index = selected;
            if (command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
            {
                int[] positions = _summarySwapFrom005 is null
                    ? Enumerable.Range(0, member.Moves.Count).Append(4).ToArray()
                    : Enumerable.Range(0, member.Moves.Count).ToArray();
                int position = Array.IndexOf(positions, selected);
                index = positions[(position + (command == CampaignMenuCommand001.Up ? positions.Length - 1 : 1)) % positions.Length];
            }
            else if (command == CampaignMenuCommand001.Cancel)
            {
                if (_summarySwapFrom005 is { } from)
                {
                    index = from;
                    _summarySwapFrom005 = null;
                }
                else _summarySelectedMove005 = null;
            }
            else if (command == CampaignMenuCommand001.Confirm)
            {
                if (_summarySwapFrom005 is { } from)
                {
                    var moves = member.Moves.ToArray();
                    (moves[from], moves[selected]) = (moves[selected], moves[from]);
                    state.Party.UpdateSlot(_partySlot, mon => mon with { Moves = Array.AsReadOnly(moves) });
                    _summarySwapFrom005 = null;
                    index = from;
                }
                else if (selected == 4) _summarySelectedMove005 = null;
                else if (member.Moves.Count > 1) _summarySwapFrom005 = selected;
            }
            if (_summarySelectedMove005 is not null) _summarySelectedMove005 = index;
        }
        else if (command is CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)
            _summaryPage = Math.Clamp(_summaryPage + (command == CampaignMenuCommand001.Left ? -1 : 1), 0, 3);
        else if (command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
        {
            int index = Array.IndexOf(Slots, _partySlot) + (command == CampaignMenuCommand001.Up ? -1 : 1);
            if (index >= 0 && index < Slots.Length) _partySlot = Slots[index];
        }
        else if (command == CampaignMenuCommand001.Cancel) ReturnToPartySlot(_partySlot);
        else if (command == CampaignMenuCommand001.Confirm && _summaryPage >= 2 && member.Moves.Count > 0)
            _summarySelectedMove005 = 0;
        else if (command == CampaignMenuCommand001.Confirm && _summaryPage == 0)
        {
            if (SummaryView005().CanRename)
            {
                NicknameEditor005 = new();
                Set("SummaryRename");
            }
            else ReturnToPartySlot(_partySlot);
        }
        _revision++;
        return true;
    }
}
