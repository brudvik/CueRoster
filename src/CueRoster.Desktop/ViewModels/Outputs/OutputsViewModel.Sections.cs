using CueRoster.Desktop.Localization;

namespace CueRoster.Desktop.ViewModels.Outputs;

// The window's tabs (network, MIDI, timecode, log), each with a line in the
// side menu that says how it stands, so the operator sees at a glance what
// is set up without opening every tab.
public sealed partial class OutputsViewModel
{
    private int _section;

    /// <summary>Gets or sets the tab shown: 0 network (OSC), 1 MIDI, 2 timecode, 3 the signal log.</summary>
    public int Section
    {
        get => _section;
        set => SetProperty(ref _section, Math.Clamp(value, 0, 3));
    }

    /// <summary>Gets how the network receivers stand, such as "2 · 1 in use".</summary>
    public string OscSummary => Summary(Osc.Count, Osc.Count(r => r.Enabled));

    /// <summary>Gets how the MIDI receivers stand, or that this computer has no MIDI ports.</summary>
    public string MidiSummary => Midi.Count == 0 && !HasMidiPorts ? Localizer.Get("Outputs_SummaryNoPorts") : Summary(Midi.Count, Midi.Count(r => r.Enabled));

    /// <summary>Gets whether timecode is on and at what rate.</summary>
    public string LtcSummary => LtcEnabled ? Localizer.Format("Outputs_LtcOnSummary", FrameRates[LtcFpsIndex]) : Localizer.Get("Outputs_LtcOff");

    /// <summary>Gets how many signals the log holds.</summary>
    public string LogSummary => Signals.Count == 0 ? Localizer.Get("Outputs_SummaryNone") : Localizer.Format("Outputs_LogSummary", Signals.Count);

    /// <summary>Gets whether any receiver is switched on, or timecode is (shown as a green dot).</summary>
    public bool AnyInUse => Osc.Any(r => r.Enabled) || Midi.Any(r => r.Enabled) || LtcEnabled;

    private static string Summary(int count, int inUse) =>
        count == 0 ? Localizer.Get("Outputs_SummaryNone") : Localizer.Format("Outputs_SummaryCount", count, inUse);

    private void RaiseSummaries()
    {
        foreach (var name in new[] { nameof(OscSummary), nameof(MidiSummary), nameof(LtcSummary), nameof(LogSummary), nameof(AnyInUse) })
        {
            OnPropertyChanged(name);
        }
    }
}
