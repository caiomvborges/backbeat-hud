using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BackBeatHud;

/// <summary>Retângulo com o corte do logo: canto superior direito e canto inferior esquerdo.</summary>
public sealed class CutBorder : Decorator
{
    public static readonly DependencyProperty BackgroundProperty = Register<Brush?>(nameof(Background), null);
    public static readonly DependencyProperty StrokeProperty = Register<Brush?>(nameof(Stroke), null);
    public static readonly DependencyProperty StrokeThicknessProperty = Register(nameof(StrokeThickness), 1.0);
    public static readonly DependencyProperty IsDashedProperty = Register(nameof(IsDashed), false);
    public static readonly DependencyProperty CutProperty = Register(nameof(Cut), 10.0);
    public static readonly DependencyProperty PaddingProperty = DependencyProperty.Register(
        nameof(Padding), typeof(Thickness), typeof(CutBorder),
        new FrameworkPropertyMetadata(default(Thickness), FrameworkPropertyMetadataOptions.AffectsMeasure));

    public Brush? Background { get => (Brush?)GetValue(BackgroundProperty); set => SetValue(BackgroundProperty, value); }

    public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    public double StrokeThickness { get => (double)GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }

    public bool IsDashed { get => (bool)GetValue(IsDashedProperty); set => SetValue(IsDashedProperty, value); }

    public double Cut { get => (double)GetValue(CutProperty); set => SetValue(CutProperty, value); }

    public Thickness Padding { get => (Thickness)GetValue(PaddingProperty); set => SetValue(PaddingProperty, value); }

    protected override Size MeasureOverride(Size constraint)
    {
        var (width, height) = (Padding.Left + Padding.Right, Padding.Top + Padding.Bottom);
        if (Child is null) return new Size(width, height);

        Child.Measure(new Size(Math.Max(0, constraint.Width - width), Math.Max(0, constraint.Height - height)));
        return new Size(Child.DesiredSize.Width + width, Child.DesiredSize.Height + height);
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        Child?.Arrange(new Rect(Padding.Left, Padding.Top,
            Math.Max(0, arrangeSize.Width - Padding.Left - Padding.Right),
            Math.Max(0, arrangeSize.Height - Padding.Top - Padding.Bottom)));
        return arrangeSize;
    }

    protected override void OnRender(DrawingContext drawing)
    {
        // O traço fica todo dentro do limite do elemento.
        var inset = Stroke is null ? 0 : StrokeThickness / 2;
        var (right, bottom) = (ActualWidth - inset, ActualHeight - inset);
        if (right <= inset || bottom <= inset) return;

        var cut = Math.Min(Cut, Math.Min(right - inset, bottom - inset));
        var shape = new StreamGeometry();
        using (var context = shape.Open())
        {
            context.BeginFigure(new Point(inset, inset), isFilled: true, isClosed: true);
            context.PolyLineTo(
            [
                new Point(right - cut, inset), new Point(right, inset + cut), new Point(right, bottom),
                new Point(inset + cut, bottom), new Point(inset, bottom - cut),
            ], isStroked: true, isSmoothJoin: false);
        }

        shape.Freeze();
        var pen = Stroke is null ? null : new Pen(Stroke, StrokeThickness) { DashStyle = IsDashed ? new DashStyle([4, 3], 0) : DashStyles.Solid };
        drawing.DrawGeometry(Background, pen, shape);
    }

    private static DependencyProperty Register<T>(string name, T value) => DependencyProperty.Register(
        name, typeof(T), typeof(CutBorder), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));
}
