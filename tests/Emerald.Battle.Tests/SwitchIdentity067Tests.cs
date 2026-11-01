using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class SwitchIdentity067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move,byte pp,byte max)=>PartyPokemon.Create(id,new(SpeciesId.Mudkip,30,ExperienceTables.MediumSlow(30),NatureId.Hardy,IndividualValues.Max,new(),0),[new((int)move,pp,max)]) with{Nickname="owner"+id};
    [Fact] public void SinglesSnapshotsPreserveTheLoadedIdentitiesAndPpCapacityAcrossSwitches()
    {
        var a=Mon(101,MoveId.Withdraw,13,50);var b=Mon(202,MoveId.WorkUp,7,35);var c=Mon(303,MoveId.Growl,5,48);
        var battle=new BattleState(a.Pokemon,b.Pokemon,[MoveId.Withdraw],[MoveId.WorkUp]);battle.SwitchPlayer(a);battle.SwitchOpponent(b);
        Assert.Equal((uint)101,battle.ParticipantSnapshots()[0].Member.Personality);Assert.Equal("owner202",battle.ParticipantSnapshots()[1].Member.Nickname);Assert.Equal(35,battle.ParticipantSnapshots()[1].Member.Moves[0].MaxPp);
        battle.SwitchPlayer(c);var changed=battle.ParticipantSnapshots()[0].Member;Assert.Equal((uint)303,changed.Personality);Assert.Equal("owner303",changed.Nickname);Assert.Equal(5,changed.Moves[0].CurrentPp);Assert.Equal(48,changed.Moves[0].MaxPp);
        battle.SwitchPlayer(a);Assert.Equal((uint)101,battle.ParticipantSnapshots()[0].Member.Personality);Assert.Equal(50,battle.ParticipantSnapshots()[0].Member.Moves[0].MaxPp);
    }
}
