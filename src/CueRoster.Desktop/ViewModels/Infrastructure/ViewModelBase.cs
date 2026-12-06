using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace CueRoster.Desktop.ViewModels.Infrastructure;

/// <summary>
/// Base for view models: raises <see cref="PropertyChanged"/> so bindings
/// update. Our own instead of an MVVM library, because this is all we need.
/// </summary>
public abstract class ViewModelBase : INotifyPropertyChanged
{
    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Sets a backing field and notifies bindings when the value changed.</summary>
    /// <typeparam name="T">The property type.</typeparam>
    /// <param name="field">The backing field.</param>
    /// <param name="value">The new value.</param>
    /// <param name="propertyName">Filled in by the compiler.</param>
    /// <returns><see langword="true"/> when the value changed.</returns>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    /// <summary>Notifies bindings that a property changed.</summary>
    /// <param name="propertyName">The property, or <see langword="null"/> for all.</param>
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
