using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveDewfordTrend(bool reload)
    {
        const string town = "MAP_DEWFORD_TOWN";
        const string hall = "MAP_DEWFORD_TOWN_HALL";
        const string changed = "FLAG_SYS_CHANGED_DEWFORD_TREND";
        var events = _session.Events!;
        await WaitForge(() => _session.SaveBlockedReason is null, "settle Continue");
        var daily = _session.GameState.DailyState!;
        if (!reload)
        {
            var position = new MapPosition(town, 2, 6);
            _overworldOwner!.EnableDeveloperAccess();
            try { _session.TravelForDevelopment(position); }
            finally { _overworldOwner.DisableDeveloperAccess(); }
            await WaitForge(() => _session.SaveBlockedReason is null, "settle the trend boy approach");

            // Cancel the first proposal and verify that no word or receipt changed.
            await OpenEditor();
            TrainerProofKey(Key.X);
            await AwaitEditor(EasyChatPage.ExitPrompt);
            TrainerProofKey(Key.Up);
            TrainerProofKey(Key.Z);
            await FinishConversation("trend-cancel");
            if (!_session.GameState.DailyState!.Trends.SequenceEqual(daily.Trends) ||
                _session.WorldSnapshot.Flags.Contains(changed))
                throw new InvalidOperationException("Cancelling a phrase changed the saved trends.");

            await OpenEditor();
            await CaptureForgeViewport("trend-editor");
            TrainerProofKey(Key.Z);
            await AwaitEditor(EasyChatPage.Keyboard);
            TrainerProofKey(Key.Z);
            var words = await AwaitEditor(EasyChatPage.Words);
            int choice = Array.FindIndex(words.Words.ToArray(), word =>
                !daily.Trends.Any(trend => trend.FirstWord == word.Id &&
                    trend.SecondWord == daily.Trends[0].SecondWord));
            if (choice < 0) throw new InvalidOperationException("No unused proposal in the visible group.");
            for (int row = 0; row < choice / 2; row++) TrainerProofKey(Key.Down);
            if (choice % 2 != 0) TrainerProofKey(Key.Right);
            TrainerProofKey(Key.Z);
            var updated = await AwaitEditor(EasyChatPage.Phrase);
            if (updated.Draft.Count != 2 || updated.Draft[0] != words.Words[choice].Id)
                throw new InvalidOperationException("The selected word did not enter the phrase.");
            TrainerProofKey(Key.Enter);
            await AwaitEditor(EasyChatPage.ConfirmPrompt);
            await CaptureForgeViewport("trend-confirm");
            TrainerProofKey(Key.Z);
            await FinishConversation("trend-response");
            if (!_session.WorldSnapshot.Flags.Contains(changed) ||
                _session.GameState.DailyState!.Trends[0].FirstWord != updated.Draft[0])
                throw new InvalidOperationException("The confirmed new trend was not adopted.");
            await WalkForgeRoute(_session.Catalogue.Find(town)!, 3, 4);
            await ForgeStep(Facing.Up);
            if (_session.WorldSnapshot.Position.Map != hall)
                throw new InvalidOperationException("Could not enter the Hall after proposing a phrase.");
            await ForgeStep(Facing.Up);
            await WalkForgeRoute(_session.Catalogue.Find(hall)!, 4, 7);
        }

        if (_session.WorldSnapshot.Position != new MapPosition(hall, 4, 7) ||
            !_session.WorldSnapshot.Flags.Contains(changed))
            throw new InvalidOperationException("The new trend or Hall position was absent.");
        await ForgeCollision(nameof(Facing.Up), "Object");
        TrainerProofKey(Key.Z);
        await WaitForge(() => events.Snapshot.Dialogue is { TextComplete: true }, "read the Hall response");
        var current = _session.GameState.DailyState!.Trends[0];
        string expected = EasyChatDisplayText.Word(current.FirstWord) + " " + EasyChatDisplayText.Word(current.SecondWord);
        if (!events.Snapshot.Dialogue!.Text.Contains(expected, StringComparison.Ordinal) &&
            !events.Snapshot.Dialogue.Text.Replace('\n', ' ').Contains(expected, StringComparison.Ordinal))
            throw new InvalidOperationException("The Hall did not use the actual saved trend.");
        await FinishConversation(reload ? "trend-restored-hall" : "trend-new-hall");
        if (!reload) await SaveForgeCampaignProof(overwrite: true);

        async Task OpenEditor()
        {
            await ForgeCollision(nameof(Facing.Left), "Object");
            TrainerProofKey(Key.Z);
            await WaitForge(() => events.Snapshot.Dialogue is not null, "show the current trend");
            await AcknowledgeForgeDialogue(events.Snapshot.Dialogue!.RawText, "trend-current", settle: false);
            await WaitForge(() => events.Snapshot.Dialogue is not null, "show the proposal choice");
            await AcknowledgeForgeDialogue(events.Snapshot.Dialogue!.RawText, "trend-choice", settle: false);
            await WaitForge(() => events.AuthoredChoice is not null, "offer a new phrase");
            TrainerProofKey(Key.Z);
            await AwaitEditor(EasyChatPage.Phrase);
            if (events.EasyChatEditor!.Purpose != EasyChatPurpose.DewfordTrend)
                throw new InvalidOperationException("The wrong Easy Chat editor opened.");
        }

        async Task<EasyChatEditorView> AwaitEditor(EasyChatPage page)
        {
            await WaitForge(() => events.EasyChatEditor is { Motion: EasyChatMotion.None } view && view.Page == page,
                "open the " + page + " editor page", frameLimit: 600);
            return events.EasyChatEditor!;
        }

        async Task FinishConversation(string name)
        {
            await WaitForge(() => events.EasyChatEditor is null, "close the editor");
            for (int count = 0; count < 10 && events.IsActive; count++)
            {
                await WaitForge(() => events.Snapshot.Dialogue is not null || !events.IsActive, "show response");
                if (events.Snapshot.Dialogue is not { } message) break;
                await AcknowledgeForgeDialogue(message.RawText, name + "-" + count, settle: false);
                await WaitForge(() => events.Snapshot.Dialogue?.Revision != message.Revision || !events.IsActive, "dismiss response");
            }
            await WaitForge(() => _session.SaveBlockedReason is null, "restore field control");
            if (events.Snapshot.LastResult.StartsWith("EventFailed", StringComparison.Ordinal))
                throw new InvalidOperationException(events.Snapshot.LastResult);
        }
    }
}
