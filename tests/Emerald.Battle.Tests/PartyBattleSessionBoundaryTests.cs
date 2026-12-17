using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class PartyBattleSessionBoundaryTests
{
    [Theory]
    [InlineData(BattleStatus.Captured, PartyBattlePhase.Captured)]
    [InlineData(BattleStatus.Interrupted, PartyBattlePhase.Interrupted)]
    [InlineData(BattleStatus.OpponentFled, PartyBattlePhase.OpponentFled)]
    [InlineData(BattleStatus.Ran, PartyBattlePhase.Escaped)]
    public void TerminalActionsCommitPpAndRejectAnotherTurn(BattleStatus status, PartyBattlePhase phase)
    {
        var pokemon = new PersistentPokemon(SpeciesId.Mudkip, 5, ExperienceTables.MediumSlow(5), NatureId.Hardy,
            IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 1);
        var member = PartyPokemon.Create(42, pokemon, [new MoveState((int)MoveId.Tackle, 8, MoveCatalog.Get(MoveId.Tackle).Pp)]);
        var party = new PartyState([member]);
        party.SelectActive(0);
        var session = new PartyBattleSession(party, pokemon, [MoveId.Tackle]);
        session.Battle.PlayerPp[MoveId.Tackle] = 7;

        switch (status)
        {
            case BattleStatus.Captured: session.Capture(); break;
            case BattleStatus.Interrupted: session.Interrupt(); break;
            case BattleStatus.OpponentFled: session.OpponentFlee(); break;
            case BattleStatus.Ran: session.Escape(); break;
        }

        Assert.Equal(status, session.Battle.Status);
        Assert.Equal(phase, session.Phase);
        Assert.Equal((byte)7, party.Active!.Moves.Single().CurrentPp);
        var random = new Sfc32Random(0x1234u);
        var before = random.Capture();
        Assert.Throws<InvalidOperationException>(() => session.ResolveTurn(MoveId.Tackle, ref random));
        Assert.Equal(before, random.Capture());
        Assert.Equal(phase, session.Phase);
        Assert.Equal((byte)7, party.Active!.Moves.Single().CurrentPp);
    }
}
