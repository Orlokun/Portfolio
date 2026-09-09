namespace Orlo.Games;

/// <summary>
/// A 2D drawing surface that records a frame's draw calls instead of issuing them one at a time.
/// </summary>
/// <remarks>
/// Every JavaScript interop call carries real overhead, and a small game easily issues hundreds
/// of draw calls per frame — enough to dominate the frame budget if each one crossed the
/// boundary. So calls are encoded into a flat number buffer (an opcode followed by its
/// arguments) with strings held in a side table and referenced by index, and the host ships the
/// whole frame across in a single call. Buffers are reused between frames, so a steady-state
/// game allocates nothing to draw.
/// </remarks>
public sealed class Canvas2D
{
    private readonly List<double> _ops = new(1024);
    private readonly List<string> _strings = new(32);
    private readonly Dictionary<string, int> _stringIndex = new(32, StringComparer.Ordinal);

    /// <summary>Logical width of the surface, in CSS pixels.</summary>
    public double Width { get; internal set; }

    /// <summary>Logical height of the surface, in CSS pixels.</summary>
    public double Height { get; internal set; }

    internal List<double> Ops => _ops;
    internal List<string> Strings => _strings;

    internal void Reset()
    {
        _ops.Clear();
        _strings.Clear();
        _stringIndex.Clear();
    }

    // Opcodes. These are mirrored by the switch in orlo-games.js; keep the two in step.
    private enum Op
    {
        ClearRect = 0, FillStyle, StrokeStyle, LineWidth, FillRect, StrokeRect,
        BeginPath, MoveTo, LineTo, Arc, ClosePath, Fill, Stroke,
        Font, TextAlign, TextBaseline, FillText,
        Save, Restore, Translate, Rotate, Scale, GlobalAlpha, RoundRect,
    }

    private int Intern(string value)
    {
        if (_stringIndex.TryGetValue(value, out var existing)) return existing;
        var index = _strings.Count;
        _strings.Add(value);
        _stringIndex[value] = index;
        return index;
    }

    private void Emit(Op op) => _ops.Add((double)op);

    private void Emit(Op op, double a)
    {
        _ops.Add((double)op);
        _ops.Add(a);
    }

    private void Emit(Op op, double a, double b)
    {
        _ops.Add((double)op);
        _ops.Add(a);
        _ops.Add(b);
    }

    private void Emit(Op op, double a, double b, double c, double d)
    {
        _ops.Add((double)op);
        _ops.Add(a);
        _ops.Add(b);
        _ops.Add(c);
        _ops.Add(d);
    }

    /// <summary>Clears the whole surface.</summary>
    public void Clear() => Emit(Op.ClearRect, 0, 0, Width, Height);

    /// <summary>Fills the whole surface with the given CSS colour.</summary>
    public void Clear(string color)
    {
        FillStyle = color;
        FillRect(0, 0, Width, Height);
    }

    /// <summary>CSS colour or gradient string used by <see cref="Fill"/> and <see cref="FillRect"/>.</summary>
    public string FillStyle { set => Emit(Op.FillStyle, Intern(value)); }

    /// <summary>CSS colour string used by <see cref="Stroke"/> and <see cref="StrokeRect"/>.</summary>
    public string StrokeStyle { set => Emit(Op.StrokeStyle, Intern(value)); }

    public double LineWidth { set => Emit(Op.LineWidth, value); }

    /// <summary>CSS font shorthand, for example <c>"600 16px system-ui"</c>.</summary>
    public string Font { set => Emit(Op.Font, Intern(value)); }

    /// <summary>One of <c>start</c>, <c>end</c>, <c>left</c>, <c>right</c>, <c>center</c>.</summary>
    public string TextAlign { set => Emit(Op.TextAlign, Intern(value)); }

    /// <summary>One of <c>top</c>, <c>middle</c>, <c>alphabetic</c>, <c>bottom</c>.</summary>
    public string TextBaseline { set => Emit(Op.TextBaseline, Intern(value)); }

    /// <summary>Opacity applied to everything drawn afterwards, from 0 to 1.</summary>
    public double GlobalAlpha { set => Emit(Op.GlobalAlpha, value); }

    public void FillRect(double x, double y, double w, double h) => Emit(Op.FillRect, x, y, w, h);
    public void StrokeRect(double x, double y, double w, double h) => Emit(Op.StrokeRect, x, y, w, h);

    /// <summary>Adds a rounded rectangle to the current path.</summary>
    public void RoundRect(double x, double y, double w, double h, double radius)
    {
        _ops.Add((double)Op.RoundRect);
        _ops.Add(x);
        _ops.Add(y);
        _ops.Add(w);
        _ops.Add(h);
        _ops.Add(radius);
    }

    public void BeginPath() => Emit(Op.BeginPath);
    public void ClosePath() => Emit(Op.ClosePath);
    public void MoveTo(double x, double y) => Emit(Op.MoveTo, x, y);
    public void LineTo(double x, double y) => Emit(Op.LineTo, x, y);
    public void Fill() => Emit(Op.Fill);
    public void Stroke() => Emit(Op.Stroke);

    /// <summary>Adds an arc to the current path. Angles are in radians.</summary>
    public void Arc(double x, double y, double radius, double startAngle, double endAngle)
    {
        _ops.Add((double)Op.Arc);
        _ops.Add(x);
        _ops.Add(y);
        _ops.Add(radius);
        _ops.Add(startAngle);
        _ops.Add(endAngle);
    }

    /// <summary>Fills a circle, the shape small games reach for most often.</summary>
    public void FillCircle(double x, double y, double radius)
    {
        BeginPath();
        Arc(x, y, radius, 0, Math.PI * 2);
        Fill();
    }

    public void FillText(string text, double x, double y)
    {
        _ops.Add((double)Op.FillText);
        _ops.Add(Intern(text));
        _ops.Add(x);
        _ops.Add(y);
    }

    public void Save() => Emit(Op.Save);
    public void Restore() => Emit(Op.Restore);
    public void Translate(double x, double y) => Emit(Op.Translate, x, y);
    /// <summary>Rotates the surface about its origin, in radians.</summary>
    public void Rotate(double radians) => Emit(Op.Rotate, radians);
    public void Scale(double x, double y) => Emit(Op.Scale, x, y);
}
