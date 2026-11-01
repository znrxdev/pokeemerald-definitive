using Emerald.Application;
using Emerald.Core;
using System.Text.Json;

var output = args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "headless-result.json");
var checks = new List<string>();
void Check(bool value, string name)
{
    if (!value) throw new InvalidOperationException("FAIL: " + name);
    checks.Add(name);
}
var session = new PreviewSession();
var initial = session.Snapshot();
Check(initial.Name == "Mudkip" && initial.Level == 5 && initial.SpeciesId == 258, "Authentic catalog identity");
Check(initial.Stats == new DerivedStats(21, 13, 11, 10, 11, 11), "Independent fixed L5 Mudkip vector");
Check(initial.Experience == 135, "MediumSlow L5 threshold");
var transitions = new List<PreviewTransition>();
foreach (var command in new[] { PreviewCommand.NextLevel, PreviewCommand.ToggleNature, PreviewCommand.SelectTreecko })
    transitions.Add(session.Execute(command));
Check(transitions.All(t => t.Success), "All replay commands accepted");
Check(transitions[0].After.Stats == new DerivedStats(23, 15, 12, 11, 12, 12), "Independent fixed L6 Mudkip vector");
Check(transitions[1].After.Stats == new DerivedStats(23, 13, 12, 11, 13, 12), "Modest nature integer truncation");
Check(transitions[2].After.Name == "Treecko" && transitions[2].After.Level == 5, "Starter selection resets preview parameters");
Check(initial.Revision == 0 && initial.Level == 5, "Previous snapshot remains unchanged");
var other = new PreviewSession();
foreach (var command in new[] { PreviewCommand.NextLevel, PreviewCommand.ToggleNature, PreviewCommand.SelectTreecko })other.Execute(command);
Check(other.SnapshotJson() == session.SnapshotJson(), "Deterministic replay, no RNG");
var invalidBefore = session.SnapshotJson();
Check(!session.Execute((PreviewCommand)999).Success && session.SnapshotJson() == invalidBefore, "Invalid command has no mutation");
var boundary = new PreviewSession();
for (int i = 5; i < 100; i++)Check(boundary.Execute(PreviewCommand.NextLevel).Success, "Accepted level " + (i + 1));
var at100 = boundary.SnapshotJson();
Check(!boundary.Execute(PreviewCommand.NextLevel).Success && at100 == boundary.SnapshotJson(), "Level 100 rejects atomically");
Check(boundary.Execute(PreviewCommand.Reset).After.Level == 5, "Reset uses domain initialization");
var result = new { status = "PASS", scope = "POC domain and application; not battle parity or gameplay", checks,
    operation = "starter-stat-preview-v1", rng = "NONE", initial, transitions, final = session.Snapshot(),
    domainAssembly = typeof(PersistentPokemon).Assembly.FullName, runtime = Environment.Version.ToString() };
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
File.WriteAllText(output, JsonSerializer.Serialize(result, PreviewSession.JsonOptions));
Console.WriteLine(JsonSerializer.Serialize(result, PreviewSession.JsonOptions));
