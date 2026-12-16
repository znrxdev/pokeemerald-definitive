using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Godot;
using System.Security.Cryptography;
using System.Text.Json;

/// <summary>Explicit private save/load fixture across different host processes.</summary>
public partial class EvolutionPersistenceProof105 : Node
{
    public override void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            string phase = Argument(args, "--evolution-save105=");
            string saves = Argument(args, "--save-dir=");
            string evidence = Argument(args, "--evidence-dir=");
            if (phase is not ("write" or "read") || Directory.Exists(evidence))
                throw new InvalidDataException("A fresh private evolution persistence output is required.");
            Directory.CreateDirectory(evidence);
            var map = ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(
                Godot.FileAccess.GetFileAsString("res://Imported/Route101/map.json"))!);
            var state = ApplicationGameState.Empty(71);
            var session = new TraversalSession(new([map]), map.Id, 14, 12, Facing.Right, gameState: state);
            var store = new GameSaveStore(saves);
            string path = Path.Combine(saves, "evolution-v15.json");
            if (phase == "write")
            {
                if (System.IO.File.Exists(path)) throw new IOException("Preserve previous fixture.");
                foreach (uint pid in new uint[] { 0x00050000, 0x00040000 })
                {
                    var p = new PersistentPokemon(SpeciesId.Wurmple, 7, 343, NatureId.Hardy, new(), new(), 19);
                    state.Party.Add(PartyPokemon.Create(pid, p, [new(33, 12, 40), new(81, 9, 40)])
                        with { AbilitySlot105 = 0, Nickname = pid == 0x00040000 ? "MOON" : null });
                }
                state.Party.SelectActive(0);
                var batch = new BattleEvolutionBatch(state, state.Party.Slots
                    .Select((member, slot) => member is null ? null : new EvolutionEntry(slot, member.Personality, SpeciesId.Wurmple, 6))
                    .OfType<EvolutionEntry>());
                while (!batch.Complete)
                {
                    batch.Commit();
                    while (batch.BeginNextMove() is not null) batch.ResolveMove();
                    batch.Finish();
                }
                var result = store.Save("evolution-v15.json", session);
                if (!result.Success) throw new InvalidDataException(result.Reason);
            }
            else
            {
                var result = store.Load("evolution-v15.json", session);
                if (!result.Success) throw new InvalidDataException(result.Reason);
                session = result.Candidate!;
                state = session.GameState;
            }
            using var saved = JsonDocument.Parse(System.IO.File.ReadAllBytes(path), new() { MaxDepth = 40 });
            if (TraversalHost.CanonicalProofState(saved).GetProperty("abilitySlots").GetArrayLength() != 2 ||
                state.Party.Count != 2 || (ushort)state.Party.Slots[0]!.Pokemon.Species != 266 ||
                (ushort)state.Party.Slots[1]!.Pokemon.Species != 268 ||
                state.Party.Slots.OfType<PartyPokemon>().Any(member => member.AbilitySlot105 != 0 ||
                    member.Pokemon.AbilityId != 61 || member.Moves.All(move => move.MoveId != 106)) ||
                state.Party.Slots[1]!.Nickname != "MOON")
                throw new InvalidDataException("Evolution save did not retain its identities, moves or ability slots.");
            var payload = JsonSerializer.SerializeToUtf8Bytes(new { Party = state.Party.Slots.ToArray(), state.RandomState });
            var record = new
            {
                Status = "PASS_PRIVATE_PREPARED_PERSISTENCE_FIXTURE",
                Phase = phase, ProcessId = System.Environment.ProcessId, Save = path,
                SaveSha256 = Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(path))),
                Fingerprint = Convert.ToHexString(SHA256.HashData(payload)),
                Party = state.Party.Slots.ToArray(), state.RandomState,
                AutonomousGameplay = "NOT_TESTED", HistoricalFieldsInferred = false
            };
            System.IO.File.WriteAllText(Path.Combine(evidence, "evolution-save105.json"), JsonSerializer.Serialize(record));
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }

    private static string Argument(string[] args, string prefix) => args.Single(arg => arg.StartsWith(prefix))[prefix.Length..];
}
