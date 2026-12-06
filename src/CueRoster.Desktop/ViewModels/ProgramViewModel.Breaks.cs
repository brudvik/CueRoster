using CueRoster.Application.Scheduling;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// Breaks in the program. A new break asks for its length at once, so the
// planned times after it are right without a second step.
public sealed partial class ProgramViewModel
{
    /// <summary>The changeover offered for a zone's first plan.</summary>
    public static readonly TimeSpan DefaultChangeover = TimeSpan.FromMinutes(2);

    private const string DefaultBreakMinutes = "15";

    /// <summary>A length typed in minutes: <see langword="null"/> when none was typed or it was 0.</summary>
    /// <param name="Length">The length.</param>
    private sealed record Minutes(TimeSpan? Length);

    private async Task AddBreakAsync()
    {
        var values = await Context.Ui.PromptAsync(
            Localizer.Get("Cmd_AddBreak"),
            new InputField(Localizer.Get("Field_Label"), Localizer.Get("Program_BreakDefault")),
            new InputField(Localizer.Get("Field_BreakMinutes"), DefaultBreakMinutes, DefaultBreakMinutes)).ConfigureAwait(true);
        if (values is null || await ParseMinutesAsync(values[1], "Cmd_AddBreak").ConfigureAwait(true) is not { } length)
        {
            return;
        }

        // After the selected line, which is where the operator is looking;
        // at the end when nothing is selected.
        int? index = _selectedLine is null ? null : IndexOfSelected + 1;
        var zone = _zone!.Value;
        var item = await Context.Send(new AddBreak(zone, values[0], index)).ConfigureAwait(true);
        if (length.Length is { } duration)
        {
            await Context.Send(new SetBreakDuration(zone, item, duration)).ConfigureAwait(true);
        }

        await RefreshAsync(true).ConfigureAwait(true);
        SelectedLine = Lines.FirstOrDefault(l => l.Item == item);
    }

    /// <summary>Reads whole minutes; tells the operator and gives <see langword="null"/> when they are not a number.</summary>
    private async Task<Minutes?> ParseMinutesAsync(string text, string titleKey)
    {
        if (text.Length == 0)
        {
            return new Minutes(null);
        }

        if (!int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.CurrentCulture, out var minutes))
        {
            await Context.Ui.ShowMessageAsync(Localizer.Get(titleKey), Localizer.Get("Error_InvalidMinutes")).ConfigureAwait(true);
            return null;
        }

        return new Minutes(minutes == 0 ? null : TimeSpan.FromMinutes(minutes));
    }
}
