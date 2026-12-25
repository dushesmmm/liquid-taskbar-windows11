namespace WindowsBar.Graphics;

/// <summary>Пружина для ширины островков: её нельзя отдать DWM, от ширины зависит линза.</summary>
sealed class Spring(float value)
{
    const float Stiffness = 520, Damping = 38;
    float velocity;

    public float Value { get; private set; } = value;
    public float Target { get; set; } = value;
    public bool Moving => Value != Target;

    /// <summary>Отпустить из этой точки к цели.</summary>
    public void From(float value) => (Value, velocity) = (value, 0);

    public void Jump() => (Value, velocity) = (Target, 0);

    public void Step(float dt)
    {
        if (!Motion.Enabled) { (Value, velocity) = (Target, 0); return; }
        for (var left = Math.Min(dt, 0.05f); left > 0; left -= 0.004f) // мелкий шаг, чтобы не разболтало
        {
            var h = Math.Min(left, 0.004f);
            velocity += ((Target - Value) * Stiffness - velocity * Damping) * h;
            Value += velocity * h;
        }
        if (MathF.Abs(Target - Value) < 0.1f && MathF.Abs(velocity) < 2) (Value, velocity) = (Target, 0);
    }
}
