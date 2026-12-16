using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CanonicalSaveTests
{
    private static TraversalSession NewCampaign()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        return session;
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("version")]
    [InlineData("format")]
    [InlineData("compatibility")]
    [InlineData("integrity")]
    [InlineData("missing")]
    [InlineData("foreign")]
    [InlineData("timeline")]
    [InlineData("identity")]
    [InlineData("service")]
    [InlineData("actor")]
    [InlineData("follower")]
    [InlineData("clock")]
    [InlineData("ability")]
    public void InvalidCanonicalDocumentNeverReplacesSession(string corruption)
    {
        var session = NewCampaign();
        byte[] original = GameSaveSerializer.Encode(session);
        var root = JsonNode.Parse(original)!.AsObject();
        var state = root["state"]!.AsObject();
        var campaign = state["campaign"]!.AsObject();
        switch (corruption)
        {
            case "version": root["schemaVersion"] = 19; break;
            case "format": root["format"] = "Other"; break;
            case "compatibility": root["compatibility"] = "Other"; break;
            case "integrity": root["integritySha256"] = new string('0', 64); break;
            case "missing": state.Remove("followerPersonality"); break;
            case "foreign": state.Add("baseSave", new JsonObject()); break;
            case "timeline": campaign["timeline"] = null; break;
            case "identity": state["playerIdentity"] = null; break;
            case "service": campaign["services"] = null; break;
            case "actor": state["domain"]!["actors"]!["active"] = new JsonArray((JsonNode?)null); break;
            case "follower": state["followerPersonality"] = 1234; break;
            case "clock": campaign["timeline"]!["clock"] = null; break;
            case "ability": state["abilitySlots"] = new JsonArray(); break;
        }
        // También se ensayan datos incoherentes con una huella recalculada.
        if (corruption is not ("integrity" or "missing"))
            root["integritySha256"] = Convert.ToHexString(SHA256.HashData(
                JsonSerializer.SerializeToUtf8Bytes(state, GameSaveJson.Options)));
        string text = root.ToJsonString(GameSaveJson.Options);
        if (corruption == "duplicate")
            text = text.Replace("\"activeSlot\":", "\"activeSlot\":-1,\"activeSlot\":", StringComparison.Ordinal);

        var directory = Directory.CreateTempSubdirectory("EmeraldInvalid-");
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "slot.json"), text, new UTF8Encoding(false));
            var result = new GameSaveStore(directory.FullName).Load("slot.json", session);
            Assert.False(result.Success);
            Assert.Null(result.Candidate);
            Assert.Equal(original, GameSaveSerializer.Encode(session));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void ConcurrentEditAfterReviewSurvivesPublicationAttempt()
    {
        var session = NewCampaign();
        var directory = Directory.CreateTempSubdirectory("EmeraldConcurrent-");
        try
        {
            var store = new GameSaveStore(directory.FullName);
            const string slot = "slot.json";
            Assert.True(store.Save(slot, session).Success);
            var reviewed = store.ReviewSlot(slot, session);
            string path = Path.Combine(directory.FullName, slot);
            byte[] replacement = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "GameSave", "v01.json"));
            var writer = new GameSaveStore(directory.FullName, phase =>
            {
                if (phase == SaveWritePhase.BeforePublish)
                    File.WriteAllBytes(path, replacement);
            });
            var result = writer.Save(slot, session, reviewed);
            Assert.False(result.Success);
            Assert.Equal(replacement, File.ReadAllBytes(path));
            Assert.True(File.Exists(result.PreparedFile));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
