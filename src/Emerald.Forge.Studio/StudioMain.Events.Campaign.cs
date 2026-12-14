using Emerald.Battle;
using Emerald.Content;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private void BuildCampaignBattle(int index, CampaignBattleAction battle)
    {
        var trainers = SourceTrainerParties099.Symbols.Select(symbol => (symbol, symbol)).ToArray();
        EventChoice("Campaign trainer", trainers, battle.Trainer,
            value => UpdateEventAction<CampaignBattleAction>(index, action => action with { Trainer = value }));
        EventText("Defeat dialogue ID", battle.Defeat,
            value => UpdateEventAction<CampaignBattleAction>(index, action => action with { Defeat = value }));
    }

    private void BuildJumpLedge(int index, JumpLedgeAction jump)
    {
        var actor = EventActorPicker(jump.Actor, "JumpActor");
        actor.ItemSelected += selected =>
        {
            string id = actor.GetItemText((int)selected);
            UpdateEventAction<JumpLedgeAction>(index, action => action with
                { Actor = id, TurnPlayerAfterTicks = id == "PLAYER" ? null : action.TurnPlayerAfterTicks });
            ShowEventActionForm(index);
        };
        AddField(_eventProperties, "Actor", actor);
        EventChoice("Jump direction", Enum.GetValues<NativeFacing>().Select(value => (value, Tr(value.ToString()))).ToArray(),
            jump.Direction, value => UpdateEventAction<JumpLedgeAction>(index, action => action with { Direction = value }));
        if (jump.Actor == "PLAYER") return;
        EventBoolean("Turn player during jump", jump.TurnPlayerAfterTicks.HasValue, enabled =>
        {
            UpdateEventAction<JumpLedgeAction>(index, action => action with { TurnPlayerAfterTicks = enabled ? (ushort)0 : null });
            ShowEventActionForm(index);
        });
        if (jump.TurnPlayerAfterTicks is { } ticks)
            EventNumber("Delay (ticks)", ticks, 0, value => UpdateEventAction<JumpLedgeAction>(index,
                action => action with { TurnPlayerAfterTicks = value }), WaitAction.MaxTicks);
    }

    private void BuildMusicPersistence(int index, SceneMusicAction music) =>
        EventBoolean("Update music after battle (empty track restores the map)", music.Persist,
            value => UpdateEventAction<SceneMusicAction>(index, action => action with { Persist = value }));

    private void BuildStarterChoice(int index, IfVariableAction check) =>
        EventChoice<ushort>("Starter", [(0, "Treecko"), (1, "Torchic"), (2, "Mudkip")], check.Value,
            value => UpdateEventAction<IfVariableAction>(index, action => action with { Value = value }));
}
