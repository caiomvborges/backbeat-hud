using System.Windows;
using System.Windows.Input;

namespace BackBeatHud;

/// <summary>Janela com a moldura do BackBeat no lugar da do Windows. O desenho está no estilo Frame, em Theme.xaml.</summary>
public class BrandWindow : Window
{
    private const double HeaderHeight = 64;

    public BrandWindow()
    {
        CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand, (_, _) => Close()));
        CommandBindings.Add(new CommandBinding(SystemCommands.MinimizeWindowCommand, (_, _) => WindowState = WindowState.Minimized));
    }

    // Botões e abas do cabeçalho já tratam o próprio clique, que não chega aqui.
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (!e.Handled && e.ButtonState == MouseButtonState.Pressed && e.GetPosition(this).Y < HeaderHeight) DragMove();
    }
}
