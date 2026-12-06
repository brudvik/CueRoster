using CueRoster.Application.Messaging;
using CueRoster.Application.Playback;
using CueRoster.Application.Settings;

namespace CueRoster.Application.Outputs;

/// <summary>
/// The show outputs in use, read by the outputs for every signal. Loaded from
/// this computer's settings at start and replaced by <see cref="SetShowOutputs"/>.
/// </summary>
public sealed class ShowOutputConfig
{
    private volatile ShowOutputs _current;

    /// <summary>Creates the configuration from the saved settings.</summary>
    /// <param name="store">This computer's settings.</param>
    public ShowOutputConfig(IMachineSettingsStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _current = store.Load().Outputs.Clean();
    }

    /// <summary>Gets the outputs in use.</summary>
    public ShowOutputs Current => _current;

    /// <summary>Raised after the outputs changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Replaces the outputs.</summary>
    /// <param name="outputs">The new outputs, already tidied.</param>
    public void Set(ShowOutputs outputs)
    {
        _current = outputs;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Gets this computer's show outputs.</summary>
public sealed record GetShowOutputs : IQuery<ShowOutputs>;

/// <summary>Replaces this computer's show outputs and saves them.</summary>
/// <param name="Outputs">The outputs.</param>
public sealed record SetShowOutputs(ShowOutputs Outputs) : ICommand<Unit>;

/// <summary>Sends a test signal to one receiver (even one switched off), so its address can be checked.</summary>
/// <param name="Target">The receiver's identity.</param>
public sealed record TestShowOutput(Guid Target) : ICommand<Unit>;

/// <summary>
/// Sends a signal of a rehearsal to the outputs, as if the show played it,
/// so a lighting technician can check the cues without the hall's speakers.
/// </summary>
/// <param name="Signal">The signal.</param>
public sealed record SendRehearsalSignal(ShowSignal Signal) : ICommand<Unit>;

/// <summary>Gets the names of the MIDI ports this computer can send to.</summary>
public sealed record GetMidiPorts : IQuery<IReadOnlyList<string>>;

/// <summary>The MIDI ports of this computer.</summary>
public interface IMidiPortList
{
    /// <summary>Gets the names of the ports that can be sent to.</summary>
    /// <returns>The names; empty where MIDI is not supported.</returns>
    IReadOnlyList<string> Names();
}

/// <summary>Handles the show output commands and queries.</summary>
/// <param name="store">This computer's settings.</param>
/// <param name="config">The outputs in use.</param>
/// <param name="relay">Where signals go.</param>
/// <param name="midi">The MIDI ports.</param>
/// <param name="clock">The clock.</param>
public sealed class ShowOutputHandler(
    IMachineSettingsStore store, ShowOutputConfig config, ShowSignalRelay relay, IMidiPortList midi, TimeProvider clock) :
    IQueryHandler<GetShowOutputs, ShowOutputs>,
    ICommandHandler<SetShowOutputs, Unit>,
    ICommandHandler<TestShowOutput, Unit>,
    ICommandHandler<SendRehearsalSignal, Unit>,
    IQueryHandler<GetMidiPorts, IReadOnlyList<string>>
{
    /// <inheritdoc />
    public Task<ShowOutputs> HandleAsync(GetShowOutputs query, CancellationToken cancellationToken) => Task.FromResult(config.Current);

    /// <inheritdoc />
    public Task<Unit> HandleAsync(SetShowOutputs command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var outputs = command.Outputs.Clean();
        store.Save(store.Load() with { Outputs = outputs });
        config.Set(outputs);
        return Task.FromResult(Unit.Value);
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(TestShowOutput command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        relay.Publish(new ShowSignal(ShowSignalKind.Test, clock.GetLocalNow(), null, null, null, null, "CueRoster", "Test", "Test")
        {
            OnlyTarget = command.Target,
            Machine = Environment.MachineName,
        });
        return Task.FromResult(Unit.Value);
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(SendRehearsalSignal command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        relay.Publish(command.Signal with { IsRehearsal = true });
        return Task.FromResult(Unit.Value);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> HandleAsync(GetMidiPorts query, CancellationToken cancellationToken) => Task.FromResult(midi.Names());
}
