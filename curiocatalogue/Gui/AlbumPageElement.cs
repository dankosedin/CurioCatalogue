using System;
using System.Collections.Generic;
using System.Linq;
using Cairo;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using static CurioCatalogue.Gui.AlbumPageText;
using static CurioCatalogue.Gui.AlbumPageTextures;

namespace CurioCatalogue.Gui;

/// <summary>
/// One page of the album window, drawn by us (album view, A2, "The cell"): stacks in slots, missing ones translucent; a
/// piece with a flat image (<see cref="Member.FlatTexture"/>) as that image, edge to edge, so the pieces make the picture;
/// group headings with their progress and a check mark; table headings as stacks or words; a member's mark (a coloured
/// corner: a rare seashell colour); a missing member of several items cycling through them. Hover shows the game's tooltip through an <see cref="AlbumSlot"/>.
/// <see cref="Show"/> changes what is collected without composing again (A1: composing costs per grid; here only the
/// headings whose count changed are redrawn). Its parts are <see cref="PageCell"/>, <see cref="PageHeading"/> and
/// <see cref="PageGroup"/>, their words <see cref="AlbumPageText"/>, their textures <see cref="AlbumPageTextures"/>.
/// </summary>
public sealed class AlbumPageElement : GuiElement
{
    public const float MissingAlpha = 0.35f;

    private const float ItemZ = 90, MarkZ = 250; // as the slot grid draws items and its cross (GuiElementItemSlotGridBase.cs:498#RenderItemstackToGui, 512)

    // A cell the search does not match is drawn dark (A2, "What stays of today's window": the matches lit, the rest dimmed).
    private const float Dim = 0.3f;
    private static readonly Vec4f Opaque = new(1, 1, 1, 1), Translucent = new(1, 1, 1, MissingAlpha);
    private static readonly Vec4f OpaqueDim = new(Dim, Dim, Dim, 1), TranslucentDim = new(Dim, Dim, Dim, MissingAlpha);
    private static readonly int OpaqueArgb = ColorUtil.WhiteArgb, TranslucentArgb = Argb(1, MissingAlpha);
    private static readonly int OpaqueDimArgb = Argb(Dim, 1), TranslucentDimArgb = Argb(Dim, MissingAlpha);

    private static int Argb(float grey, float alpha) =>
        ColorUtil.ToRgba((int)(255 * alpha), (int)(255 * grey), (int)(255 * grey), (int)(255 * grey));

    private readonly AlbumPage page;
    /// <summary>The size of every page of the level (<see cref="AlbumPages.Width"/>, <see cref="AlbumPages.Height"/>): a frame
    /// that reaches it is drawn to the element's edge.</summary>
    private readonly int pageWidth, pageHeight;
    private readonly PageMetrics metrics;
    private readonly AlbumPageLook look;
    private readonly PageCell[] cells;
    private readonly PageHeading[] headings;
    private readonly PageGroup[] groups;
    private readonly AlbumPageTextures textures;
    /// <summary>The cell and the heading of a placed one, made once: the mouse move looks them up on every move (R1, G2.6). By
    /// reference: the placed records compare by value.</summary>
    private readonly Dictionary<PlacedMember, PageCell> cellOf = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<PlacedHeading, PageHeading> headingOf = new(ReferenceEqualityComparer.Instance);

    /// <summary>The room around the groups (unscaled): their frames reach this far beyond the group's own box, so the element is
    /// twice this larger than the page (A4). None when no group has a heading, so no frame: the cells then start at the
    /// window's left edge, as the rows of controls do (A4, one left edge).</summary>
    public static int PadOf(AlbumPages pages) => pages.Pages.Any(p => p.Groups.Any(g => g.HeadingHeight > 0)) ? FramePad : 0;

    private const int FramePad = 6;
    private readonly int pad;
    /// <summary>Where the page starts from the element's left edge: the padding, and for a page with no frames half the room the
    /// groups leave, so that it stands centred in the window (L6).</summary>
    private readonly int left;

    private IReadOnlySet<string> collected = new HashSet<string>();
    private System.Func<Member, bool>? matches;
    private AlbumSlot? hovered;
    private int disposals;

    /// <param name="pages">All pages of the level: every page is centred by the widest (the window keeps its size).</param>
    /// <param name="bounds">Its size is the window's: at least the largest page with <see cref="PadOf"/> round it.</param>
    public AlbumPageElement(ICoreClientAPI capi, ElementBounds bounds, AlbumPages pages, int pageIndex, PageMetrics metrics,
        AlbumPageLook look) : base(capi, bounds)
    {
        page = pages.Pages[pageIndex];
        (pageWidth, pageHeight) = (pages.Width, pages.Height);
        this.metrics = metrics;
        this.look = look;
        pad = PadOf(pages);
        left = pad > 0 ? pad : (int)Math.Round((bounds.fixedWidth - pages.UsedWidth) / 2);

        var placedCells = page.Groups.SelectMany(g => g.Cells).ToList();
        var placedHeadings = page.Groups.SelectMany(g => g.Headings).ToList();
        // The slots exist on the client only and are never part of a player's inventory (as GridDialog's view).
        var inventory = new InventoryGeneric(placedCells.Count + placedHeadings.Count, "curiocatalogue-albumpage",
            "albumpage-" + capi.World.Player.PlayerUID, capi, (_, inv) => new AlbumSlot(inv));
        int slot = 0;
        cells = placedCells.Select(c => new PageCell(c, (AlbumSlot)inventory[slot++]) { Mark = look.Mark(c.Member) }).ToArray();
        headings = placedHeadings.Select(h => PageHeading.Of(h, (AlbumSlot)inventory[slot++], IconOf(h), look)).ToArray();
        groups = page.Groups.Select(g => PageGroup.Of(g, look)).ToArray();
        foreach (var cell in cells) cellOf[cell.Placed] = cell;
        foreach (var heading in headings) headingOf[heading.Placed] = heading;
        textures = new AlbumPageTextures(capi, cells, headings, groups);
    }

    /// <summary>
    /// The texts cut with "…" (a group's name, a heading in words), the group names with a hint and the headings drawn as an SVG
    /// (a crystal's grade, L2b), with their full text and where they stand on the page (unscaled, from its top left): the window
    /// puts a hover text over each (A3b, "Words that do not fit").
    /// </summary>
    public IEnumerable<(double X, double Y, double Width, double Height, string Text)> CutTexts =>
        groups.Where(g => g.Box.HeadingHeight > 0 && g.Hover != null)
            .Select(g => ((double)g.Box.Frame.X + left, (double)g.Box.Frame.Y + pad, NameRoom(g.Box), (double)g.Box.HeadingHeight, g.Hover!))
            .Concat(headings.Where(h => h.Svg != null || (h.InWords && h.Fitted != h.Name))
                .Select(h => ((double)h.Placed.X + left, (double)h.Placed.Y + pad, (double)h.Placed.Width, (double)h.Placed.Height, h.Name)));

    /// <summary>Lights the cells whose member matches the search and dims the rest; null lights all. Kept over <see cref="Show"/>.</summary>
    public void Highlight(System.Func<Member, bool>? matching)
    {
        matches = matching;
        foreach (var cell in cells) cell.Lit = matching?.Invoke(cell.Placed.Member) ?? true;
    }

    /// <summary>A heading's icon (<see cref="DefinitionIcons.Find"/>); null: the heading is in words.</summary>
    private object? IconOf(PlacedHeading heading) => DefinitionIcons.Find(api.World, heading.Dimension.ValueIcon(heading.Value));

    /// <summary>What the album has collected: flips the cells, their stacks and the headings' progress; no composing.</summary>
    public void Show(Album album)
    {
        collected = album.Collected.Keys.ToHashSet();
        foreach (var cell in cells)
        {
            var member = cell.Placed.Member;
            cell.Collected = collected.Contains(member.Id);
            cell.Mark = look.Mark(member);
            // A stack of a removed mod cannot be drawn or named; its cell stays empty.
            var stacks = album.StacksToShow(member).OfType<ItemStack>().Where(s => s.Collectible != null).ToList();
            if (!stacks.SequenceEqual(cell.Stacks)) cell.Show = Slideshow.Start;
            cell.Stacks = stacks;
            cell.Slot.Itemstack = stacks.Count > 0 ? stacks[cell.Show.Index % stacks.Count] : null;
            cell.Slot.Lines = Lines(look, member, cell.Collected, cell.Mark);
        }
        Highlight(matches); // the stack put in may match where the member did not
        if (textures.Composed) textures.Progress(collected);
    }

    // --- Composing: the frames into the static layer, the textures made once per page (AlbumPageTextures) ---

    public override void ComposeElements(Context ctxStatic, ImageSurface surfaceStatic)
    {
        Bounds.CalcWorldBounds();
        DrawFrames(ctxStatic);
        textures.Compose(collected);
    }

    /// <summary>A frame round each group, so that one picture is told from the next (A4): a soft dark fill and a thin edge. The
    /// frames come stretched over the page (<see cref="GroupBox.Frame"/>, L11); one that reaches the page's right edge or its
    /// bottom goes on to the element's, the window's right edge and the controls below (L6, the author), which may lie further
    /// (a strip short of a cell, the tabs aside taller than the page): the page is then one block, no light patches.</summary>
    private void DrawFrames(Context ctx)
    {
        foreach (var group in groups.Where(g => g.Box.HeadingHeight > 0))
        {
            var frame = group.Box.Frame;
            double x = Bounds.drawX + scaled(left + frame.X - FramePad), y = Bounds.drawY + scaled(pad + frame.Y - FramePad);
            double w = frame.Right >= pageWidth ? Bounds.drawX + scaled(Bounds.fixedWidth) - x : scaled(frame.Width + 2 * FramePad);
            double h = frame.Bottom >= pageHeight ? Bounds.drawY + scaled(Bounds.fixedHeight) - y : scaled(frame.Height + 2 * FramePad);
            GuiElement.RoundRectangle(ctx, x, y, w, h, scaled(4));
            ctx.SetSourceRGBA(0, 0, 0, 0.14);
            ctx.FillPreserve();
            ctx.SetSourceRGBA(0, 0, 0, 0.35);
            ctx.LineWidth = scaled(1);
            ctx.Stroke();
        }
    }

    // --- Drawing, every frame ---

    public override void RenderInteractiveElements(float deltaTime)
    {
        // Whole pixels for the page's corner, so that the flat images of the pieces keep their pixels too (see Snap).
        double x0 = Snap(Bounds.renderX + scaled(left)), y0 = Snap(Bounds.renderY + scaled(pad));
        foreach (var group in groups) RenderGroupHeading(group, x0, y0);
        foreach (var heading in headings) RenderTableHeading(heading, x0, y0, deltaTime);
        foreach (var cell in cells) RenderCell(cell, x0, y0, deltaTime);
    }

    private void RenderGroupHeading(PageGroup group, double x0, double y0)
    {
        if (group.Name == null || group.Progress == null) return;
        var box = group.Box;
        double top = y0 + scaled(box.Frame.Y);
        double middle = top + scaled(box.HeadingHeight) / 2;
        // The count stands right after the name, dimmer: at the group's right edge it read as the next group's (A4). The textures
        // have TextPad of room around the words, so that no letter is cut.
        double pad = scaled(TextPad), nameX = x0 + scaled(box.Frame.X), wordsEnd = nameX + group.Name.Width - 2 * pad;
        double progressX = wordsEnd + scaled(NameGap);
        api.Render.Render2DLoadedTexture(group.Name, Snap(nameX - pad), Snap(middle - group.Name.Height / 2.0));
        api.Render.Render2DLoadedTexture(group.Progress, Snap(progressX - pad), Snap(middle - group.Progress.Height / 2.0));
        if (group.Complete && textures.Check is { } check)
        {
            api.Render.Render2DLoadedTexture(check, Snap(progressX + group.Progress.Width - 2 * pad + scaled(2)),
                Snap(middle - check.Height / 2.0));
        }
    }

    private void RenderTableHeading(PageHeading heading, double x0, double y0, float deltaTime)
    {
        var h = heading.Placed;
        double x = x0 + scaled(h.X), y = y0 + scaled(h.Y);
        if (heading.Icon != null)
        {
            api.Render.RenderItemstackToGui(heading.Icon, x + scaled(SlotSize) / 2, y + scaled(SlotSize) / 2, ItemZ,
                (float)scaled(ItemSize), ColorUtil.WhiteArgb, deltaTime, showStackSize: false);
        }
        else if (heading.Mark is { } mark)
        {
            api.Render.Render2DLoadedTexture(mark, Snap(x + (scaled(SlotSize) - mark.Width) / 2), Snap(y + (scaled(SlotSize) - mark.Height) / 2));
        }
        else if (heading.Text is { } text)
        {
            // A column's word at the bottom of its line, centred; a row's at the left, in the middle of its cell.
            bool column = h.Width <= metrics.Cell && h.Height < metrics.Cell;
            double tx = (column ? x + (scaled(h.Width) - text.Width) / 2 : x) - scaled(TextPad);
            double ty = y + (scaled(h.Height) - text.Height) / 2; // the texture is TextPad larger all round, centred as it is
            api.Render.Render2DLoadedTexture(text, Snap(tx), Snap(ty));
        }
    }

    /// <summary>
    /// A position on the screen in whole pixels. Text textures are sampled without smoothing (TextTextureUtil.cs:85#LoadOrUpdateCairoTexture, linearMag
    /// false), so one drawn half a pixel off loses rows and columns of its letters: an "i" without its dot (A4, checked in game
    /// 08.11.2026, when the window's height made it stand half a pixel off).
    /// </summary>
    private static float Snap(double position) => (float)Math.Round(position);

    private void RenderCell(PageCell cell, double x0, double y0, float deltaTime)
    {
        double x = x0 + scaled(cell.Placed.X), y = y0 + scaled(cell.Placed.Y);
        if (!cell.Collected && cell.Stacks.Count > 1)
        {
            var next = cell.Show.Tick(deltaTime, cell.Stacks.Count, hovered == cell.Slot);
            if (next.Index != cell.Show.Index) cell.Slot.Itemstack = cell.Stacks[next.Index];
            cell.Show = next;
        }

        if (cell.FlatTexture != 0)
        {
            // Edge to edge over the whole cell, padding included, so the pieces make the picture.
            api.Render.Render2DTexture(cell.FlatTexture, (float)x, (float)y, (float)scaled(metrics.Cell), (float)scaled(metrics.Cell),
                ItemZ, (cell.Collected, cell.Lit) switch
                {
                    (true, true) => Opaque,
                    (true, false) => OpaqueDim,
                    (false, true) => Translucent,
                    (false, false) => TranslucentDim,
                });
        }
        else
        {
            api.Render.Render2DTexturePremultipliedAlpha(textures.Slot!.TextureId, x, y, scaled(SlotSize), scaled(SlotSize));
            if (cell.Slot.Itemstack != null)
            {
                api.Render.RenderItemstackToGui(cell.Slot, x + scaled(SlotSize) / 2, y + scaled(SlotSize) / 2, ItemZ,
                    (float)scaled(ItemSize), (cell.Collected, cell.Lit) switch
                    {
                        (true, true) => OpaqueArgb,
                        (true, false) => OpaqueDimArgb,
                        (false, true) => TranslucentArgb,
                        (false, false) => TranslucentDimArgb,
                    }, deltaTime, showStackSize: false);
            }
        }

        if (cell.Mark is { } mark)
        {
            double size = scaled(Corner), side = cell.FlatTexture != 0 ? scaled(metrics.Cell) : scaled(SlotSize);
            api.Render.Render2DTexture(textures.CornerMark!.TextureId, (float)(x + side - size), (float)(y + side - size), (float)size, (float)size, MarkZ, ColorOf(mark.Argb));
        }
    }

    /// <summary>A mark's colour, made once per colour: <c>Vec4f</c> is a class, and a mark is drawn every frame (docs/modding.md,
    /// "Memory and garbage").</summary>
    private Vec4f ColorOf(int argb)
    {
        if (!markColors.TryGetValue(argb, out var color))
        {
            color = new(((argb >> 16) & 0xff) / 255f, ((argb >> 8) & 0xff) / 255f, (argb & 0xff) / 255f, ((argb >> 24) & 0xff) / 255f);
            markColors[argb] = color;
        }
        return color;
    }

    private readonly Dictionary<int, Vec4f> markColors = [];

    // --- The mouse: the game's tooltip for the cell or icon heading under it ---

    /// <summary>Whether a point of the screen is covered by something over the page (an open dropdown's list, L2c): no tooltip
    /// there, and the one shown goes.</summary>
    public System.Func<int, int, bool>? Covered { get; set; }

    public override void OnMouseMove(ICoreClientAPI api, MouseEvent args)
    {
        AlbumSlot? now = null;
        if (Bounds.PointInside(args.X, args.Y) && Covered?.Invoke(args.X, args.Y) != true)
        {
            int x = (int)((args.X - Bounds.renderX) / scaled(1)) - left, y = (int)((args.Y - Bounds.renderY) / scaled(1)) - pad;
            if (page.CellAt(x, y, metrics.Cell) is { } placed) now = cellOf[placed].Slot;
            else if (page.HeadingAt(x, y) is { } heading) now = headingOf[heading].Icon;
        }
        if (now?.Itemstack == null) now = null;
        if (now == hovered) return;
        if (hovered != null) api.Input.TriggerOnMouseLeaveSlot(hovered);
        if (now != null) api.Input.TriggerOnMouseEnterSlot(now);
        hovered = now;
    }

    /// <summary>The window calls it on closing, as vanilla does for its grids (GuiElementItemSlotGridBase.cs#OnGuiClosed): the
    /// tooltip goes away with the window.</summary>
    public void OnGuiClosed()
    {
        if (hovered != null) api.Input.TriggerOnMouseLeaveSlot(hovered);
        hovered = null;
    }

    /// <summary>
    /// Called more than once, at different times: the composer disposes an interactive element twice (it is in both its
    /// lists, vsapi GuiComposer.cs:795-796#interactiveElements, :868-878), and the game disposes the last composer of a name again when the next
    /// one of that name is made (decompiled GuiComposerManager.Create), so on the album's next opening or page. By then GL
    /// may have given a freed id to another texture (a tooltip's): every texture here is a <see cref="LoadedTexture"/>,
    /// which forgets its id when freed (vsapi LoadedTexture.cs:77#Dispose). L10 of the album polish plan.
    /// </summary>
    public override void Dispose()
    {
        base.Dispose();
        disposals++;
        ModLog.Debug(api, $"Album page disposed, time {disposals}");
        textures.Dispose();
    }
}
