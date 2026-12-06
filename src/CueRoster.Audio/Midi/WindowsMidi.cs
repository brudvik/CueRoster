using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace CueRoster.Audio.Midi;

/// <summary>
/// MIDI on Windows through winmm, which every Windows has. Short messages go
/// with midiOutShortMsg; a system exclusive (MSC) with midiOutLongMsg, from
/// memory that stays put until the driver says it is done.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed partial class WindowsMidi : IMidiPort
{
    private const int MidiHeaderDone = 1;

    // MIDIERR_STILLPLAYING: the driver has not finished with a long message.
    private const uint StillPlaying = 65;
    private readonly IntPtr _handle;

    private WindowsMidi(IntPtr handle) => _handle = handle;

    /// <summary>Gets the names of the MIDI outputs.</summary>
    /// <returns>The names, in device order.</returns>
    public static unsafe IReadOnlyList<string> Names()
    {
        var names = new List<string>();
        var count = (int)Winmm.midiOutGetNumDevs();
        for (var i = 0; i < count; i++)
        {
            var caps = default(Winmm.MidiOutCaps);
            if (Winmm.midiOutGetDevCapsW((UIntPtr)i, ref caps, (uint)sizeof(Winmm.MidiOutCaps)) == 0)
            {
                names.Add(new string(caps.Name).TrimEnd('\0'));
            }
        }

        return names;
    }

    /// <summary>Opens an output by its name.</summary>
    /// <param name="name">A name from <see cref="Names"/>.</param>
    /// <returns>The port, or <see langword="null"/> when it is gone or busy.</returns>
    public static IMidiPort? Open(string name)
    {
        var index = Names().ToList().IndexOf(name);
        return index >= 0 && Winmm.midiOutOpen(out var handle, (uint)index, IntPtr.Zero, IntPtr.Zero, 0) == 0
            ? new WindowsMidi(handle)
            : null;
    }

    /// <inheritdoc />
    public unsafe void Send(byte[] message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.Length <= 3)
        {
            var packed = 0u;
            for (var i = 0; i < message.Length; i++)
            {
                packed |= (uint)message[i] << (8 * i);
            }

            Check(Winmm.midiOutShortMsg(_handle, packed));
            return;
        }

        // A long message is sent from unmanaged memory and waited for (MSC messages are a few bytes: well under a millisecond).
        var size = (uint)sizeof(Winmm.MidiHeader);
        var header = (Winmm.MidiHeader*)NativeMemory.AllocZeroed(size);
        var data = (byte*)NativeMemory.Alloc((nuint)message.Length);
        var free = true;
        try
        {
            message.CopyTo(new Span<byte>(data, message.Length));
            header->Data = (IntPtr)data;
            header->BufferLength = (uint)message.Length;
            Check(Winmm.midiOutPrepareHeader(_handle, header, size));
            var sent = Winmm.midiOutLongMsg(_handle, header, size);
            for (var waited = 0; sent == 0 && (header->Flags & MidiHeaderDone) == 0 && waited < 200; waited++)
            {
                Thread.Sleep(1);
            }

            if (Winmm.midiOutUnprepareHeader(_handle, header, size) == StillPlaying)
            {
                // A slow driver still owns the buffers: stop it, and if it still will not let go,
                // leave the few bytes allocated rather than free memory the driver may write to.
                _ = Winmm.midiOutReset(_handle);
                free = Winmm.midiOutUnprepareHeader(_handle, header, size) == 0;
            }

            Check(sent);
        }
        finally
        {
            if (free)
            {
                NativeMemory.Free(data);
                NativeMemory.Free(header);
            }
        }
    }

    /// <summary>Turns a winmm error (such as an unplugged interface) into an <see cref="IOException"/>, so the port is opened again.</summary>
    private static void Check(uint result)
    {
        if (result != 0)
        {
            throw new IOException($"MIDI error {result}.");
        }
    }

    /// <inheritdoc />
    public void Dispose() => _ = Winmm.midiOutClose(_handle);

    /// <summary>The winmm functions used (names as Windows spells them).</summary>
    private static unsafe partial class Winmm
    {
        private const string Library = "winmm.dll";

        [LibraryImport(Library)]
        public static partial uint midiOutGetNumDevs();

        [LibraryImport(Library)]
        public static partial uint midiOutGetDevCapsW(UIntPtr deviceId, ref MidiOutCaps caps, uint size);

        [LibraryImport(Library)]
        public static partial uint midiOutOpen(out IntPtr handle, uint deviceId, IntPtr callback, IntPtr instance, uint flags);

        [LibraryImport(Library)]
        public static partial uint midiOutClose(IntPtr handle);

        [LibraryImport(Library)]
        public static partial uint midiOutShortMsg(IntPtr handle, uint message);

        [LibraryImport(Library)]
        public static partial uint midiOutPrepareHeader(IntPtr handle, MidiHeader* header, uint size);

        [LibraryImport(Library)]
        public static partial uint midiOutUnprepareHeader(IntPtr handle, MidiHeader* header, uint size);

        [LibraryImport(Library)]
        public static partial uint midiOutReset(IntPtr handle);

        [LibraryImport(Library)]
        public static partial uint midiOutLongMsg(IntPtr handle, MidiHeader* header, uint size);

        /// <summary>MIDIOUTCAPSW.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct MidiOutCaps
        {
            public ushort ManufacturerId;
            public ushort ProductId;
            public uint DriverVersion;
            public fixed char Name[32];
            public ushort Technology;
            public ushort Voices;
            public ushort Notes;
            public ushort ChannelMask;
            public uint Support;
        }

        /// <summary>MIDIHDR.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct MidiHeader
        {
            public IntPtr Data;
            public uint BufferLength;
            public uint BytesRecorded;
            public IntPtr User;
            public uint Flags;
            public IntPtr Next;
            public IntPtr Reserved;
            public uint Offset;
            public fixed long DriverReserved[8];
        }
    }
}
