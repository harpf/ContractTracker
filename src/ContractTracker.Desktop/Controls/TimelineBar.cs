using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ContractTracker.Desktop.Controls;

/// <summary>
/// Zeichnet die Restlaufzeit eines Vertrags als Balken. Positionen sind Anteile des
/// Ausschnitts (0 = heute, 1 = Ende des Ausschnitts). Der Status steht zusätzlich als Text
/// neben dem Balken; die Farbe allein trägt keine Information.
/// </summary>
public sealed class TimelineBar : Control
{
    public static readonly StyledProperty<double> BarStartProperty =
        AvaloniaProperty.Register<TimelineBar, double>(nameof(BarStart));

    public static readonly StyledProperty<double> BarEndProperty =
        AvaloniaProperty.Register<TimelineBar, double>(nameof(BarEnd));

    public static readonly StyledProperty<bool> ContinuesProperty =
        AvaloniaProperty.Register<TimelineBar, bool>(nameof(Continues));

    public static readonly StyledProperty<bool> IsOpenEndedProperty =
        AvaloniaProperty.Register<TimelineBar, bool>(nameof(IsOpenEnded));

    public static readonly StyledProperty<double?> NoticeMarkerProperty =
        AvaloniaProperty.Register<TimelineBar, double?>(nameof(NoticeMarker));

    public static readonly StyledProperty<IBrush?> BarBrushProperty =
        AvaloniaProperty.Register<TimelineBar, IBrush?>(nameof(BarBrush));

    public static readonly StyledProperty<IReadOnlyList<double>?> GridLinesProperty =
        AvaloniaProperty.Register<TimelineBar, IReadOnlyList<double>?>(nameof(GridLines));

    private static readonly IBrush TrackBrush = new SolidColorBrush(Color.Parse("#EEF2F1"));
    private static readonly IPen GridPen = new Pen(new SolidColorBrush(Color.Parse("#E1E6E4")), 1);
    private static readonly IPen NoticePen = new Pen(new SolidColorBrush(Color.Parse("#B23A2E")), 2);
    private static readonly IBrush NoticeBrush = new SolidColorBrush(Color.Parse("#B23A2E"));

    static TimelineBar()
    {
        AffectsRender<TimelineBar>(
            BarStartProperty, BarEndProperty, ContinuesProperty, IsOpenEndedProperty,
            NoticeMarkerProperty, BarBrushProperty, GridLinesProperty);
    }

    public double BarStart { get => GetValue(BarStartProperty); set => SetValue(BarStartProperty, value); }
    public double BarEnd { get => GetValue(BarEndProperty); set => SetValue(BarEndProperty, value); }
    public bool Continues { get => GetValue(ContinuesProperty); set => SetValue(ContinuesProperty, value); }
    public bool IsOpenEnded { get => GetValue(IsOpenEndedProperty); set => SetValue(IsOpenEndedProperty, value); }
    public double? NoticeMarker { get => GetValue(NoticeMarkerProperty); set => SetValue(NoticeMarkerProperty, value); }
    public IBrush? BarBrush { get => GetValue(BarBrushProperty); set => SetValue(BarBrushProperty, value); }
    public IReadOnlyList<double>? GridLines { get => GetValue(GridLinesProperty); set => SetValue(GridLinesProperty, value); }

    protected override Size MeasureOverride(Size availableSize) => new(0, 26);

    public override void Render(DrawingContext context)
    {
        var width = Bounds.Width;
        var height = Bounds.Height;
        const double barHeight = 12;
        var top = (height - barHeight) / 2;

        if (GridLines is { } lines)
        {
            foreach (var line in lines)
            {
                var x = line * width;
                context.DrawLine(GridPen, new Point(x, 0), new Point(x, height));
            }
        }

        context.FillRectangle(TrackBrush, new Rect(0, top, width, barHeight), 6);

        var start = BarStart * width;
        var end = BarEnd * width;
        if (end > start)
        {
            var brush = BarBrush ?? Brushes.SlateGray;
            using (context.PushOpacity(IsOpenEnded ? 0.35 : 1))
            {
                context.FillRectangle(brush, new Rect(start, top, end - start, barHeight), 6);
            }

            if (Continues)
            {
                // Pfeilspitze: läuft über den Ausschnitt hinaus.
                var arrow = new StreamGeometry();
                using (var geometry = arrow.Open())
                {
                    geometry.BeginFigure(new Point(width - 10, top - 3), true);
                    geometry.LineTo(new Point(width, top + barHeight / 2));
                    geometry.LineTo(new Point(width - 10, top + barHeight + 3));
                    geometry.EndFigure(true);
                }

                context.DrawGeometry(brush, null, arrow);
            }
        }

        if (NoticeMarker is { } marker)
        {
            var x = marker * width;
            context.DrawLine(NoticePen, new Point(x, 1), new Point(x, height - 1));
            context.DrawEllipse(NoticeBrush, null, new Point(x, 3), 3, 3);
        }
    }
}
