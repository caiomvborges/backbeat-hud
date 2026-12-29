using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Microsoft.Win32;

namespace BackBeatHud;

/// <summary>Escolha de um app do PC, com busca. O clique na linha já escolhe.</summary>
public partial class AppPickerWindow : BrandWindow
{
    private readonly Func<string, bool> _isListed;
    private ICollectionView? _view;

    /// <param name="title">Para que lista o app vai.</param>
    /// <param name="isListed">Diz se o executável já está na lista, para não oferecê-lo de novo.</param>
    public AppPickerWindow(string title, Func<string, bool> isListed)
    {
        InitializeComponent();
        Title = title;
        _isListed = isListed;

        Search.TextChanged += (_, _) => ApplyFilter();
        Browse.Click += (_, _) => BrowseFile();
        Apps.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(Apps, (DependencyObject)e.OriginalSource) is ListBoxItem { Content: AppEntry app }) Choose(app.FileName);
        };
        PreviewKeyDown += OnKey;
        Loaded += async (_, _) => await LoadAsync();
    }

    /// <summary>Executável escolhido, ou null se a janela foi fechada sem escolha.</summary>
    public string? SelectedFileName { get; private set; }

    private async Task LoadAsync()
    {
        Search.Focus();
        var apps = await Task.Run(AppCatalog.FindAll);

        _view = CollectionViewSource.GetDefaultView(apps.Where(app => !_isListed(app.FileName)).ToList());
        _view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(AppEntry.Group)));
        _view.Filter = item => Matches((AppEntry)item);
        Apps.ItemsSource = _view;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        if (_view is null) return;
        _view.Refresh();

        // Com busca, o primeiro resultado fica pronto para o Enter.
        Apps.SelectedIndex = Search.Text.Trim().Length > 0 && !_view.IsEmpty ? 0 : -1;
        if (Apps.SelectedItem is { } first) Apps.ScrollIntoView(first);

        Empty.Text = "Nenhum app com esse nome";
        Empty.Visibility = _view.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool Matches(AppEntry app)
    {
        var text = Search.Text.Trim();
        return Contains(app.DisplayName, text) || Contains(app.FileName, text);
    }

    private static bool Contains(string source, string text) =>
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(source, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    private void OnKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                Close();
                break;
            case Key.Enter when Keyboard.FocusedElement is not Button && Apps.SelectedItem is AppEntry app:
                Choose(app.FileName);
                break;
            case Key.Down when Search.IsKeyboardFocused && Apps.Items.Count > 0:
                // Da busca direto para a lista, sem precisar do Tab.
                Apps.SelectedIndex = Math.Min(Apps.SelectedIndex + 1, Apps.Items.Count - 1);
                Apps.ScrollIntoView(Apps.SelectedItem);
                Apps.UpdateLayout();
                (Apps.ItemContainerGenerator.ContainerFromIndex(Apps.SelectedIndex) as ListBoxItem)?.Focus();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void BrowseFile()
    {
        var dialog = new OpenFileDialog { Title = "Escolher app", Filter = "Apps (*.exe)|*.exe" };
        if (dialog.ShowDialog(this) == true) Choose(Path.GetFileName(dialog.FileName));
    }

    private void Choose(string fileName)
    {
        SelectedFileName = fileName;
        Close();
    }
}
