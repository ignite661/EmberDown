using EmberDown.UI;
using Godot;

namespace EmberDown.Combat;

public partial class FloatingText : Node2D
{
    private Label _label;
    private float _elapsed;
    private float _lifetime = 0.65f;
    private Vector2 _velocity;
    private bool _burstPop;

    public static void Spawn(Node parent, Vector2 worldPos, string text, Color color, int fontSize = 10, bool burstPop = false)
    {
        var ft = new FloatingText();
        ft.GlobalPosition = worldPos;
        ft.Setup(text, color, fontSize, burstPop);
        parent.AddChild(ft);
    }

    private void Setup(string text, Color color, int fontSize, bool burstPop)
    {
        ZIndex = 110;
        _burstPop = burstPop;
        _lifetime = burstPop ? 0.78f : 0.65f;
        _velocity = new Vector2((float)GD.RandRange(-16.0, 16.0), burstPop ? -54f : -42f);

        _label = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            Position = new Vector2(-48, -12),
            Size = new Vector2(96, 24)
        };
        GothicUiTheme.StyleLabel(_label, fontSize, color, burstPop ? 3 : 2);
        AddChild(_label);

        if (burstPop)
            Scale = new Vector2(1.55f, 1.55f);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _elapsed += dt;
        Position += _velocity * dt;
        _velocity.Y += (_burstPop ? 72f : 55f) * dt;

        if (_burstPop && _elapsed < 0.16f)
        {
            float p = _elapsed / 0.16f;
            float s = Mathf.Lerp(1.55f, 1.0f, p);
            Scale = new Vector2(s, s);
        }

        float t = _elapsed / _lifetime;
        Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(1.35f - t * 1.35f, 0f, 1f));
        if (_elapsed >= _lifetime)
            QueueFree();
    }
}
