using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class LegacyMigrationTests
{
    // Huellas de las sesiones restauradas por 1d18f83ce. El escritor actual no genera estas partidas.
    [Theory]
    [InlineData("v01", "836890C8424E6431152CC179D123EE7E37B3534C8F38511C2758AEAC8DECAABC")]
    [InlineData("v02-identity", "34544FB6251309F8F3DDC24386C72AC8951A4E32FE22050FD83ED3C263CC0DEB")]
    [InlineData("v02-campaign", "EA63620C9FBBCAC127554AB029795D923E7C0BCEB1EA07B753D6188EC8204BCA")]
    [InlineData("v03", "147852B90C44A672A80112C96717BEBC551BEDFC7F197D31DEF4D5F23CE0D181")]
    [InlineData("v03-walda", "21701C9A04A18F34558E264BE8FC491FAF6BD60582EBC8E193FE41BDA190BE76")]
    [InlineData("v04", "CB60F1A66F0E479F4EF44FB1F8566B4639A57E5C85D6B567E4103C14F065D6AA")]
    [InlineData("v05", "6DCB3F10DE4D7E947FE3F7F805BD5759E9BDB94B81E17C77F9C4298DEFA85E48")]
    [InlineData("v05-806", "6DCB3F10DE4D7E947FE3F7F805BD5759E9BDB94B81E17C77F9C4298DEFA85E48")]
    [InlineData("v05-808", "6DCB3F10DE4D7E947FE3F7F805BD5759E9BDB94B81E17C77F9C4298DEFA85E48")]
    [InlineData("v06", "441DD5D0559AAA1B9BFC0365D3CA3CF7AE1802DAFEBF29109C821DE0B81A6691")]
    [InlineData("v07", "F1071E13A11314951209001942757C1BF32EB4326E0407DCF9DD87713C81E07F")]
    [InlineData("v08", "6CA9C21F8FB6D26385F9F26CE137D6CD2CB282E141218C20B52325D4EAB21B58")]
    [InlineData("v09", "F8284B9C4D0B4780CD8530C7B6F984C907CCC8CACF913FAD60E6BFC14AC82BCD")]
    [InlineData("v10", "565498B99AA24DFBB8C0F2BDC151891926224AE5F279586899EA737D94DEB879")]
    [InlineData("v11", "2B3E74AE7E7EF0B05D312BA6A4F784297EC10156CA30E3FA89BE7125CF41A625")]
    [InlineData("v12", "E233082D246E735BC199518E460DF30346726E73A703EC0DE58B187432105475")]
    [InlineData("v13", "FF5EA06AC08783AAB0B3A54D25D8E69DC473D1ABA2FFA71D70B30E3D0D1B153E")]
    [InlineData("v14", "8E2C2C393F834E1BEDACF3DB427DC528DBAA5968481AEDA1B9A80CB4070F6050")]
    [InlineData("v15", "1B8F72E36C47B59239C55311D71E27D05D75EB82C85476684F8520B6AC258019")]
    [InlineData("v16", "F4EA658DE7BF6BF578A4655D027D003B2BB1BBD5881E812D5789A04C145907A6")]
    [InlineData("v17", "7A5F471F88465A63C29CFD156F81EFBBB59441A966F37B679A0BDA95F326959A")]
    public void LoadPreservesHistoricalFileAndExplicitSaveMigratesTheSameAdventure(string name, string expected)
    {
        string slot = name + ".json";
        byte[] original = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "GameSave", slot));
        var shell = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(shell);
        if (name is "v01" or "v02-identity")
            shell = new TraversalSession(shell.Catalogue);

        var directory = Directory.CreateTempSubdirectory("EmeraldMigration-");
        try
        {
            var store = new GameSaveStore(directory.FullName);
            string path = Path.Combine(directory.FullName, slot);
            File.WriteAllBytes(path, original);
            var loaded = store.Load(slot, shell);
            Assert.True(loaded.Success, loaded.Reason);
            var migrated = Assert.IsType<TraversalSession>(loaded.Candidate);
            Assert.Equal(expected, Fingerprint(migrated));
            Assert.Equal(original, File.ReadAllBytes(path));
            Assert.Single(directory.GetFiles());

            var reviewed = store.ReviewSlot(slot, migrated);
            var result = store.Save(slot, migrated, reviewed);
            Assert.True(result.Success, result.Reason);
            Assert.Equal(original, File.ReadAllBytes(Assert.IsType<string>(result.PreviousFile)));
            byte[] current = File.ReadAllBytes(path);
            using var json = JsonDocument.Parse(current);
            Assert.Equal(18, json.RootElement.GetProperty("schemaVersion").GetInt32());
            Assert.DoesNotContain("baseSave", json.RootElement.GetRawText(), StringComparison.OrdinalIgnoreCase);

            var restored = store.Load(slot, shell);
            Assert.True(restored.Success, restored.Reason);
            Assert.Equal(expected, Fingerprint(Assert.IsType<TraversalSession>(restored.Candidate)));
            Assert.Equal(current, File.ReadAllBytes(path));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static string Fingerprint(TraversalSession session)
    {
        var game = session.GameState;
        var services = game.CampaignServices;
        var state = new
        {
            session.IsCampaign,
            session.PlayerName,
            session.PlayerGender,
            session.FollowerPersonality,
            session.Snapshot.Map,
            session.Snapshot.X,
            session.Snapshot.Y,
            Flags = session.WorldSnapshot.Flags.Order(StringComparer.Ordinal),
            Variables = session.WorldSnapshot.Vars.OrderBy(pair => pair.Key, StringComparer.Ordinal),
            game.PlayerIdentity,
            game.RandomState,
            game.Wallet.Money,
            session.Party.ActiveSlot,
            session.Party.Slots,
            Inventory = game.Inventory.CaptureCheckpoint(),
            PcItems = game.PcItems.Snapshot(),
            Storage = services?.Storage.Snapshot(),
            services?.BoxNames,
            services?.Wallpapers,
            services?.Walda,
            Mailbox = services?.MailboxSnapshot(),
            Acquisition = services?.Acquisition?.Capture(),
            game.PokedexPreferences,
            services?.EasyChatProfile,
            game.RegisteredKeyItem,
            services?.Questionnaire,
            game.DailyState,
            Television = game.Television?.Shows,
            Clock = session.Events?.ClockState.Capture(),
            BerrySeconds = session.Events?.ClockState.LastBerryUpdateSeconds,
            Plots = session.IsCampaign ? session.BerryPlots : null
        };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state)));
    }
}
