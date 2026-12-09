using System;
using Godot;

namespace EmberDown.Dungeon;

/// <summary>
/// 借鉴《土豆兄弟 (Brotato)》地面红叉 X 预警升级的哥特暗红裂土法阵：
/// - 刷怪前 0.85 秒先在目标落点闪现收缩脉冲法阵 + 震动火星，杜绝屏外/贴脸突然糊脸；
/// - 倒计时结束时触发回调（含踩中自动安全挪位校验）。
/// </summary>
public partial class SpawnTelegraph : Node2D
{
    private float _duration;
    private float _elapsed;
    private Color _color;
    private Action<Vector2> _onTrigger;
    private bool _triggered;

    public void Initialize(Vector2 pos, float duration, Color color, Action<Vector2> onTrigger)
    {
        GlobalPosition = pos;
        _duration = MathF.Max(0.25f, duration);
        _color = color;
        _onTrigger = onTrigger;
        ZIndex = -10;
    }

    public override void _Process(double delta)
    {
        if (_triggered) return;

        _elapsed += (float)delta;
        QueueRedraw();

        if (_elapsed >= _duration)
        {
            _triggered = true;
            _onTrigger?.Invoke(GlobalPosition);
            QueueFree();
        }
    }

    public override void _Draw()
    {
        float t = Mathf.Clamp(_elapsed / _duration, 0f, 1f);
        float pulse = 0.65f + 0.35f * MathF.Sin(t * MathF.PI * 5f);

        // 外收缩椭圆（2.5D 透视比例）
        float outerR = Mathf.Lerp(22f, 11f, t);
        DrawEllipseOutline(outerR, outerR * 0.44f, new Color(_color.R, _color.G, _color.B, 0.35f + 0.55f * t), 1.6f);

        // 内核暗红裂纹十字 X（致敬 Brotato 标志性红叉，一眼可读！）
        float cross = Mathf.Lerp(5f, 10f, t);
        var coreCol = new Color(1f, 0.36f + 0.32f * t, 0.24f, (0.55f + 0.45f * t) * pulse);
        DrawLine(new Vector2(-cross, -cross * 0.44f), new Vector2(cross, cross * 0.44f), coreCol, 1.8f);
        DrawLine(new Vector2(cross, -cross * 0.44f), new Vector2(-cross, cross * 0.44f), coreCol, 1.8f);

        // 升腾预警微火星
        float sparkY = -t * 16f;
        DrawRect(new Rect2(-1f, sparkY - 1f, 2f, 2f), new Color("#ffd166", (1f - t) * 0.9f));
    }

    private void DrawEllipseOutline(float rx, float ry, Color col, float width)
    {
        const int segs = 20;
        Vector2 prev = new(rx, 0f);
        for (int i = 1; i <= segs; i++)
        {
            float ang = i * MathF.Tau / segs;
            Vector2 next = new(MathF.Cos(ang) * rx, MathF.Sin(ang) * ry);
            DrawLine(prev, next, col, width);
            prev = next;
        }
    }
}
