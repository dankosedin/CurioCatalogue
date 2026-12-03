using System.Collections.Generic;
using System.Linq;
using CurioCatalogue.Core;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using static Vintagestory.API.Client.GuiElement;

namespace CurioCatalogue.Gui;

/// <summary>The words of an album page (<see cref="AlbumPageElement"/>): the fonts, names cut with "…" to their room, and the
/// lines of a cell's tooltip.</summary>
internal static class AlbumPageText
{
    public static readonly CairoFont GroupFont = CairoFont.WhiteSmallText(), HeadingFont = CairoFont.WhiteDetailText();
    public static readonly CairoFont ProgressFont = CairoFont.WhiteSmallText().WithColor([1, 1, 1, 0.6]);
    public const double CheckSize = 16, NameGap = 8;
    /// <summary>The room round the words in a text texture, so that no letter is cut.</summary>
    public const int TextPad = 2;
    public static readonly TextBackground Padded = new() { HorPadding = TextPad, VerPadding = TextPad };

    /// <summary>The text, cut with "…" to fit the unscaled width.</summary>
    public static string Fit(string text, CairoFont font, double width)
    {
        double max = scaled(width);
        if (font.GetTextExtents(text).Width <= max) return text;
        for (int n = text.Length - 1; n > 0; n--)
        {
            string cut = text[..n].TrimEnd() + "…";
            if (font.GetTextExtents(cut).Width <= max) return cut;
        }
        return "…";
    }

    /// <summary>The width a group's name has beside its progress and check mark. Measured with every member collected
    /// ("34/34"), the widest the progress gets, so that the name is cut once and does not move as pieces come.</summary>
    public static double NameRoom(GroupBox box)
    {
        int total = box.Group.Members.Count;
        return box.Frame.Width - ProgressFont.GetTextExtents($"{total}/{total}").Width / scaled(1) - CheckSize - 2 - NameGap - 4;
    }

    /// <summary>Cuts the texts with "…" again to the room they have at the current GUI scale (the font's extents are in pixels):
    /// the page cut them at the scale of the time, and a recompose at a new scale keeps the element (R1, G2.1).</summary>
    public static void Refit(IEnumerable<PageHeading> headings, IEnumerable<PageGroup> groups)
    {
        foreach (var heading in headings.Where(h => h.InWords)) heading.Fitted = Fit(heading.Short, HeadingFont, heading.Placed.Width);
        foreach (var group in groups.Where(g => g.Box.HeadingHeight > 0)) group.Fitted = Fit(group.FullName, GroupFont, NameRoom(group.Box));
    }

    /// <summary>A cell's tooltip under the stack's own name: the member's name, collected or missing, what it leaves free, its mark.</summary>
    public static string Lines(AlbumPageLook look, Member member, bool isCollected, (int Argb, string? Line)? mark)
    {
        var lines = new List<string>();
        // The member's name above "Missing": the stack shown may be one of several, or a piece that looks like another (L1).
        string? name = look.Name(member);
        if (name != null) lines.Add(name);
        lines.Add(isCollected
            ? $"<font color=\"#84ff84\">{Lang.Get("curiocatalogue:albumwindow-collected")}</font>"
            : $"<font color=\"#ff8484\">{Lang.Get("curiocatalogue:albumwindow-missing")}</font>");
        if (name == null && !isCollected && look.Freedom(member) is { } free) lines.Add(free);
        if (mark is { Line: { } markLine }) lines.Add(markLine);
        return string.Join("\n", lines);
    }
}
