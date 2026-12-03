using System.Collections.Generic;
using System.Linq;
using Cairo;
using CurioCatalogue.Core;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using static CurioCatalogue.Gui.AlbumPageText;
using static Vintagestory.API.Client.GuiElement;

namespace CurioCatalogue.Gui;

/// <summary>
/// The textures of an album page (<see cref="AlbumPageElement"/>): made once per composing (the slot, the mark's corner, the check
/// mark, the headings' words and SVGs, the flat images of the pieces), the groups' progress again when a count changes.
/// Every texture of ours is a <see cref="LoadedTexture"/>, never a bare id: the game disposes an element more than once (L10,
/// <c>docs/modding.md</c>, GUI), and only a <see cref="LoadedTexture"/> forgets its id when it frees it, so
/// <see cref="Dispose"/> is safe to call again.
/// </summary>
internal sealed class AlbumPageTextures(ICoreClientAPI api, PageCell[] cells, PageHeading[] headings, PageGroup[] groups)
{
    // The game's slot (vsapi GuiElementPassiveItemSlot.cs, unscaledSlotSize, unscaledItemSize); a cell is a slot and its padding.
    public static readonly double SlotSize = GuiElementPassiveItemSlot.unscaledSlotSize;
    public static readonly double ItemSize = GuiElementPassiveItemSlot.unscaledItemSize;
    public const double Corner = 12;

    public LoadedTexture? Slot { get; private set; }
    public LoadedTexture? CornerMark { get; private set; }
    public LoadedTexture? Check { get; private set; }
    /// <summary>Whether <see cref="Compose"/> has run: the groups' progress is made only then.</summary>
    public bool Composed { get; private set; }

    /// <summary>Makes the textures at the current GUI scale. Composed again (the game's RecomposeAllDialogs, e.g. a new GUI
    /// scale), it frees those of the last time first.</summary>
    public void Compose(IReadOnlySet<string> collected)
    {
        Dispose();
        // The names and counts too: they were made at the old scale, and Progress skips what it thinks is made (G2.1).
        foreach (var group in groups)
        {
            group.Name = group.Progress = null;
            group.Count = -1;
        }
        Refit(headings, groups);
        int slotSize = (int)scaled(SlotSize);
        Slot = new LoadedTexture(api, GuiElementItemSlotGridBase.DrawSlotBackground(api, scaled(SlotSize), scaled(SlotSize),
            GuiStyle.DialogSlotBackColor, GuiStyle.DialogSlotFrontColor, null), slotSize, slotSize);
        CornerMark = CornerTexture();
        Check = api.Gui.LoadSvg(new AssetLocation("game:textures/icons/checkmark.svg"), (int)scaled(CheckSize), (int)scaled(CheckSize),
            (int)scaled(CheckSize), (int)scaled(CheckSize), ColorUtil.ToRgba(255, 132, 255, 132));
        foreach (var cell in cells)
        {
            if (cell.Placed.Member.Attributes.TryGetValue(Member.FlatTexture, out var texture))
                cell.FlatTexture = api.Render.GetOrLoadTexture(new AssetLocation(texture)); // cached by the game, not ours to free
        }
        foreach (var heading in headings.Where(h => h.InWords))
            heading.Text = api.Gui.TextTexture.GenTextTexture(heading.Fitted, HeadingFont, Padded);
        foreach (var heading in headings.Where(h => h.Svg != null)) heading.Mark = SvgTexture(heading.Svg!);
        Composed = true;
        Progress(collected);
    }

    /// <summary>The groups' names and progress, again only for a group whose count changed.</summary>
    public void Progress(IReadOnlySet<string> collected)
    {
        foreach (var group in groups.Where(g => g.Box.HeadingHeight > 0))
        {
            var members = group.Box.Group;
            int count = members.CollectedCount(collected);
            if (count == group.Count) continue;
            group.Count = count;
            group.Complete = count == members.Members.Count;
            group.Progress?.Dispose();
            group.Progress = api.Gui.TextTexture.GenTextTexture($"{count}/{members.Members.Count}", ProgressFont, Padded);
            if (group.Name != null) continue;
            group.Name = api.Gui.TextTexture.GenTextTexture(group.Fitted, GroupFont, Padded);
        }
    }

    /// <summary>An SVG heading, as large as an item in a slot, in the file's own colours (<see cref="SvgIcons"/>).</summary>
    private LoadedTexture SvgTexture(AssetLocation location) => SvgIcons.Texture(api, location, (int)scaled(ItemSize));

    /// <summary>A white triangle in the bottom right corner; drawn tinted, its colour is the mark's.</summary>
    private LoadedTexture CornerTexture()
    {
        int size = (int)scaled(Corner);
        using var surface = new ImageSurface(Format.Argb32, size, size);
        using var ctx = GenContext(surface);
        ctx.SetSourceRGBA(1, 1, 1, 1);
        ctx.MoveTo(size, 0);
        ctx.LineTo(size, size);
        ctx.LineTo(0, size);
        ctx.ClosePath();
        ctx.Fill();
        var texture = new LoadedTexture(api);
        api.Gui.LoadOrUpdateCairoTexture(surface, true, ref texture); // as GuiElement.generateTexture
        return texture;
    }

    /// <summary>Frees every texture of ours; safe to call more than once.</summary>
    public void Dispose()
    {
        Slot?.Dispose();
        CornerMark?.Dispose();
        Check?.Dispose();
        foreach (var heading in headings)
        {
            heading.Text?.Dispose();
            heading.Mark?.Dispose();
        }
        foreach (var group in groups)
        {
            group.Name?.Dispose();
            group.Progress?.Dispose();
        }
    }
}
