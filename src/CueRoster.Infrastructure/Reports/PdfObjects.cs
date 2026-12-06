using System.Globalization;
using System.Text;

namespace CueRoster.Infrastructure.Reports;

/// <summary>
/// Writes the bones of a PDF file: numbered objects, streams, and the cross
/// reference table that tells a reader where each object starts.
/// </summary>
/// <param name="output">Where to write.</param>
internal sealed class PdfObjects(Stream output)
{
    private readonly Dictionary<int, long> _offsets = [];

    /// <summary>Writes the header; the second line marks the file as binary for transfer programs.</summary>
    public void Header()
    {
        Write("%PDF-1.4\n");
        output.Write([(byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n']);
    }

    /// <summary>Writes an object whose body is a dictionary or value.</summary>
    /// <param name="number">The object number.</param>
    /// <param name="body">The body.</param>
    public void Object(int number, string body)
    {
        _offsets[number] = output.Position;
        Write(string.Create(CultureInfo.InvariantCulture, $"{number} 0 obj\n{body}\nendobj\n"));
    }

    /// <summary>Writes a stream object (such as a page's drawing commands).</summary>
    /// <param name="number">The object number.</param>
    /// <param name="content">The stream's bytes.</param>
    public void Stream(int number, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        _offsets[number] = output.Position;
        Write(string.Create(CultureInfo.InvariantCulture, $"{number} 0 obj\n<< /Length {content.Length} >>\nstream\n"));
        output.Write(content);
        Write("\nendstream\nendobj\n");
    }

    /// <summary>Writes the cross reference table and the trailer.</summary>
    /// <param name="lastObject">The highest object number written.</param>
    /// <param name="infoObject">The document information object.</param>
    public void Trailer(int lastObject, int infoObject)
    {
        var start = output.Position;
        var xref = new StringBuilder();
        xref.Append(CultureInfo.InvariantCulture, $"xref\n0 {lastObject + 1}\n0000000000 65535 f \n");
        for (var i = 1; i <= lastObject; i++)
        {
            xref.Append(CultureInfo.InvariantCulture, $"{_offsets[i]:D10} 00000 n \n");
        }

        xref.Append(CultureInfo.InvariantCulture,
            $"trailer\n<< /Size {lastObject + 1} /Root 1 0 R /Info {infoObject} 0 R >>\nstartxref\n{start}\n%%EOF\n");
        Write(xref.ToString());
    }

    private void Write(string text) => output.Write(Encoding.ASCII.GetBytes(text));
}
