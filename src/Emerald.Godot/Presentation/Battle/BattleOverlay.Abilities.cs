using Emerald.Application;
using Godot;

public partial class BattleOverlay
{
    private SourceMenuArt? _abilityText;
    private Texture2D? _abilityPanel;
    private void DrawAbilityPopups()
    {
        if (Visual?.AbilityPopups is not { } views) return;
        _abilityText ??= new();
        _abilityPanel ??= GD.Load<Texture2D>(SourceAbilityPopup.Resource)
            ?? throw new InvalidDataException("Missing source ability popup graphic.");
        foreach (var view in views)
        {
            var frame = SourceAbilityPopup.At(view.Actor, view.Tick);
            if (!frame.Visible) continue;
            var source = SourceAbilityPopup.Source;
            var rect = new Rect2(frame.X, frame.Y, 128, 32);
            DrawTexture(_abilityPanel, rect.Position);
            string name = SourceAbilityPopup.Possessive(view.Name);
            string Font(string text)
            {
                foreach (string font in new[] { "small", "small_narrow" })
                    if (_abilityText.Measure(text, font) <= 80) return font;
                return "small_narrower";
            }
            Color Color(int index)
            {
                var c = source.GetProperty("Colors")[index];
                return new(c[0].GetInt32() / 255f, c[1].GetInt32() / 255f, c[2].GetInt32() / 255f);
            }
            int x = frame.X + ((view.Actor & 1) == 0 ? 16 : 8);
            var nameFont = Font(name);
            var abilityFont = Font(view.Ability);
            // Two source 64x32 OBJ halves form one 128x32 text surface. Clip at
            // that surface; Canvas clips naturally again at the 240x160 screen.
            _abilityText.Text(this, name, x, frame.Y, nameFont, Color(7), Color(1), rect, sprite: true);
            _abilityText.Text(this, view.Ability, x, frame.Y + 12, abilityFont, Color(9), Color(1), rect, sprite: true);
            _geometry.Add(new { kind = "abilityPopup106", view.Actor, view.Sequence, view.Tick,
                frame.X, frame.Y, Width = 128, Height = 32, Name = name, view.Ability,
                NameFont = nameFont, AbilityFont = abilityFont, TextX = x });
        }
    }
}
