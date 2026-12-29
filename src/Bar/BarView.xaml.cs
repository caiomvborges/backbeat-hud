using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BackBeatHud;

/// <summary>Desenho da barra, igual no jogo e na pré-visualização.</summary>
public partial class BarView : UserControl
{
    public BarView() => InitializeComponent();

    public void SetModel(BarModel model) => Items.ItemsSource = model.Items;

    public void Apply(Settings settings)
    {
        Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(settings.Color));
        FontSize = settings.FontSize;

        HorizontalAlignment = settings.Position switch
        {
            BarPosition.TopLeft or BarPosition.BottomLeft => HorizontalAlignment.Left,
            BarPosition.TopRight or BarPosition.BottomRight => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center,
        };
        VerticalAlignment = settings.Position < BarPosition.BottomLeft ? VerticalAlignment.Top : VerticalAlignment.Bottom;

        var panel = new FrameworkElementFactory(typeof(StackPanel));
        panel.SetValue(StackPanel.OrientationProperty,
            settings.Style == BarStyle.Simple ? Orientation.Horizontal : Orientation.Vertical);
        Items.ItemsPanel = new ItemsPanelTemplate(panel);

        // Em camadas, cada linha encosta no mesmo lado da tela que a barra.
        var container = new Style(typeof(ContentPresenter));
        container.Setters.Add(new Setter(HorizontalAlignmentProperty, HorizontalAlignment));
        Items.ItemContainerStyle = container;
    }
}
