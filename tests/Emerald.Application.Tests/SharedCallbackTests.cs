using System.Security.Cryptography;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SharedCallbackTests
{
    [Fact]
    public void FrameTableRequiresOneDefinitionAndRecordsItsSource()
    {
        var root = Directory.CreateTempSubdirectory("shared-callback-");
        try
        {
            var field = root.CreateSubdirectory("data/maps/Cliff");
            var shared = root.CreateSubdirectory("data/scripts");
            File.WriteAllText(Path.Combine(field.FullName, "map.json"), """{"id":"MAP_CLIFF"}""");
            File.WriteAllText(Path.Combine(field.FullName, "scripts.inc"),
                """
                Cliff_MapScripts::
                    map_script MAP_SCRIPT_ON_FRAME_TABLE, Shared_Check
                    .byte 0
                """);
            SourceMapScriptDefinition Read() => SourceMapScriptImporter.Import(root.FullName, "Cliff");
            Assert.Throws<InvalidDataException>(() => Read());
            string file = Path.Combine(shared.FullName, "floor.inc");
            File.WriteAllText(file,
                """
                Shared_Check: @ shared callback
                    map_script_2 VAR_FLOOR, 0, Floor_Fall
                    .2byte 0
                Floor_Fall::
                    end
                """);
            var result = Read();
            Assert.Equal(new SourceMapConditional("MAP_SCRIPT_ON_FRAME_TABLE", "VAR_FLOOR", 0, "Floor_Fall"),
                Assert.Single(result.Conditions));
            Assert.Equal(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))),
                result.SharedTableHashes!["data/scripts/floor.inc"]);
            File.Copy(file, Path.Combine(shared.FullName, "other.inc"));
            Assert.Throws<InvalidDataException>(() => Read());
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
