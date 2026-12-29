using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace BackBeatHud;

/// <summary>Um item da barra: rótulo, valor e, opcionalmente, um segundo valor após o divisor.</summary>
public sealed class BarItem(BarItemKind kind, string label) : INotifyPropertyChanged
{
    private string _value = "";
    private string? _detail;
    private bool _enabled = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    public BarItemKind Kind { get; } = kind;

    public string Label { get; } = label;

    /// <summary>Vazio oculta o item inteiro.</summary>
    public string Value
    {
        get => _value;
        set => Set(ref _value, value);
    }

    /// <summary>Null oculta o divisor e o segundo valor.</summary>
    public string? Detail
    {
        get => _detail;
        set => Set(ref _detail, value);
    }

    /// <summary>Escolha do usuário na configuração.</summary>
    public bool Enabled
    {
        get => _enabled;
        set => Set(ref _enabled, value);
    }

    public bool IsVisible => _enabled && _value.Length > 0;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        var wasVisible = IsVisible;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        if (IsVisible != wasVisible) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsVisible)));
    }
}
