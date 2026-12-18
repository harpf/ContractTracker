using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ContractTracker.Desktop.Controls;

public sealed record TimelineAxisLabel(double Position, string Text);

/// <summary>Beschriftete Zeitachse für <see cref="TimelineBar"/>.</summary>
public sealed class TimelineAxis : Control
{
    public static readonly StyledProperty<IReadOnlyList<TimelineAxisLabel>?> LabelsProperty =
        AvaloniaProperty.Register<TimelineAxis, IReadOnlyList<TimelineAxisLabel>?>(nameof(Labels));

    private static readonly IBrush TextBrush = new SolidColorBrush(Color.Parse("#667472"));
    private static readonly IPen TickPen = new Pen(new SolidColorBrush(Color.Parse("#C9D2CF")), 1);
    private static readonly Typeface Typeface = new(FontFamily.Default);

    static TimelineAxis()
    {
        AffectsRender<TimelineAxis>(LabelsProperty);
    }

    public IReadOnlyList<TimelineAxisLabel>? Labels { get => GetValue(LabelsProperty); set => SetValue(LabelsProperty, value); }

    protected override Size MeasureOverride(Size availableSize) => new(0, 22);

    public override void Render(DrawingContext context)
    {
        var width = Bounds.Width;
        var height = Bounds.Height;
        context.DrawLine(TickPen, new Point(0, height - 1), new Point(width, height - 1));

        if (Labels is null)
        {
            return;
        }

        foreach (var label in Labels)
        {
            var x = label.Position * width;
            context.DrawLine(TickPen, new Point(x, height - 6), new Point(x, height - 1));

            var text = new FormattedText(label.Text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface, 11, TextBrush);
            var left = label.Position <= 0 ? 0 : x - text.Width / 2;
            left = System.Math.Clamp(left, 0, System.Math.Max(0, width - text.Width));
            context.DrawText(text, new Point(left, 0));
        }
    }
}
