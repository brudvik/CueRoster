using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// Planned times on the program page: the start time and changeover, break
// lengths, and the planned and expected start of every line.
public sealed partial class ProgramViewModel
{
    private string _scheduleText = string.Empty;
    private ScheduleView? _schedule;

    /// <summary>Gets the line under the heading, such as "Starts 10:00 · changeover 1:00 · ends about 12:40".</summary>
    public string ScheduleText
    {
        get => _scheduleText;
        private set => SetProperty(ref _scheduleText, value);
    }

    /// <summary>Gets the command that sets the start time and changeover of the zone shown.</summary>
    public RelayCommand SetScheduleCommand { get; private set; } = null!;

    /// <summary>Gets the command that sets how long the selected break lasts.</summary>
    public RelayCommand SetBreakLengthCommand { get; private set; } = null!;

    /// <summary>Reads the zone's times again, for example as the delay grows during the show.</summary>
    /// <returns>A task that completes when the times are shown.</returns>
    public async Task RefreshScheduleAsync()
    {
        _schedule = _zone is { } zone ? await Context.Query(new GetSchedule(zone)).ConfigureAwait(true) : null;
        foreach (var line in Lines)
        {
            line.ShowTimes(_schedule?.Find(line.Item));
        }

        ScheduleText = _schedule is { StartTime: { } start } s
            ? Localizer.Format("Program_ScheduleLine", TimeText.FormatClock(start), TimeText.Format(s.Changeover),
                s.ExpectedEnd is { } end ? TimeText.FormatClock(end) : "–")
            : Localizer.Get("Program_NoSchedule");
    }

    private void CreateScheduleCommands()
    {
        SetScheduleCommand = Command(SetScheduleAsync, () => _zone is not null);
        SetBreakLengthCommand = Command(SetBreakLengthAsync, () => _selectedLine is { IsBreak: true });
    }

    private async Task SetScheduleAsync()
    {
        var values = await Context.Ui.PromptAsync(
            Localizer.Get("Cmd_SetSchedule"),
            new InputField(Localizer.Get("Field_StartTime"),
                _schedule?.StartTime is { } start ? TimeText.FormatClock(start) : string.Empty, "10:00"),
            new InputField(Localizer.Get("Field_Changeover"), TimeText.Format(_schedule?.Changeover ?? TimeSpan.Zero), "m:ss"))
            .ConfigureAwait(true);
        if (values is null)
        {
            return;
        }

        if (!TimeText.TryParseClock(values[0], out var startTime) || !TimeText.TryParse(values[1], out var changeover))
        {
            await Context.Ui.ShowMessageAsync(Localizer.Get("Cmd_SetSchedule"), Localizer.Get("Error_InvalidClock"))
                .ConfigureAwait(true);
            return;
        }

        await Context.Send(new SetSchedule(_zone!.Value, startTime, changeover ?? TimeSpan.Zero)).ConfigureAwait(true);
    }

    private async Task SetBreakLengthAsync()
    {
        var line = _selectedLine!;
        var values = await Context.Ui.PromptAsync(
            Localizer.Get("Cmd_BreakLength"),
            new InputField(Localizer.Get("Field_BreakMinutes"),
                line.BreakDuration is { } length ? ((int)Math.Round(length.TotalMinutes)).ToString(System.Globalization.CultureInfo.CurrentCulture) : string.Empty,
                "15"))
            .ConfigureAwait(true);
        if (values is null)
        {
            return;
        }

        TimeSpan? duration = null;
        if (values[0].Length > 0)
        {
            if (!int.TryParse(values[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.CurrentCulture, out var minutes))
            {
                await Context.Ui.ShowMessageAsync(Localizer.Get("Cmd_BreakLength"), Localizer.Get("Error_InvalidMinutes"))
                    .ConfigureAwait(true);
                return;
            }

            duration = minutes == 0 ? null : TimeSpan.FromMinutes(minutes);
        }

        await Context.Send(new SetBreakDuration(_zone!.Value, line.Item, duration)).ConfigureAwait(true);
    }
}
