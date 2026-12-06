using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;
using File = System.IO.File;
using MapPosition = Emerald.World.MapPosition;

public partial class TraversalHost
{
    private async Task ProvePetalburgWoods(string mode)
    {
        const string woods = "MAP_PETALBURG_WOODS";
        const string employee = "woods-devon-employee";
        const string grunt = "woods-aqua-grunt";
        const string reward = "woods-aqua-greatball-resolved";
        string stage = NativeWorldAdapter.VariableKey("VAR_PETALBURG_WOODS_STATE");
        var events = _session.Events ?? throw new InvalidOperationException("The Woods need the campaign event host.");
        if (_forgeLaunch?.Package.Project.Id != "legacy-route104" || !_session.IsCampaign)
            throw new InvalidOperationException("Open the authored Route 104 and Petalburg Woods package.");

        var at = _session.WorldSnapshot.Position;
        if (mode == "woods-reload")
        {
            if (at.Map != woods || at.X is not (26 or 27) || at.Y != 23 || !File.Exists(SaveFile))
                throw new InvalidOperationException("The isolated save did not restore the scene position.");
            RequireCompleted();
            await ForgeStep(Facing.Down);
            await ForgeStep(Facing.Up);
            if (_session.WorldSnapshot.Position != at || events.IsActive)
                throw new InvalidOperationException("The scene could not be crossed after reloading.");
        }
        else
        {
            ushort x = mode == "woods-left" ? (ushort)26 : (ushort)27;
            var scene = new MapPosition(woods, x, 23);
            var lead = _session.Party.Active!;
            uint beforeExperience = lead.Pokemon.Experience;
            uint beforeMoney = _session.GameState.Wallet.Money;
            int beforeBalls = _session.GameState.Inventory.Count(ItemId.GreatBall);
            if (at != new MapPosition(woods, x, 24) || File.Exists(SaveFile) ||
                FindActor(employee) is not null || FindActor(grunt) is not null)
                throw new InvalidOperationException($"Expected a fresh save one tile south of the approach with both actors offstage, found {at}.");

            Inject(nameof(Facing.Up));
            await WaitForge(() => events.IsActive, "enter the Woods scene on foot");
            Inject(null);
            await AcknowledgeForgeDialogue("The Devon employee searches the forest, worried about a missing Pokemon.",
                $"{mode}-approach", settle: false);
            await AcknowledgeForgeDialogue("The employee asks if you have seen a rare forest Pokemon.",
                $"{mode}-employee", settle: false);
            await AcknowledgeForgeDialogue("An Aqua Grunt steps out and demands the Devon documents.",
                $"{mode}-aqua", settle: false);
            if (FindActor(grunt) is not { X: 26 } || _session.WorldSnapshot.Position != scene ||
                !UsesCampaignSprite(employee, "OBJ_EVENT_GFX_MAN_2") ||
                !UsesCampaignSprite(grunt, "OBJ_EVENT_GFX_AQUA_MEMBER_M"))
                throw new InvalidOperationException("The scene did not stage the original actors and their campaign graphics.");
            await AcknowledgeForgeDialogue("The employee calls for help as the Grunt closes in.",
                $"{mode}-confrontation", settle: false);
            await AcknowledgeForgeDialogue("The Grunt turns toward you and challenges you to stand aside.",
                $"{mode}-challenge", settle: false);
            await WaitForge(() => events.TrainerBattles?.Phase == TrainerCampaignPhase098.Active, "start the Aqua battle");
            await WinForgeTrainerBattle(events, MoveId.MegaDrain, "The Grunt admits this was not an easy fight.", mode);

            await AcknowledgeForgeDialogue("The defeated Grunt retreats into the trees.", $"{mode}-retreat", settle: false);
            await AcknowledgeForgeDialogue("The Devon employee thanks you and offers a Great Ball.",
                $"{mode}-reward", settle: false);
            await AcknowledgeForgeDialogue("The employee says the Aqua group is pursuing another lead near Rustboro.",
                $"{mode}-rustboro", settle: false);
            await AcknowledgeForgeDialogue("The employee hurries away to report the theft attempt.", $"{mode}-departure");
            RequireCompleted();
            if (_session.WorldSnapshot.Position != scene || _session.Party.Active!.Pokemon.Experience <= beforeExperience ||
                _session.GameState.Inventory.Count(ItemId.GreatBall) != beforeBalls + 1 ||
                _session.GameState.Wallet.Money <= beforeMoney)
                throw new InvalidOperationException("The Aqua victory did not grant its reward or return control to the same tile.");
            await ForgeStep(Facing.Down);
            await ForgeStep(Facing.Up);
            if (events.IsActive || _session.GameState.Inventory.Count(ItemId.GreatBall) != beforeBalls + 1)
                throw new InvalidOperationException("The completed scene offered its reward twice.");
            await SaveForgeCampaignProof();
        }
        await CaptureForgeViewport($"{mode}-final");
        GD.Print($"FORGE_PLAYTEST PASS {mode}");
        _sourceSounds005?.PrepareProcessShutdown005();
        GetTree().Quit();

        ActorSnapshot? FindActor(string id) => _session.Actors.FirstOrDefault(actor => actor.LocalId == id && !actor.IsInvisible);
        bool UsesCampaignSprite(string id, string graphics) => _npcs.TryGetValue($"{woods}:{id}", out var node) &&
            node.Visible && _campaignActorDefinitions.TryGetValue(node, out var definition) && definition.GraphicsId == graphics;

        void RequireCompleted()
        {
            var state = _session.WorldSnapshot;
            if (state.Vars.GetValueOrDefault(stage) != 1 || !state.Flags.Contains(NativeWorldAdapter.FlagKey(reward)) ||
                !state.Flags.Contains($"FLAG_FORGE_TRAINER_legacy-route104:{grunt}") ||
                FindActor(employee) is not null || FindActor(grunt) is not null)
                throw new InvalidOperationException("The Aqua scene did not retain its flags or remove its actors.");
        }
    }
}
