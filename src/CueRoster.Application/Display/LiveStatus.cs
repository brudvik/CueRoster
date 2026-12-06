namespace CueRoster.Application.Display;

/// <summary>
/// Shares hall screens between computers on the local network: a computer
/// that runs a zone announces what it shows, and hall screens on other
/// computers can follow it. Read-only: nothing received changes an event.
/// </summary>
/// <remarks>
/// Anyone on the network can send, so what is received is only ever shown
/// as text, and is size-limited and checked by the implementation.
/// </remarks>
public interface ILiveStatusChannel
{
    /// <summary>Gets the hall screens heard from other computers in the last few seconds.</summary>
    IReadOnlyList<ReceivedDisplay> Received { get; }

    /// <summary>Announces this computer's hall screen. Fails silently when there is no network.</summary>
    /// <param name="display">What the screen shows.</param>
    void Publish(HallDisplay display);

    /// <summary>Starts listening (counted: every call needs a <see cref="StopListening"/>).</summary>
    void Listen();

    /// <summary>Stops listening once every <see cref="Listen"/> has been matched.</summary>
    void StopListening();
}

/// <summary>A hall screen heard from another computer.</summary>
/// <param name="Sender">Identifies the running CueRoster that sent it (new each start).</param>
/// <param name="Display">What it shows.</param>
/// <param name="At">When it was heard.</param>
public sealed record ReceivedDisplay(Guid Sender, HallDisplay Display, DateTimeOffset At);
