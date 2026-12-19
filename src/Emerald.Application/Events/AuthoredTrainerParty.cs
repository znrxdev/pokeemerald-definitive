using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;

namespace Emerald.Application;

internal static class AuthoredTrainerParty
{
    public static (ValidatedTrainerMetadata Definition, PartyState Party) Build(string symbol, NativeTrainerDefinition trainer)
    {
        var members = trainer.Party.Select(BuildMember).ToArray();
        var team = new PartyState(members);
        team.SelectActive(0);
        var metadata = members.Select(member =>
        {
            var pokemon = member.Pokemon;
            return new ValidatedTrainerMonMetadata(SpeciesCatalog.Get(pokemon.Species).Name, (ushort)pokemon.Species, pokemon.Level,
                member.Moves.Select(move => MoveCatalog.Get((MoveId)move.MoveId).Name).ToArray(),
                member.HeldItem is not { } item ? null :
                    BerryItemCatalog.TryGet(item, out var berry) ? berry.Name : ItemCatalog.Get((ushort)item).Name);
        }).ToArray();
        return (new(symbol, trainer.Name, trainer.ClassName, "AI_FLAG_CHECK_BAD_MOVE", false, metadata), team);
    }

    private static PartyPokemon BuildMember(NativeTrainerMember member, int slot)
    {
        var species = (SpeciesId)member.Species;
        var data = SpeciesCatalog.Get(species);
        ushort ability = member.Ability ?? checked((ushort)data.Abilities[0]);
        var moves = member.Moves is { } selected ? selected.Select(move => (MoveId)move) :
            SourceProgressionRules.InitialMoves(species, member.Level);
        var pokemon = new PersistentPokemon(species, member.Level, ExperienceTables.For(data.GrowthRate, member.Level),
            NatureId.Hardy, new(), new(), ability);
        return PartyPokemon.Create((uint)((slot + 1) * 25), pokemon, moves.Select(move =>
        {
            byte pp = MoveCatalog.Get(move).Pp;
            return new MoveState((int)move, pp, pp);
        }), heldItem: member.HeldItem is { } held ? (ItemId)held : null);
    }
}
