using Emerald.Content;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class ForgeNativeContentEditingTests
{
    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "ForgeCampaign");
    private static NativeProject Project() => NativeContentFiles.Parse<NativeProject>(
        File.ReadAllBytes(Path.Combine(Fixture, "native-campaign.json")));

    [Fact]
    public void TrainerPartiesAndLandEncounterSlotsKeepTheirOrderAndFieldsThroughJsonRoundTrip()
    {
        NativeProject project = Project();
        NativeTrainerDefinition trainer = Assert.Single(project.Trainers!);
        ushort ability = checked((ushort)SpeciesCatalog.Get((SpeciesId)trainer.Party[0].Species).Abilities[0]);
        NativeTrainerMember[] party = [
            trainer.Party[0] with { Level = 5, Moves = [33], HeldItem = (ushort)ItemId.MysticWater, Ability = ability },
            new NativeTrainerMember((ushort)SpeciesId.Zigzagoon, 4, [33])
        ];
        NativeMap map = Assert.Single(project.Maps);
        NativeWildEncounterTable table = Assert.Single(map.Encounters!);
        NativeWildEncounterSlot[] slots = [
            table.Slots[0] with { MaxLevel = 6, Weight = 65 },
            table.Slots[1] with { MinLevel = 7, MaxLevel = 8, Weight = 35 }
        ];
        NativeProject edited = project with
        {
            Trainers = [trainer with { RewardMoney = 240, Party = party }],
            Maps = [map with { Encounters = [table with { Rate = 120, Slots = slots }] }]
        };

        NativeProject reopened = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(edited));
        NativeTrainerDefinition roundTripTrainer = Assert.Single(reopened.Trainers!);
        Assert.Equal(trainer.Id, roundTripTrainer.Id);
        Assert.Equal(240u, roundTripTrainer.RewardMoney);
        Assert.Equal(new[] { (261, (byte)5, new ushort[] { 33 }), (263, (byte)4, new ushort[] { 33 }) },
            roundTripTrainer.Party.Select(member => ((int)member.Species, member.Level, member.Moves!)));
        Assert.Equal((ushort)ItemId.MysticWater, roundTripTrainer.Party[0].HeldItem);
        Assert.Equal(ability, roundTripTrainer.Party[0].Ability);
        NativeWildEncounterTable roundTripTable = Assert.Single(Assert.Single(reopened.Maps).Encounters!);
        Assert.Equal(120, roundTripTable.Rate);
        Assert.Equal(new[] { (261, (byte)4, (byte)6, 65), (263, (byte)7, (byte)8, 35) },
            roundTripTable.Slots.Select(slot => ((int)slot.Species, slot.MinLevel, slot.MaxLevel, slot.Weight)));
        Assert.Empty(NativeContentValidation.Validate(reopened,
            image => NativeContentFiles.ReadImage(Fixture, image)));
    }

    [Fact]
    public void NativeValidatorRejectsInvalidTrainerMemberEncounterRangeAndWeightTotal()
    {
        NativeProject project = Project();
        NativeTrainerDefinition trainer = Assert.Single(project.Trainers!);
        NativeMap map = Assert.Single(project.Maps);
        NativeWildEncounterTable table = Assert.Single(map.Encounters!);
        NativeProject invalid = project with
        {
            Trainers = [trainer with { Party = [trainer.Party[0] with { Level = 0 }] }],
            Maps = [map with { Encounters = [table with
            {
                Slots = [table.Slots[0] with { MinLevel = 9, MaxLevel = 4, Weight = 80 }, table.Slots[1]]
            }] }]
        };

        var diagnostics = NativeContentValidation.Validate(invalid,
            image => NativeContentFiles.ReadImage(Fixture, image));
        Assert.Contains(diagnostics, issue => issue.Code == "trainer-member");
        Assert.Contains(diagnostics, issue => issue.Code == "encounter-level");
        Assert.Contains(diagnostics, issue => issue.Code == "encounter-weight-total");
    }

    [Fact]
    public void TrainerPartyUsesCampaignProfilesAndHealingBerryMetadata()
    {
        NativeProject project = Project();
        NativeTrainerDefinition trainer = Assert.Single(project.Trainers!) with
        {
            Party = [
                new(66, 16, [2, 490, 69, 339]),
                new(307, 16, [93, 526, 197, 203]),
                new(296, 19, [292, 233, 179, 339], (ushort)ItemId.SitrusBerry)
            ]
        };
        Assert.Empty(NativeContentValidation.Validate(project with { Trainers = [trainer] },
            image => NativeContentFiles.ReadImage(Fixture, image)));
        var (_, party) = AuthoredTrainerParty.Build(trainer.Id, trainer);
        var holder = Assert.IsType<PartyPokemon>(party.Slots[2]);
        Assert.Equal(ItemId.SitrusBerry, holder.HeldItem);
        Assert.Equal(47, SpeciesCatalog.Get(holder.Pokemon.Species).ExperienceYield);
    }

    [Fact]
    public void NativeValidatorRejectsNuggetAsAnUnsupportedTrainerHeldItem()
    {
        NativeProject project = Project();
        NativeTrainerDefinition trainer = Assert.Single(project.Trainers!);
        NativeProject invalid = project with
        {
            Trainers = [trainer with
            {
                Party = [trainer.Party[0] with { HeldItem = 135 }]
            }]
        };

        var diagnostics = NativeContentValidation.Validate(invalid,
            image => NativeContentFiles.ReadImage(Fixture, image));
        Assert.Contains(diagnostics, issue => issue.Code == "trainer-held-item");
    }
}
