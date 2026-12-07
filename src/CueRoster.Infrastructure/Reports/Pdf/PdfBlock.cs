using SkiaSharp;

namespace CueRoster.Infrastructure.Reports.Pdf;

/// <summary>What a block needs to draw itself: the page canvas and the event's colours.</summary>
/// <param name="Canvas">The page.</param>
/// <param name="Accent">The event's colours.</param>
internal sealed record PdfContext(SKCanvas Canvas, PdfAccent Accent);

/// <summary>
/// A piece of a report that is laid out as a whole: a table row, a script
/// block, a note. Its height is known before drawing, so pages can be planned
/// (and counted, for "page 1 of 3") before anything is drawn.
/// </summary>
internal abstract class PdfBlock
{
    /// <summary>Gets the height of the block.</summary>
    public abstract float Height { get; }

    /// <summary>Gets the room left above the block when it does not start a page.</summary>
    public virtual float SpaceBefore => 0;

    /// <summary>Gets whether the block is a table row, which needs the table header above it on every page.</summary>
    public virtual bool IsTableRow => false;

    /// <summary>Draws the block.</summary>
    /// <param name="context">The page and colours.</param>
    /// <param name="top">The top of the block.</param>
    public abstract void Draw(PdfContext context, float top);
}

/// <summary>Splits blocks over pages.</summary>
internal static class PdfPaginator
{
    /// <summary>
    /// Fills each page with as many blocks as fit, in order. A block is
    /// never split; one taller than a page gets a page of its own. When a page
    /// holds table rows, the table header is put above the first of them, so
    /// it repeats on every page of the table.
    /// </summary>
    /// <param name="blocks">The blocks in reading order.</param>
    /// <param name="firstPage">The room on the first page (less: the heading and figures are there).</param>
    /// <param name="otherPages">The room on the other pages.</param>
    /// <param name="tableHeader">The table header, or <see langword="null"/> for a report without a table.</param>
    /// <returns>The blocks of each page; at least one page.</returns>
    public static List<List<PdfBlock>> Paginate(IReadOnlyList<PdfBlock> blocks, float firstPage, float otherPages, PdfBlock? tableHeader)
    {
        var pages = new List<List<PdfBlock>> { new() };
        var room = firstPage;
        var used = 0f;
        foreach (var block in blocks)
        {
            var page = pages[^1];
            var needed = Needed(block, page, tableHeader);
            if (page.Count > 0 && used + needed > room)
            {
                page = [];
                pages.Add(page);
                room = otherPages;
                used = 0;
                needed = Needed(block, page, tableHeader);
            }

            if (block.IsTableRow && tableHeader is not null && !page.Contains(tableHeader))
            {
                page.Add(tableHeader);
            }

            page.Add(block);
            used += needed;
        }

        return pages;
    }

    private static float Needed(PdfBlock block, List<PdfBlock> page, PdfBlock? tableHeader)
    {
        var needed = block.Height + (page.Count > 0 ? block.SpaceBefore : 0);
        if (block.IsTableRow && tableHeader is not null && !page.Contains(tableHeader))
        {
            needed += tableHeader.Height;
        }

        return needed;
    }
}
