using System.Buffers.Binary;
using System.Text;

namespace CueRoster.Infrastructure.Outputs;

/// <summary>
/// Writes OSC 1.0 messages: an address, a type tag and the arguments, each
/// padded to four bytes, numbers big-endian. Strings, 32-bit integers and
/// 32-bit floats are all a lighting desk or Companion needs.
/// </summary>
public static class OscEncoder
{
    /// <summary>Writes one message.</summary>
    /// <param name="address">The address, starting with '/'.</param>
    /// <param name="arguments">Strings, ints or floats.</param>
    /// <returns>The packet to send over UDP.</returns>
    /// <exception cref="ArgumentException">The address does not start with '/', or an argument has another type.</exception>
    public static byte[] Encode(string address, params object[] arguments)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(arguments);
        if (!address.StartsWith('/'))
        {
            throw new ArgumentException("An OSC address starts with '/'.", nameof(address));
        }

        using var stream = new MemoryStream();
        WriteString(stream, address);
        var tags = new StringBuilder(",");
        foreach (var argument in arguments)
        {
            tags.Append(argument switch
            {
                string => 's',
                int => 'i',
                float => 'f',
                _ => throw new ArgumentException($"OSC cannot send a {argument?.GetType().Name ?? "null"}.", nameof(arguments)),
            });
        }

        WriteString(stream, tags.ToString());
        Span<byte> number = stackalloc byte[4];
        foreach (var argument in arguments)
        {
            switch (argument)
            {
                case string text:
                    WriteString(stream, text);
                    break;
                case int value:
                    BinaryPrimitives.WriteInt32BigEndian(number, value);
                    stream.Write(number);
                    break;
                case float value:
                    BinaryPrimitives.WriteSingleBigEndian(number, value);
                    stream.Write(number);
                    break;
            }
        }

        return stream.ToArray();
    }

    /// <summary>A string: UTF-8, ended by a zero byte, padded with zeros to a multiple of four.</summary>
    private static void WriteString(Stream stream, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        stream.Write(bytes);
        var padding = 4 - (bytes.Length % 4);
        for (var i = 0; i < padding; i++)
        {
            stream.WriteByte(0);
        }
    }
}
