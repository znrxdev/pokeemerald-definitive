using Emerald.Application;
using Godot;

public partial class BattleOverlay066
{
    private SourceMenuArt001? _abilityText106;
    private Texture2D? _abilityPanel106;
    private void DrawAbilityPopups106()
    {
        if (Visual003?.AbilityPopups106 is not { } views) return;
        _abilityText106 ??= new();
        _abilityPanel106 ??= GD.Load<Texture2D>(SourceAbilityPopup106.Resource)
            ?? throw new InvalidDataException("Missing source ability popup graphic.");
        foreach (var view in views)
        {
            var frame = SourceAbilityPopup106.At(view.Actor, view.Tick);
            if (!frame.Visible) continue;
            var source = SourceAbilityPopup106.Source;
            var rect = new Rect2(frame.X, frame.Y, 128, 32);
            DrawTexture(_abilityPanel106, rect.Position);
            string name = SourceAbilityPopup106.Possessive(view.Name);
            string Font(string text)
            {
                foreach (string font in new[] { "small", "small_narrow" })
                    if (_abilityText106.Measure(text, font) <= 80) return font;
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
            _abilityText106.Text(this, name, x, frame.Y, nameFont, Color(7), Color(1), rect, sprite: true);
            _abilityText106.Text(this, view.Ability, x, frame.Y + 12, abilityFont, Color(9), Color(1), rect, sprite: true);
            _geometry.Add(new { kind = "abilityPopup106", view.Actor, view.Sequence, view.Tick,
                frame.X, frame.Y, Width = 128, Height = 32, Name = name, view.Ability,
                NameFont = nameFont, AbilityFont = abilityFont, TextX = x });
        }
    }
}
