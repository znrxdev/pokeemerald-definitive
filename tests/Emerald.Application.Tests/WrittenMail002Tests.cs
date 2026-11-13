using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Emerald.Battle;
using Emerald.Core;
using Xunit;
using static Emerald.Application.CampaignMenuCommand001;

namespace Emerald.Application.Tests;

public sealed class WrittenMail002Tests
{
    private static readonly ushort[] Words = [533, 4128, 65535, 65535, 526, 2611, 65535, 65535, 2601];

    internal static TraversalSession WithCarrier(bool legacyRegistration=true)
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        session=LegacyDailyFixture002.PreDailyNewGame(session); // Keep the independent V9/V10 corpus.
        if(legacyRegistration)session.GameState.RestoreRegisteredKeyItem002(null); // Retain V7/V9 fixture coverage.
        var mon = new PersistentPokemon(SpeciesId.Treecko, 5, 135, NatureId.Hardy, default, default, 0);
        session.Party.Add(PartyPokemon.Create(1234, mon, [new((int)MoveId.Pound, 35, 35)], heldItem: ItemId.Potion));
        session.Party.SelectActive(0);
        Assert.True(session.GameState.Inventory.TryAdd(ItemId.OrangeMail, 1));
        return session;
    }

    internal static void WriteLetter(TraversalSession session)
    {
        var items = new CampaignItemServices001(session.GameState);
        var mon = session.Party.Slots[0]!;
        var answer = items.WriteHeldMail002(0, mon, 0, session.PlayerName, Words);
        Assert.True(answer.Accepted, answer.Reason);
    }

    private static void Press(CampaignMenuSession001 menu, CampaignMenuCommand001 key) =>
        Assert.True(menu.Handle(menu.Snapshot.Revision, key), $"{menu.Page}: {key}");

    private static void Pick(CampaignMenuSession001 menu, string label)
    {
        for (int i = 0; i < menu.Snapshot.Entries.Count; i++)
        {
            var view = menu.Snapshot;
            if (view.Entries[view.Selection] == label) { Press(menu, Confirm); return; }
            Press(menu, Down);
        }
        throw new InvalidOperationException($"Missing {label} on {menu.Page}.");
    }

    private static void Edit(CampaignMenuSession001 menu, CampaignMenuCommand001 key)
    {
        Assert.True(menu.HandleMailEditor002(key, true), key.ToString());
        menu.HandleMailEditor002(key, false);
        for (int i = 0; i < 40 && menu.MailEditor002?.Motion is not (null or EasyChatMotion002.None); i++)
            menu.TickSourceUi005();
    }

    private static void OpenWriter(CampaignMenuSession001 menu, bool party)
    {
        menu.OpenField();
        if (party)
        {
            Pick(menu, "POKéMON");
            Press(menu, Confirm);
            Pick(menu, "ITEM");
            Pick(menu, "GIVE");
            Pick(menu, "Orange Mail x1");
        }
        else
        {
            Pick(menu, "BAG");
            Pick(menu, "Orange Mail x1");
            Press(menu, Right);
            Assert.Equal("GIVE", menu.Snapshot.Entries[menu.Snapshot.Selection]);
            Press(menu, Confirm);
            Press(menu, Confirm);
        }
        Assert.Equal("ReplaceHeldIntro", menu.Page);
        Press(menu, Confirm);
        Pick(menu, "YES");
        Assert.Equal("MailWrite002", menu.Page);
        for (int i = 0; i < 16; i++) menu.TickSourceUi005();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GivingFromBothMenusCancelsAtomicallyAndCanWriteTheNinthWord(bool party)
    {
        var session = WithCarrier();
        var menu = session.Events!.Menus001!;
        var carrier = session.Party.Slots[0];
        var rng = session.GameState.RandomState;
        OpenWriter(menu, party);
        Assert.Equal(EasyChatPurpose002.Mail, menu.MailEditor002!.Purpose);
        Assert.All(menu.MailEditor002.Draft, id => Assert.Equal(65535, id));
        Edit(menu, Cancel);
        Edit(menu, Up);
        Edit(menu, Confirm);
        Assert.Equal(party ? "Party" : "Bag", menu.Page);
        Assert.Same(carrier, session.Party.Slots[0]);
        Assert.Equal(1, session.GameState.Inventory.Count(ItemId.OrangeMail));
        Press(menu, Cancel);
        Press(menu, Cancel);

        OpenWriter(menu, party);
        for (int i = 0; i < 4; i++) Edit(menu, Down);
        Edit(menu, Confirm); // Ninth cell.
        Edit(menu, Confirm); // TRAINER group.
        Edit(menu, Confirm); // BAG, 533 in the source oracle.
        Assert.Equal(new ushort[] {65535,65535,65535,65535,65535,65535,65535,65535,533},
            menu.MailEditor002!.Draft);
        Edit(menu, Start);
        Assert.Same(carrier, session.Party.Slots[0]);
        Edit(menu, Confirm);
        Assert.Equal("PartyNotice", menu.Page);
        Assert.Equal(533, session.Party.Slots[0]!.HeldMail002!.Words[8]);
        Assert.Equal(0, session.GameState.Inventory.Count(ItemId.OrangeMail));
        Assert.Equal(1, session.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(rng, session.GameState.RandomState);
    }

    [Fact]
    public void EquippedAndPcReadersReturnToTheirOwnMenusAndMailboxGivesTheOriginalLetter()
    {
        var session = WithCarrier();
        WriteLetter(session);
        var letter = session.Party.Slots[0]!.HeldMail002;
        var rng = session.GameState.RandomState;
        var menu = session.Events!.Menus001!;
        menu.OpenField();
        Pick(menu, "POKéMON");
        Press(menu, Confirm);
        Pick(menu, "MAIL");
        Pick(menu, "READ");
        for (int i = 0; i < 43; i++) menu.TickSourceUi005();
        Assert.False(menu.Snapshot.MailPreview002!.Ready);
        menu.TickSourceUi005();
        Assert.Same(letter, menu.Snapshot.MailPreview002!.Letter);
        Assert.True(menu.Snapshot.MailPreview002.Ready);
        Press(menu, Cancel);
        for (int i = 0; i < 44; i++) menu.TickSourceUi005();
        Assert.Equal("PartyAction", menu.Page);
        Pick(menu, "MAIL");
        Pick(menu, "TAKE");
        Assert.Equal("MailSend002", menu.Page);
        Press(menu, Cancel);
        Assert.Equal("MailDiscard002", menu.Page);
        Pick(menu, "NO");
        Assert.Same(letter, session.Party.Slots[0]!.HeldMail002);
        Press(menu, Confirm);
        Pick(menu, "MAIL");
        Pick(menu, "TAKE");
        Pick(menu, "YES");
        Assert.Same(letter, session.GameState.CampaignServices005!.Mailbox002[0]);
        Assert.Null(session.Party.Slots[0]!.HeldItem);
        Press(menu, Confirm);
        Press(menu, Cancel);
        Press(menu, Cancel);

        Assert.False(menu.Execute("test.pc", "PlayerPC"));
        Pick(menu, "MAILBOX");
        Assert.Equal(new[] {"HOENN", "CANCEL"}, menu.Snapshot.Entries);
        Pick(menu, "HOENN");
        Pick(menu, "READ");
        for (int i = 0; i < 44; i++) menu.TickSourceUi005();
        Assert.Same(letter, menu.Snapshot.MailPreview002!.Letter);
        Press(menu, Confirm);
        for (int i = 0; i < 44; i++) menu.TickSourceUi005();
        Assert.Equal(("Mailbox002", 0), (menu.Page, menu.Snapshot.Selection));
        Pick(menu, "HOENN");
        Pick(menu, "MOVE TO BAG");
        Pick(menu, "NO");
        Assert.Same(letter, session.GameState.CampaignServices005.Mailbox002[0]);
        Pick(menu, "HOENN");
        Pick(menu, "GIVE");
        Press(menu, Confirm);
        Assert.Same(letter, session.Party.Slots[0]!.HeldMail002);
        Assert.Null(session.GameState.CampaignServices005.Mailbox002[0]);
        Press(menu, Confirm);
        Assert.Equal(new[] {"CANCEL"}, menu.Snapshot.Entries);
        Assert.Equal(rng, session.GameState.RandomState);
    }

    [Fact]
    public void MailboxRejectsOccupiedOrStaleRecipientsAndCompactsAfterReturningPaper()
    {
        var session = WithCarrier();
        WriteLetter(session);
        var service = new CampaignItemServices001(session.GameState);
        Assert.True(service.TakeHeldMail002(0, toMailbox: true).Accepted);
        var slots = session.GameState.CampaignServices005!.Mailbox002;
        var first = slots[0]!;
        var second = new WrittenMail002(first.Item, first.Species, "CANCEL", first.AuthorTrainerId, Words);
        slots[1] = second;
        Assert.True(service.ChangeHeld005(0, null, ItemId.Potion).Accepted);
        Assert.False(service.GiveMailboxMail002(0, first, 0).Accepted);
        Assert.False(service.MoveMailboxMailToBag002(0, second).Accepted);
        Assert.Same(first, slots[0]);
        Assert.Equal(ItemId.Potion, session.Party.Slots[0]!.HeldItem);
        Assert.True(service.MoveMailboxMailToBag002(0, first).Accepted);
        Assert.Same(second, slots[0]);
        Assert.Null(slots[1]);
        Assert.Equal(1, session.GameState.Inventory.Count(ItemId.OrangeMail));
        Assert.False(service.MoveMailboxMailToBag002(0, first).Accepted);
        Assert.Equal(1, session.GameState.Inventory.Count(ItemId.OrangeMail));
    }

    [Fact]
    public void WrittenLetterBelongsToTheActualCarrierAndUsesOnePaper()
    {
        var session = WithCarrier();
        var before = session.GameState.RandomState;
        var identity = session.GameState.PlayerIdentity!;
        WriteLetter(session);
        var mon = session.Party.Slots[0]!;
        var letter = Assert.IsType<WrittenMail002>(mon.HeldMail002);
        Assert.Equal(ItemId.OrangeMail, mon.HeldItem);
        Assert.Equal(1234u, mon.Personality);
        Assert.Equal((ushort)SpeciesId.Treecko, letter.Species);
        Assert.Equal(identity.OriginalTrainerId, letter.AuthorTrainerId);
        Assert.Equal("HOENN", letter.Author);
        Assert.Equal(Words, letter.Words);
        Assert.Equal(0, session.GameState.Inventory.Count(ItemId.OrangeMail));
        Assert.Equal(1, session.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(before, session.GameState.RandomState);
        Assert.False(new CampaignItemServices001(session.GameState).ChangeHeld005(0, null, null).Accepted);
        Assert.Same(letter, session.Party.Slots[0]!.HeldMail002);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void V9RestoresTheWrittenWordsAndAuthorInTheCorrectOwner(bool mailbox)
    {
        var session = WithCarrier();
        Assert.Equal(7, GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(session)).SchemaVersion);
        WriteLetter(session);
        if (mailbox) Assert.True(new CampaignItemServices001(session.GameState).TakeHeldMail002(0, toMailbox: true).Accepted);
        var domain = session.CaptureGameSave();
        var encoded = GameSaveIdentityCodec001.Encode(session);
        var data = GameSaveIdentityCodec001.Decode(encoded);
        Assert.Equal(9, data.SchemaVersion);
        Assert.Equal(session.GameState.PokedexPreferences002, data.PokedexPreferences002);
        Assert.Null(data.EasyChatProfile002);
        var candidate = WithCarrier().CreateGameSaveCandidate(data, advanceBerryTime002: false);
        Assert.Equal(domain.WorldRandom, candidate.CaptureGameSave().WorldRandom);
        Assert.Equal(session.GameState.PlayerIdentity, candidate.GameState.PlayerIdentity);
        var letter = mailbox ? candidate.GameState.CampaignServices005!.Mailbox002[0] : candidate.Party.Slots[0]!.HeldMail002;
        Assert.NotNull(letter);
        Assert.Equal(Words, letter!.Words);
        Assert.Equal(session.PlayerName, letter.Author);
        Assert.Equal(session.GameState.PlayerIdentity!.OriginalTrainerId, letter.AuthorTrainerId);
        Assert.Equal(mailbox ? null : ItemId.OrangeMail, candidate.Party.Slots[0]!.HeldItem);
        Assert.Equal(0, candidate.GameState.Inventory.Count(ItemId.OrangeMail));
    }

    [Fact]
    public void FullMailboxLeavesLetterEquippedAndDiscardingToBagReturnsOnlyThePaper()
    {
        var session = WithCarrier();
        WriteLetter(session);
        var mon = session.Party.Slots[0]!;
        var letter = mon.HeldMail002!;
        var owner = session.GameState.CampaignServices005!;
        for (int i = 0; i < owner.Mailbox002.Length; i++)
            owner.Mailbox002[i] = new(letter.Item, letter.Species, letter.Author, letter.AuthorTrainerId, Words);
        var items = new CampaignItemServices001(session.GameState);
        Assert.False(items.TakeHeldMail002(0, toMailbox: true).Accepted);
        Assert.Same(mon, session.Party.Slots[0]);
        Assert.Equal(0, session.GameState.Inventory.Count(ItemId.OrangeMail));
        Assert.True(items.TakeHeldMail002(0, toMailbox: false).Accepted);
        Assert.Null(session.Party.Slots[0]!.HeldMail002);
        Assert.Null(session.Party.Slots[0]!.HeldItem);
        Assert.Equal(1, session.GameState.Inventory.Count(ItemId.OrangeMail));
        Assert.Equal(10, owner.Mailbox002.Count(row => row is not null));
    }

    [Fact]
    public void ARealSingleTurnPreservesTheLetterAndTheBoxRejectsTheCarrier()
    {
        var mailed = WithCarrier();
        var control = WithCarrier();
        WriteLetter(mailed);
        WriteLetter(control);
        control.Party.UpdateSlot(0, member => member with { HeldItem = null, HeldMail002 = null });
        Assert.Equal(control.GameState.RandomState, mailed.GameState.RandomState);
        var letter = mailed.Party.Slots[0]!.HeldMail002;
        var opponent = PartyPokemon.Create(4321, new PersistentPokemon(SpeciesId.Zigzagoon, 4, 64,
            NatureId.Hardy, default, default, 0), [new((int)MoveId.Tackle, 35, 35)]);
        var testBattle = new EncounterBattleSession067("mail", mailed.GameState, opponent, new(0,0));
        var controlBattle = new EncounterBattleSession067("control", control.GameState, opponent, new(0,0));
        Assert.Equal(control.GameState.RandomState, mailed.GameState.RandomState);
        var tested = testBattle.Submit(new(testBattle.Id,testBattle.Revision,EncounterActionKind.Move,MoveId.Pound));
        var compared = controlBattle.Submit(new(controlBattle.Id,controlBattle.Revision,EncounterActionKind.Move,MoveId.Pound));
        Assert.True(tested.Accepted, tested.Reason);
        Assert.True(compared.Accepted, compared.Reason);
        Assert.NotNull(tested.Turn);
        var carrier = mailed.Party.Slots[0]!;
        Assert.Same(letter, carrier.HeldMail002);
        Assert.Equal(ItemId.OrangeMail, carrier.HeldItem);
        Assert.Equal(control.Party.Slots[0]!.CurrentHp, carrier.CurrentHp);
        Assert.Equal(control.Party.Slots[0]!.Moves[0].CurrentPp, carrier.Moves[0].CurrentPp);
        Assert.True(control.GameState.RandomState == mailed.GameState.RandomState,
            JsonSerializer.Serialize(new { Tested = tested.Turn, Control = compared.Turn }));
        var storage = mailed.GameState.CampaignServices005!.Storage;
        Assert.Throws<InvalidOperationException>(() => storage.PlaceFromPc005(new(0,0), carrier));
        Assert.Equal(0, storage.Count);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(16, true)]
    public void OrangeMailPreservesTheSourceEncounterDrawsAndOpponent(int behavior, bool surfing)
    {
        const string map = "MAP_ROUTE102";
        var creation = new Sfc32Random(1);
        var bare = CampaignBattleRules066.Create(SpeciesId.Treecko, 5, ref creation);
        var letter = new WrittenMail002(ItemId.OrangeMail, (ushort)SpeciesId.Treecko, "HOENN", 21, Words);
        var carrier = (bare with { HeldItem = letter.Item, HeldMail002 = letter }).Validate();
        var expectedState = ApplicationGameState.Empty(17);
        var actualState = ApplicationGameState.Empty(17);
        var expected = new LandWildEncounter067(expectedState);
        var actual = new LandWildEncounter067(actualState);
        bool encountered = false;
        for (int step = 0; step < 600 && !encountered; step++)
        {
            var plain = expected.Step(map, behavior, bare, surfing: surfing);
            var mailed = actual.Step(map, behavior, carrier, surfing: surfing);
            Assert.NotEqual(WildStepStatus.Unsupported, plain.Status);
            Assert.Equal(plain with { Opponent = null }, mailed with { Opponent = null });
            Assert.Equal(plain.After, actualState.RandomState);
            if (plain.Opponent is not { } source) continue;
            var opponent = Assert.IsType<PartyPokemon>(mailed.Opponent);
            Assert.Equal(source.Pokemon, opponent.Pokemon);
            Assert.Equal(source.Personality, opponent.Personality);
            Assert.Equal(source.HeldItem, opponent.HeldItem);
            Assert.Equal(source.Moves.AsEnumerable(), opponent.Moves.AsEnumerable());
            encountered = true;
        }
        Assert.True(encountered);
        Assert.Same(letter, carrier.HeldMail002);
    }

    [Theory]
    [InlineData("missing-held-item")]
    [InlineData("unknown-word")]
    [InlineData("mailbox-capacity")]
    [InlineData("party-origin-count")]
    public void V9RejectsInvalidAssociationEvenWithACorrectEnvelopeDigest(string mutation)
    {
        var session = WithCarrier();
        WriteLetter(session);
        var root = JsonNode.Parse(GameSaveIdentityCodec001.Encode(session))!;
        var payload = root["state"]!;
        switch (mutation)
        {
            case "missing-held-item": payload["campaign"]!["domain"]!["party"]![0]!["heldItem"] = null; break;
            case "unknown-word": payload["mail"]!["party"]![0]!["words"]![0] = 65534; break;
            case "mailbox-capacity": payload["mail"]!["mailbox"]!.AsArray().Add((JsonNode?)null); break;
            case "party-origin-count": payload["campaign"]!["services"]!["partyOrigins"]!.AsArray().RemoveAt(5); break;
        }
        root["integritySha256"] = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload, GameSaveJson.Options)));
        Assert.Throws<InvalidDataException>(() =>
            GameSaveIdentityCodec001.Decode(JsonSerializer.SerializeToUtf8Bytes(root, GameSaveJson.Options)));
    }
}
