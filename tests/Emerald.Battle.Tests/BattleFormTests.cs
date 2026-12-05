using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class BattleFormTests
{
    // A synthetic pairing of already playable species exercises the form phase.
    private static readonly BattleFormRule FastForm = new(SpeciesId.Treecko, ItemId.MysticWater, SpeciesId.Taillow);
    private static readonly BattleFormRule IntimidatingForm = new(SpeciesId.Manectric, ItemId.MysticWater, (SpeciesId)262);

    [Fact]
    public void FormChangesCurrentTurnSpeedAndTypingButLeavesThePartyIdentityIntact()
    {
        var baseMember = Member(1, SpeciesId.Treecko, 25, ItemId.MysticWater) with { Nickname = "Fixture" };
        var foe = Member(2, SpeciesId.Treecko, 27);
        var party = new PartyState([baseMember]);
        party.SelectActive(0);
        var session = new PartyBattleSession(party, foe.Pokemon, [MoveId.Harden]);
        var battle = session.Battle;
        var random = new Sfc32Random(34);
        Assert.True(battle.Player.CalculateStats().Speed < battle.Opponent.CalculateStats().Speed);
        Assert.Null(battle.TryActivateBattleForm(0, [FastForm]));
        battle.ResolveEntryEvents067(ref random);
        battle.PlayerAccuracyStages[AccuracyStat.Evasion] = 8;

        var form = Assert.IsType<BattleFormChange>(battle.TryActivateBattleForm(0, [FastForm]));

        Assert.Equal(1u, form.Personality);
        Assert.Equal(SpeciesId.Taillow, battle.Player.Species);
        Assert.Equal(new[] { PokemonType.Normal, PokemonType.Flying }, battle.PlayerTypes);
        Assert.Equal(baseMember.CurrentHp, battle.PlayerHp);
        Assert.Equal(baseMember.MaxHp, battle.Player.CalculateStats().Hp);
        Assert.Equal(8, battle.PlayerAccuracyStages[AccuracyStat.Evasion]);
        Assert.Equal(ItemId.MysticWater, battle.PlayerHeldItem);
        Assert.True(battle.Player.CalculateStats().Speed > battle.Opponent.CalculateStats().Speed);
        Assert.Equal(SpeciesId.Taillow, battle.ParticipantSnapshots()[0].FormSpecies);

        var turn = session.ResolveTurn(MoveId.Harden, ref random, MoveId.Harden);
        Assert.Equal(new[] { true, false }, turn.PlayerActionOrder003);
        Assert.Equal(baseMember.Pokemon, party.Slots[0]!.Pokemon);
        Assert.Equal(baseMember.Personality, party.Slots[0]!.Personality);
        Assert.Equal(baseMember.Nickname, party.Slots[0]!.Nickname);
        Assert.Equal(baseMember.Moves[0].CurrentPp - 1, party.Slots[0]!.Moves[0].CurrentPp);
        Assert.Equal(baseMember.Pokemon, battle.ParticipantSnapshots()[0].Member.Pokemon);
    }

    [Fact]
    public void SideBudgetAndFormFollowTheMemberThroughSwitches()
    {
        var party = new PartyState([
            Member(1, SpeciesId.Treecko, 25, ItemId.MysticWater), Member(2, SpeciesId.Treecko, 25, ItemId.MysticWater),
        ]);
        party.SelectActive(0);
        var foe = Member(3, SpeciesId.Mudkip, 25);
        var session = new PartyBattleSession(party, foe.Pokemon, [MoveId.Harden]);
        var battle = session.Battle;
        var random = new Sfc32Random(3);
        battle.ResolveEntryEvents067(ref random);
        Assert.NotNull(battle.TryActivateBattleForm(0, [FastForm]));
        Assert.Null(battle.TryActivateBattleForm(0, [FastForm]));

        session.SwitchActive(1, ref random);
        Assert.Equal(SpeciesId.Treecko, battle.Player.Species);
        Assert.Null(battle.TryActivateBattleForm(0, [FastForm]));
        session.SwitchActive(0, ref random);

        Assert.Equal(SpeciesId.Taillow, battle.Player.Species);
        Assert.All(party.Slots.Where(member => member is not null), member => Assert.Equal(SpeciesId.Treecko, member!.Pokemon.Species));
        var anotherBattle = new PartyBattleSession(party, foe.Pokemon, [MoveId.Harden]);
        Assert.Equal(SpeciesId.Treecko, anotherBattle.Battle.Player.Species);
        anotherBattle.Battle.ResolveEntryEvents067(ref random);
        Assert.NotNull(anotherBattle.Battle.TryActivateBattleForm(0, [FastForm]));
    }

    [Fact]
    public void MissingRequiredItemAndInvalidHpDoNotConsumeTheSideActivation()
    {
        var player = Member(1, SpeciesId.Treecko, 25, ItemId.MysticWater);
        var foe = Member(2, SpeciesId.Mudkip, 25);
        var battle = new BattleState(player.Pokemon, foe.Pokemon, [MoveId.Harden], [MoveId.Harden]);
        var random = new Sfc32Random(3);
        battle.ResolveEntryEvents067(ref random);
        Assert.Null(battle.TryActivateBattleForm(0, [FastForm]));
        battle.SwitchPlayer(player);
        battle.ResolveEntryEvents067(ref random);

        Assert.Throws<ArgumentException>(() => battle.TryActivateBattleForm(0, [FastForm with { FormSpecies = SpeciesId.Mudkip }]));
        Assert.Equal(SpeciesId.Treecko, battle.Player.Species);
        Assert.Equal(player.CurrentHp, battle.PlayerHp);
        Assert.NotNull(battle.TryActivateBattleForm(0, [FastForm]));
    }

    [Fact]
    public void NewIntimidateUsesTheExistingReactionAndItemPhaseInDoubles()
    {
        var battle = new BattleState([
            Member(1, SpeciesId.Manectric, 25, ItemId.MysticWater), Member(2, SpeciesId.Torchic, 25, ItemId.WhiteHerb),
            Member(3, SpeciesId.Treecko, 25, ItemId.MysticWater), Member(4, SpeciesId.Wingull, 25),
        ]);
        var random = new Sfc32Random(12);
        battle.ResolveEntryEvents067(ref random);

        var form = Assert.IsType<BattleFormChange>(battle.TryActivateBattleForm(0, [IntimidatingForm]));
        var targets = form.AbilityEvent!.Targets;
        Assert.Equal(new[] { 1, 3 }, targets.Select(target => target.Target));
        var after = battle.ParticipantSnapshots();
        Assert.Equal(6, after[1].Stages[Stat.Attack]);
        Assert.Equal(6, after[2].Stages[Stat.Attack]);
        Assert.Equal(5, after[3].Stages[Stat.Attack]);
        Assert.Null(after[1].Member.HeldItem);
        Assert.Single(form.StatItems!);
        Assert.Null(battle.TryActivateBattleForm(2, [FastForm]));
    }

    [Fact]
    public void InvalidTurnLeavesFormBudgetPartyAndRandomUnchanged()
    {
        var rule = Assert.Single(ReviewedMegaForms.Rules);
        var player = Member(1, SpeciesId.Manectric, 25, ItemId.Manectite);
        var foe = Member(2, SpeciesId.Mudkip, 25, ItemId.WhiteHerb);
        var party = new PartyState([player]);
        party.SelectActive(0);
        var session = new PartyBattleSession(party, foe.Pokemon, [MoveId.Harden]);
        session.Battle.SwitchOpponent(foe);
        var random = new Sfc32Random(31);
        session.ResolveEntryEvents067(ref random);
        var prior = random.Capture();

        Assert.Throws<BattleFormTurnRejected>(() => session.ResolveTurn(MoveId.Bide, ref random, MoveId.Harden, rule));
        Assert.Equal(prior, random.Capture());
        Assert.Equal(player, session.Party.Active);
        Assert.Equal(SpeciesId.Manectric, session.Battle.Player.Species);

        var result = session.ResolveTurn(MoveId.Harden, ref random, MoveId.Harden, rule);
        var form = Assert.IsType<BattleFormChange>(result.PlayerFormChange);
        Assert.Equal(rule.FormSpecies, session.Battle.Player.Species);
        Assert.Equal(ItemId.WhiteHerb, Assert.Single(form.StatItems!).Item);
        Assert.Equal(6, session.Battle.OpponentStages[Stat.Attack]);
        Assert.Equal(player.Pokemon, session.Party.Active!.Pokemon);
        Assert.Throws<InvalidDataException>(() => (player with { Pokemon = session.Battle.Player }).Validate());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ReenteringMegaPreflightsItsAbilityBeforeResolvingPursuit(int megaActor)
    {
        const ushort mirrorArmor = 240;
        var rule = Assert.Single(ReviewedMegaForms.Rules);
        var manectric = Member(1, rule.BaseSpecies, 28, rule.RequiredItem);
        var reserve = Member(2, SpeciesId.Mudkip, 30);
        var ordinaryFoe = Member(3, SpeciesId.Treecko, 32);
        var mirrorArmorFoe = Member(4, SpeciesId.Taillow, 32, move: MoveId.Pursuit, ability: mirrorArmor);
        var battle = new BattleState(reserve.Pokemon, ordinaryFoe.Pokemon, [MoveId.Harden], [MoveId.Harden]);
        var random = new Sfc32Random(31);

        void Switch(int actor, PartyPokemon member)
        {
            if (actor == 0) battle.SwitchPlayer(member);
            else battle.SwitchOpponent(member);
            battle.ResolveEntryEvents067(ref random);
        }

        Switch(megaActor, manectric);
        Assert.NotNull(battle.TryActivateBattleForm(megaActor, [rule]));
        Switch(megaActor, reserve);
        Switch(megaActor ^ 1, mirrorArmorFoe);

        var rejected = Assert.Throws<NotSupportedException>(() => megaActor == 0
            ? battle.PrepareOpponentMove(MoveId.Pursuit, manectric)
            : battle.PreparePlayerResponse002(MoveId.Pursuit, manectric));
        Assert.Contains("Intimidate entry", rejected.Message);
        Assert.Equal(reserve.Personality, battle.ParticipantSnapshots()[megaActor].Member.Personality);
        Assert.False(battle.RequiresEntryEvents067);
    }

    private static PartyPokemon Member(uint identity, SpeciesId species, byte level, ItemId? held = null,
        MoveId move = MoveId.Harden, ushort ability = 0)
    {
        var creature = new PersistentPokemon(species, level, ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, level),
            NatureId.Hardy, IndividualValues.Max, default, ability);
        byte pp = MoveCatalog.Get(move).Pp;
        return PartyPokemon.Create(identity, creature, [new MoveState((int)move, pp, pp)], heldItem: held);
    }
}
