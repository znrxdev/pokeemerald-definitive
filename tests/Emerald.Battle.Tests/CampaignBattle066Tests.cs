using Emerald.Battle;
using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class CampaignBattle066Tests
{
    [Fact] public void HoennStartersUseTheEmeraldLevelFiveMoves()
    {
        Assert.Equal([MoveId.Pound,MoveId.Leer],CampaignBattleRules.InitialMoves(SpeciesId.Treecko,5));
        Assert.Equal([MoveId.Scratch,MoveId.Growl],CampaignBattleRules.InitialMoves(SpeciesId.Torchic,5));
        Assert.Equal([MoveId.Tackle,MoveId.Growl],CampaignBattleRules.InitialMoves(SpeciesId.Mudkip,5));
        Assert.Equal([MoveId.Tackle,MoveId.Growl],CampaignBattleRules.InitialMoves(SpeciesId.Zigzagoon,2));
    }
    [Fact] public void CreationOwnsTwoSourceRandom32DrawsAndRejectsUnknownContentBeforeRng()
    {
        var rng=new Sfc32Random(0x6601);var reference=rng;uint personality=reference.Next32(),iv=reference.Next32();
        var member=CampaignBattleRules.Create(SpeciesId.Treecko,5,ref rng);
        Assert.Equal(reference.Capture(),rng.Capture());Assert.Equal(personality,member.Personality);Assert.Equal((NatureId)(personality%25),member.Pokemon.Nature);
        Assert.Equal(new IndividualValues((byte)(iv&31),(byte)(iv>>5&31),(byte)(iv>>10&31),(byte)(iv>>16&31),(byte)(iv>>21&31),(byte)(iv>>26&31)),member.Pokemon.IVs);
        var before=rng.Capture();Assert.Throws<NotSupportedException>(()=>CampaignBattleRules.Create(SpeciesId.Nosepass,5,ref rng));Assert.Equal(before,rng.Capture());
    }
    [Fact] public void FirstBattleScaledExperienceUsesSourceTableAndNoLegacyDivisorSeven()
    {
        var rng=new Sfc32Random(1);var player=CampaignBattleRules.Create(SpeciesId.Mudkip,5,ref rng);var opponent=CampaignBattleRules.Create(SpeciesId.Zigzagoon,2,ref rng);
        Assert.Equal(14u,CampaignBattleRules.FirstWildExperience(opponent.Pokemon,player.Pokemon));
    }
    [Fact] public void SourceOvergrowThresholdAndPhysicalBurnApplyAtTheirDamageBoundaries()
    {
        var attacker=new PersistentPokemon(SpeciesId.Treecko,5,135,NatureId.Hardy,new(),new(),65);var defender=new PersistentPokemon(SpeciesId.Zigzagoon,2,8,NatureId.Hardy,new(),new(),53);
        uint Damage(ushort hp,bool burn=false)=>DamageCalculator.Calculate(new(attacker,defender,MoveId.Leafage,Randomize:false,CurrentHp:hp,Burned:burn)).Damage;
        Assert.Equal(9u,Damage(7));Assert.Equal(12u,Damage(6));Assert.Equal(6u,Damage(6,true));
    }
}
