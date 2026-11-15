using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Godot;
using System.Security.Cryptography;
using System.Text.Json;

/// <summary>Source cure through Encounter, then the ordinary codec across independent private processes.</summary>
public partial class AbilityPersistenceProof106 : Node
{
    private static PartyPokemon Member(uint id, ushort species, bool poisoned, bool known)
    {
        var mon = new PersistentPokemon((SpeciesId)species, 20, ExperienceTables.MediumFast(20),
            NatureId.Hardy, IndividualValues.Max, new(), 61);
        return PartyPokemon.Create(id, mon, [new(106, 30, 30)],
            status: new(poisoned ? PrimaryStatusCondition.Poison : PrimaryStatusCondition.None, 0, 0))
            with { AbilitySlot105 = known ? (byte)0 : null };
    }

    public override void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            string Arg(string prefix) => args.Single(arg => arg.StartsWith(prefix))[prefix.Length..];
            string phase = Arg("--ability-save106="), saves = Arg("--save-dir="), evidence = Arg("--evidence-dir=");
            if (phase is not ("write" or "read") || Directory.Exists(evidence))
                throw new InvalidDataException("Fresh private ability persistence output required.");
            Directory.CreateDirectory(evidence);
            var map = ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(
                Godot.FileAccess.GetFileAsString("res://Imported/Route101/map.json"))!);
            var state = ApplicationGameState.Empty(0);
            TurnResult? sourceTurn = null;
            uint? sourceSeed = null;
            if (phase == "write")
            {
                for (uint seed = 0; seed < 128; seed++)
                {
                    state = ApplicationGameState.Empty(seed);
                    state.Party.Add(Member(1, 266, true, true));
                    state.Party.Add(Member(2, 268, true, false));
                    state.Party.SelectActive(0);
                    var encounter = new EncounterBattleSession067("ability-save106", state,
                        Member(3, 266, false, true), new(0, 0));
                    var result = encounter.Submit(new(encounter.Id, encounter.Revision, EncounterActionKind.Move, MoveId.Harden));
                    if (!result.Accepted) throw new InvalidDataException(result.Reason);
                    sourceTurn = result.Turn;
                    if (sourceTurn?.EndTurnAbilities106?.Single().Check.Cured != true) continue;
                    var exit = encounter.Submit(new(encounter.Id, encounter.Revision, EncounterActionKind.Interrupt));
                    if (!exit.Accepted) throw new InvalidDataException(exit.Reason);
                    sourceSeed = seed;
                    break;
                }
                if (sourceSeed is null) throw new InvalidDataException("No source-success fixture seed.");
            }
            var session = new TraversalSession(new([map]), map.Id, 14, 12, Facing.Right, gameState: state);
            var store = new GameSaveStore(saves);
            const string name = "ability-cure-v15.json";
            string path = Path.Combine(saves, name);
            if (phase == "write")
            {
                if (System.IO.File.Exists(path)) throw new IOException("Preserve previous ability save.");
                var result = store.Save(name, session);
                if (!result.Success) throw new InvalidDataException(result.Reason);
            }
            else
            {
                var result = store.Load(name, session);
                if (!result.Success) throw new InvalidDataException(result.Reason);
                session = result.Candidate!; state = session.GameState;
            }
            var first = state.Party.Slots[0]!;
            var reserve = state.Party.Slots[1]!;
            if (state.Party.Count != 2 || first.Pokemon.AbilityId != 61 || first.AbilitySlot105 != 0 ||
                first.Status.Condition != PrimaryStatusCondition.None || first.Moves.Single().CurrentPp != 29 ||
                reserve.Pokemon.AbilityId != 61 || reserve.AbilitySlot105 is not null ||
                reserve.Status.Condition != PrimaryStatusCondition.Poison || reserve.CurrentHp != reserve.MaxHp ||
                reserve.Moves.Single().CurrentPp != 30)
                throw new InvalidDataException("Cure, reserve, PP or explicit ability identity changed.");
            var payload = JsonSerializer.SerializeToUtf8Bytes(new { Party = state.Party.Slots.ToArray(), state.RandomState });
            var record = new
            {
                Status = "PASS_PRIVATE_PREPARED_BATTLE_CURE_SAVE_FIXTURE", Phase = phase,
                ProcessId = System.Environment.ProcessId, Save = path, PreparedSeed = sourceSeed, SourceTurn = sourceTurn,
                SaveSha256 = Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(path))),
                Fingerprint = Convert.ToHexString(SHA256.HashData(payload)), Party = state.Party.Slots.ToArray(), state.RandomState,
                AutonomousGameplay = "NOT_TESTED", HistoricalFieldsInferred = false
            };
            System.IO.File.WriteAllText(Path.Combine(evidence, "ability-save106.json"), JsonSerializer.Serialize(record));
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }
}
