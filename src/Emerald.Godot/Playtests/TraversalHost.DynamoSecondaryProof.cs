using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;
using MapPosition = Emerald.World.MapPosition;

public partial class TraversalHost
{
    private async Task ProveDayCareCompatibility()
    {
        const string care = "MAP_ROUTE117_POKEMON_DAY_CARE";
        var game = _session.GameState;
        var events = _session.Events!;
        var random = new Sfc32Random(117);
        uint trainer = game.PlayerIdentity!.OriginalTrainerId;
        foreach (var gender in new[] { BattleDisplayGender.Female, BattleDisplayGender.Male })
        {
            PartyPokemon parent;
            do
            {
                parent = SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Treecko, 5, ref random);
            }
            while (BattleCardData.Gender(parent.Personality, SpeciesCatalog.Get(SpeciesId.Treecko).GenderRatio) != gender);
            _session.Party.Add(parent with { OriginalTrainerId = trainer });
        }

        await PositionOfflineInteriorFixture(new(care, 2, 4));
        Inject(nameof(Facing.Up));
        await WaitForge(() => _session.Snapshot.Facing == Facing.Up, "face Day Care counter");
        Inject(null);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle before training");
        TrainerProofKey(Key.Z);

        for (int parent = 0; parent < 2; parent++)
        {
            await PickDayCareOption(0);
            await PickDayCareOption(1);
            await PickDayCareOption(0);
        }

        if (game.DayCare.Compatibility != BreedingCompatibility.Medium ||
            events.AuthoredChoice?.Prompt.Contains("seem to get along", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("The Day Care did not report the compatibility of its residents.");
        await CaptureForgeViewport("day-care-compatibility");
        await PickDayCareOption(2);
        await WaitForge(() => _session.SaveBlockedReason is null && !events.RequiresNeutralInput, "release the Day Care counter");
        await ForgeStep(Facing.Right);
    }

    private async Task ProveDynamoSecondary(bool reload)
    {
        const string route = "MAP_ROUTE117";
        const string care = "MAP_ROUTE117_POKEMON_DAY_CARE";
        const string visited = "FLAG_LANDMARK_POKEMON_DAYCARE";
        const MoveId attack = MoveId.Flamethrower;
        var game = _session.GameState;
        var events = _session.Events!;
        var trainers = new[] { (Id: "route110-alyssa", X: 10, Y: 40, Payout: 600u),
            (Id: "route110-joseph", X: 36, Y: 41, Payout: 448u) };
        await WaitForge(() => _session.SaveBlockedReason is null, "settle Continue");
        if (!reload)
        {
            _overworldOwner!.EnableDeveloperAccess();
            try { _session.SetDeveloperLevel(_session.Party.ActiveSlot, 100); }
            finally { _overworldOwner.DisableDeveloperAccess(); }
            byte pp = MoveCatalog.Get(attack).Pp;
            _session.Party.UpdateSlot(_session.Party.ActiveSlot, member => member with
            {
                Moves = [new((int)attack, pp, pp)]
            });

            foreach (var trainer in trainers)
            {
                uint money = game.Wallet.Money;
                await PositionOfflineInteriorFixture(new("MAP_ROUTE110", (ushort)trainer.X, (ushort)trainer.Y));
                Inject(nameof(Facing.Up));
                await WaitForge(() => _session.Snapshot.Facing == Facing.Up, "face the Route 110 trainer");
                Inject(null);
                await WaitForge(() => _session.SaveBlockedReason is null, "settle the trainer approach");
                TrainerProofKey(Key.Z);
                await AdvanceMuseumUntil(() => events.TrainerBattles?.Phase == TrainerCampaignPhase.Active,
                    "start the Route 110 battle by interaction");
                if (events.TrainerBattles!.Request?.TrainerSymbol != NativeWorldAdapter.AuthoredTrainerKey(DynamoPackage, trainer.Id))
                    throw new InvalidOperationException($"Unexpected opponent for {trainer.Id}.");
                await WinForgeTrainerBattle(events, attack, defeatText: null, trainer.Id);
                await AdvanceMuseumUntil(() => _session.SaveBlockedReason is null, "finish the trainer interaction");
                if (game.Wallet.Money != money + trainer.Payout)
                    throw new InvalidOperationException($"Unexpected payout for {trainer.Id}.");
                await ForgeStep(Facing.Left);
            }

            var random = new Sfc32Random(117);
            var trainee = SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Treecko, 5, ref random);
            _session.Party.Add(trainee with { Nickname = "Trail", OriginalTrainerId = game.PlayerIdentity!.OriginalTrainerId });
            await PositionOfflineInteriorFixture(new(DynamoCity, 0, 8));
            await ForgeStep(Facing.Left);
            if (_session.Snapshot.Map != route)
                throw new InvalidOperationException("The western Mauville edge did not open Route 117.");
            await WalkForgeRoute(_session.Catalogue.Find(route)!, 51, 6);
            await CrossInteriorPortal(Facing.Up, care);
            await ForgeStep(Facing.Up);
            await WalkForgeRoute(_session.Catalogue.Find(care)!, 2, 4);
        }

        if (_session.Snapshot.Map != care || !_session.WorldSnapshot.Flags.Contains(visited) ||
            trainers.Any(item => !_session.WorldSnapshot.Flags.Contains($"FLAG_FORGE_TRAINER_{DynamoPackage}:{item.Id}")))
            throw new InvalidOperationException("The landmark or trainer victories are missing.");

        Inject(nameof(Facing.Up));
        await WaitForge(() => _session.Snapshot.Facing == Facing.Up, "face the Day Care counter");
        Inject(null);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle the counter approach");
        TrainerProofKey(Key.Z);
        await PickDayCareOption(reload ? 1 : 0);
        uint before = game.Wallet.Money;
        if (reload)
        {
            var resident = game.DayCare.Slots.OfType<DayCareResident>().Single();
            if (resident.Pokemon.Nickname != "Trail") throw new InvalidOperationException("The training save lost the resident.");
            await PickDayCareOption(0);
            await PickDayCareOption(0);
            if (game.Wallet.Money != before - resident.Cost || !_session.Party.Slots.Any(m => m?.Personality == resident.Pokemon.Personality))
                throw new InvalidOperationException("The Day Care did not return the resident for the confirmed fee.");
        }
        else
        {
            await PickDayCareOption(_session.Party.Count - 1);
            if (game.DayCare.Slots[0]?.Pokemon.Nickname != "Trail" || game.Wallet.Money != before)
                throw new InvalidOperationException("The deposit was not recorded correctly.");
        }
        await PickDayCareOption(1);
        await WaitForge(() => _session.SaveBlockedReason is null, "release field input at the Day Care");
        await ForgeStep(Facing.Right);
        await ForgeStep(Facing.Left);
        await CaptureForgeViewport(reload ? "dynamo-day-care-withdrawal" : "dynamo-day-care-deposit");
        if (!reload) await SaveForgeCampaignProof(overwrite: true);
        else
        {
            await WalkForgeRoute(_session.Catalogue.Find(care)!, 2, 7);
            await CrossInteriorPortal(Facing.Down, route);
        }
    }

    private async Task PickDayCareOption(int option)
    {
        var events = _session.Events!;
        await WaitForge(() => events.AuthoredChoice is not null, "open the Day Care menu");
        for (int index = 0; index < option; index++)
        {
            int previous = events.AuthoredChoice!.Selection;
            TrainerProofKey(Key.Down);
            await WaitForge(() => events.AuthoredChoice?.Selection != previous, "move the Day Care cursor");
        }
        long revision = events.AuthoredChoice!.Revision;
        TrainerProofKey(Key.Z);
        await WaitForge(() => events.AuthoredChoice?.Revision != revision, "confirm the Day Care choice");
    }
}
