using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace CueRoster.Audio.Midi;

/// <summary>
/// MIDI on macOS through CoreMIDI, which every Mac has: one client for the
/// app, an output port per receiver, and each message sent as a packet list
/// to the destination with the receiver's name (as Audio MIDI Setup shows it).
/// Only the entry points are marked for macOS: building a packet list is
/// plain bytes, tested on every system.
/// </summary>
internal sealed unsafe partial class MacMidi : IMidiPort
{
    // A packet list with one packet: the packet count (4 bytes), the time
    // stamp (8) and the length (2), then the bytes. CoreMIDI packs it to 4.
    private const int PacketHeader = 14;

    // MSC messages are a few dozen bytes; CoreMIDI takes up to 64 KB in one list.
    private const int MaxMessage = 1024;

    private static readonly Lock ClientGate = new();
    private static readonly Lazy<(IntPtr DisplayName, IntPtr Name)> Properties = new(LoadProperties);
    private static uint _client;

    private readonly uint _port;
    private readonly uint _destination;

    private MacMidi(uint port, uint destination) => (_port, _destination) = (port, destination);

    /// <summary>Gets the names of the MIDI destinations.</summary>
    /// <returns>The names, in CoreMIDI's order.</returns>
    [SupportedOSPlatform("macos")]
    public static IReadOnlyList<string> Names() => [.. Destinations().Select(d => d.Name)];

    /// <summary>Opens a destination by its name.</summary>
    /// <param name="name">A name from <see cref="Names"/>.</param>
    /// <returns>The port, or <see langword="null"/> when it is gone.</returns>
    [SupportedOSPlatform("macos")]
    public static IMidiPort? Open(string name)
    {
        var destination = Destinations().FirstOrDefault(d => d.Name == name).Endpoint;
        if (destination == 0 || Client() is not { } client)
        {
            return null;
        }

        var portName = CreateString("CueRoster");
        try
        {
            return CoreMidi.MIDIOutputPortCreate(client, portName, out var port) == 0 ? new MacMidi(port, destination) : null;
        }
        finally
        {
            CoreFoundation.CFRelease(portName);
        }
    }

    /// <inheritdoc />
    public void Send(byte[] message)
    {
        // An error (such as an unplugged interface) becomes an IOException, so the port is opened again.
        var list = PacketList(message);
        int result;
        fixed (byte* packets = list)
        {
            result = CoreMidi.MIDISend(_port, _destination, packets);
        }

        if (result != 0)
        {
            throw new IOException($"MIDI error {result}.");
        }
    }

    /// <summary>
    /// A MIDIPacketList holding <paramref name="message"/> as its one packet,
    /// sent at once (time stamp 0). An array's data is 8-byte aligned, as
    /// CoreMIDI expects of the list.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The list's bytes.</returns>
    internal static byte[] PacketList(byte[] message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.Length is 0 or > MaxMessage)
        {
            throw new ArgumentException($"A MIDI message of {message.Length} bytes cannot be sent.", nameof(message));
        }

        var list = new byte[PacketHeader + message.Length];
        BitConverter.TryWriteBytes(list.AsSpan(0, 4), 1u);                       // one packet; the time stamp stays 0
        BitConverter.TryWriteBytes(list.AsSpan(12, 2), (ushort)message.Length);
        message.CopyTo(list, PacketHeader);
        return list;
    }

    /// <inheritdoc />
    public void Dispose() => _ = CoreMidi.MIDIPortDispose(_port);

    /// <summary>The app's CoreMIDI client, made on first use and kept for the life of the process.</summary>
    private static uint? Client()
    {
        lock (ClientGate)
        {
            if (_client == 0)
            {
                var name = CreateString("CueRoster");
                try
                {
                    _ = CoreMidi.MIDIClientCreate(name, IntPtr.Zero, IntPtr.Zero, out _client);
                }
                finally
                {
                    CoreFoundation.CFRelease(name);
                }
            }

            return _client == 0 ? null : _client;
        }
    }

    private static List<(uint Endpoint, string Name)> Destinations()
    {
        var destinations = new List<(uint, string)>();
        var count = (int)Math.Min(CoreMidi.MIDIGetNumberOfDestinations(), 1024);
        for (var i = 0; i < count; i++)
        {
            var endpoint = CoreMidi.MIDIGetDestination((nuint)i);
            if (endpoint != 0 && NameOf(endpoint) is { } name)
            {
                destinations.Add((endpoint, name));
            }
        }

        return destinations;
    }

    /// <summary>The name the user knows: the display name (device and port), or the plain name.</summary>
    private static string? NameOf(uint endpoint)
    {
        foreach (var property in new[] { Properties.Value.DisplayName, Properties.Value.Name })
        {
            if (property != IntPtr.Zero && CoreMidi.MIDIObjectGetStringProperty(endpoint, property, out var text) == 0 && text != IntPtr.Zero)
            {
                try
                {
                    return ReadString(text);
                }
                finally
                {
                    CoreFoundation.CFRelease(text);
                }
            }
        }

        return null;
    }

    /// <summary>The property keys are constants exported by CoreMIDI, so they are read from the library.</summary>
    private static (IntPtr DisplayName, IntPtr Name) LoadProperties()
    {
        var library = NativeLibrary.Load(CoreMidi.Library);
        return (Read("kMIDIPropertyDisplayName"), Read("kMIDIPropertyName"));

        IntPtr Read(string symbol) => NativeLibrary.TryGetExport(library, symbol, out var address) ? *(IntPtr*)address : IntPtr.Zero;
    }

    private static IntPtr CreateString(string text)
    {
        fixed (char* chars = text)
        {
            return CoreFoundation.CFStringCreateWithCharacters(IntPtr.Zero, chars, text.Length);
        }
    }

    private static string ReadString(IntPtr text)
    {
        var length = (int)Math.Clamp(CoreFoundation.CFStringGetLength(text), 0, 1024);
        var buffer = new char[length];
        fixed (char* chars = buffer)
        {
            CoreFoundation.CFStringGetCharacters(text, new CoreFoundation.Range(0, length), chars);
        }

        return new string(buffer);
    }

    /// <summary>The CoreMIDI functions used (names as Apple spells them).</summary>
    private static partial class CoreMidi
    {
        public const string Library = "/System/Library/Frameworks/CoreMIDI.framework/CoreMIDI";

        [LibraryImport(Library)]
        public static partial int MIDIClientCreate(IntPtr name, IntPtr notifyProc, IntPtr notifyRefCon, out uint client);

        [LibraryImport(Library)]
        public static partial int MIDIOutputPortCreate(uint client, IntPtr portName, out uint port);

        [LibraryImport(Library)]
        public static partial int MIDIPortDispose(uint port);

        [LibraryImport(Library)]
        public static partial nuint MIDIGetNumberOfDestinations();

        [LibraryImport(Library)]
        public static partial uint MIDIGetDestination(nuint index);

        [LibraryImport(Library)]
        public static partial int MIDIObjectGetStringProperty(uint obj, IntPtr propertyId, out IntPtr text);

        [LibraryImport(Library)]
        public static partial int MIDISend(uint port, uint destination, byte* packetList);
    }

    /// <summary>The CoreFoundation functions used for strings.</summary>
    private static partial class CoreFoundation
    {
        private const string Library = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

        [LibraryImport(Library)]
        public static partial IntPtr CFStringCreateWithCharacters(IntPtr allocator, char* chars, nint length);

        [LibraryImport(Library)]
        public static partial nint CFStringGetLength(IntPtr text);

        [LibraryImport(Library)]
        public static partial void CFStringGetCharacters(IntPtr text, Range range, char* buffer);

        [LibraryImport(Library)]
        public static partial void CFRelease(IntPtr obj);

        /// <summary>CFRange.</summary>
        /// <param name="Location">The first character.</param>
        /// <param name="Length">How many.</param>
        [StructLayout(LayoutKind.Sequential)]
        public readonly record struct Range(nint Location, nint Length);
    }
}
