using System;
using System.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;
using static CurioCatalogue.Gui.AlbumMetrics;

namespace CurioCatalogue.Gui;

/// <summary>
/// The album window, as a stamp album (domain.md, Windows; album view plan, A2): the collection laid out on pages
/// (<see cref="AlbumPages"/>, drawn by <see cref="AlbumPageElement"/>), tabs at the side when the grouping has names (a dropdown
/// in the row of controls when they are taller than the window), each tab with pages of its own, and a row of controls: the
/// level while the album is empty, the layout, search, the page buttons of the tab, "Make a want list" and "Start over";
/// and the album's own row (<see cref="AlbumHeader"/>: the name, the progress, the sheets). The title bar names the collection.
/// A piece taken while the window is open flips its cell without composing again; turning a page, switching the layout or the
/// level composes. An album whose collection the game does not have (switched off, or gone with its mod) shows what it holds.
/// What it shows is an <see cref="AlbumView"/>; its names <see cref="AlbumNaming"/>, its sizes <see cref="AlbumMetrics"/>,
/// its rows' choices <see cref="AlbumChoices"/>, its search <see cref="AlbumSearch"/>.
/// </summary>
public sealed class AlbumDialog : HeldItemDialog
{
    private readonly CurioCatalogueModSystem mod;
    private readonly CairoFont font = CairoFont.WhiteDetailText();
    private readonly AlbumNaming naming;
    private readonly AlbumSearch search = new();

    private Album album = null!;
    private AlbumView shown = null!;
    private string? composedFor;
    /// <summary>What <see cref="composedFor"/> was made of, by identity: a registry rebuilt under the same id (ConfigLib) is another
    /// collection (R1, G2.4).</summary>
    private DefinedCollection? composedCollection;
    private CollectionLevel? composedLevel;
    private int page;
    private AlbumPageElement? pageElement;
    private AlbumTabs? tabs;
    /// <summary>The tabs' ✓ as the dropdown that stands for them was composed with; null when no dropdown shows them.</summary>
    private bool[]? tabChoiceComplete;
    private readonly AlbumHeader header;
    private readonly AlbumControls controlRows;

    internal AlbumDialog(ICoreClientAPI capi, CurioCatalogueModSystem mod, ItemSlot slot, bool offHand) : base(capi, slot, offHand)
    {
        this.mod = mod;
        naming = new AlbumNaming(mod);
        header = new AlbumHeader(capi, OnRename, () => { if (IsOpened()) Compose(); });
        controlRows = new AlbumControls(capi, OnLevel, OnTabChosen, OnLayout, OnSearch, OnWantList, OnStartOver);
        Refresh();
    }

    private ItemLedger Item => (ItemLedger)Slot.Itemstack!.Collectible;

    protected override bool StillShows(ItemStack? stack) => stack?.Collectible is ItemLedger { IsAlbum: true };

    // --- Reading the album: a change of what is collected flips cells; a change of what is laid out composes ---

    protected override void Refresh()
    {
        if (!StillShows(Slot.Itemstack)) return;
        album = (Album)mod.Store.ReadBook(Slot.Itemstack!, LedgerMode.Album);
        search.Read(album);
        var standing = Item.StandingOf(album);
        var (refusal, collection, level) = (standing.Refusal, standing.Collection, standing.LevelOrNull);
        // Without the collection, what it holds is all there is to lay out; it changes only by starting over.
        string key = $"{refusal}|{collection?.Id}|{level?.Id}|{album.IsEmpty}|{album.Name}|"
            + (refusal == null ? "" : album.Collected.Count.ToString());
        if (key == composedFor && ReferenceEquals(collection, composedCollection) && ReferenceEquals(level, composedLevel) && pageElement != null)
        {
            ShowCollected();
            return;
        }
        (composedFor, composedCollection, composedLevel) = (key, collection, level);
        shown = Read(refusal, collection, level, keepLayout: null);
        page = Math.Min(page, Math.Max(0, (shown.Pages?.Pages.Count ?? 1) - 1));
        Compose();
    }

    private AlbumView Read(AlbumRefusal? refusal, DefinedCollection? collection, CollectionLevel? level, string? keepLayout) =>
        AlbumView.Read(album, refusal, collection, level, keepLayout, c => AlbumMetrics.Of(capi, c, (d, v) => naming.ValueName(c, d, v)));

    /// <summary>
    /// The page widened to the rows under it when they are wider (L6: the window followed the controls, the page stood narrower
    /// in it): laid out again with the room the controls take, in whole cells. Only ever wider, so it ends; the tabs aside or as a
    /// dropdown are decided again for each try, as the controls depend on them. Returns the row of controls for the page shown.
    /// </summary>
    private AlbumControls.Row Arrange(out bool tabsAside, out double tabsHeight)
    {
        while (true)
        {
            var pages = shown.Pages;
            tabsHeight = TabsHeight(pages);
            tabsAside = tabsHeight > 0 && tabsHeight <= WindowHeight(pages!, shown.Metrics!.Height, shown.Line != null);
            tabChoiceComplete = tabsHeight > 0 && !tabsAside ? AlbumChoices.TabsComplete(album, shown) : null;
            // The room the page leaves: a wider row shows the dropdowns' icons alone, if it can (L2c).
            double pageRoom = Math.Max(pages is { Pages.Count: > 0 } ? pages.Width + 2 * AlbumPageElement.PadOf(pages) : 0, AlbumHeader.MinWidth);
            var controls = controlRows.Build(AlbumChoices.Content(album, shown, page, tabChoiceComplete, naming), pageRoom);
            if (pages is not { Pages.Count: > 0 } || shown.Metrics is not { } metrics) return controls;
            int room = WholeCells(Math.Max(controls.Width, AlbumHeader.MinWidth) - 2 * AlbumPageElement.PadOf(pages), metrics.Cell);
            if (room <= metrics.Width) return controls;
            string? first = pages.Pages[page].Members.FirstOrDefault()?.Id;
            shown = shown.Wider(room);
            page = (first != null ? shown.Pages!.PageOf(first) : null) ?? 0;
        }
    }

    /// <summary>What is collected now, on the composed page and the tabs.</summary>
    private void ShowCollected()
    {
        pageElement?.Show(album);
        pageElement?.Highlight(search.Matcher());
        if (tabs != null) tabs.SetComplete(AlbumChoices.TabsComplete(album, shown));
        header.Show(SingleComposer, Facts());
        // The dropdown's names carry the ✓: a tab completed while the window is open composes it again.
        if (tabChoiceComplete != null && !tabChoiceComplete.SequenceEqual(AlbumChoices.TabsComplete(album, shown))) Compose();
    }

    private AlbumHeader.Facts Facts() => AlbumChoices.Facts(album, shown, mod.Config.MaxSheets);

    // --- Composing ---

    private void Compose()
    {
        pageElement?.OnGuiClosed(); // the old page's tooltip goes with it
        var controls = Arrange(out bool tabsAside, out double tabsHeight);
        var pages = shown.Pages;
        double y = GuiStyle.TitleBarHeight + 5;

        var content = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
        content.BothSizing = ElementSizing.FitToChildren;
        var dialogBounds = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);

        var composer = capi.Gui
            .CreateCompo("curiocatalogue-album", dialogBounds)
            .AddShadedDialogBG(content)
            .AddDialogTitleBar(naming.Title(album), () => TryClose());
        tabs = null;
        // Tabs at the side while they fit the tallest window the screen allows, the page stretched down to them; taller, they
        // become a dropdown in the row of controls (A4, the author; decided in Arrange).
        if (tabsAside) AddTabs(composer, pages!);
        double stretch = tabsAside ? Math.Max(0, tabsHeight - WindowHeight(pages!, pages!.Height, shown.Line != null)) : 0;
        composer.BeginChildElements(content);

        double width = Math.Max(Math.Max(pages == null ? 0 : pages.Width + 2 * AlbumPageElement.PadOf(pages), controls.Width), AlbumHeader.MinWidth);
        // The page buttons stand in the row of controls, in the middle of the room between its left and right parts (A4, the
        // author: between the search and the want list), when that room holds them; else in a row of their own, centred.
        bool pagerInRow = pages != null && pages.PagerAt(page).Count > 1 && controls.Left + AlbumControls.PagerWidth + controls.Right <= width;
        double pagerCentre = pagerInRow ? (controls.Left + width - controls.Right) / 2 : width / 2;
        var facts = Facts();

        if (shown.Line is { } text)
        {
            var lineBounds = ElementBounds.Fixed(0, y, width, 22);
            content.WithChildren(lineBounds);
            composer.AddStaticText(text, font, lineBounds);
            y += 26;
        }

        pageElement = null;
        bool hasPage = pages != null && pages.Pages.Count > 0;
        bool pagerAlone = hasPage && pages!.PagerAt(page).Count > 1 && !pagerInRow;
        double controlsY = hasPage ? y + pages!.Height + 2 * AlbumPageElement.PadOf(pages) + stretch + 6 + (pagerAlone ? Line + 8 : 0) : y;
        // The row of controls before the page and the page buttons: an open dropdown's list lies over them, and a click goes to
        // the first element that takes it (vsapi GuiComposer.cs:458#OnMouseDown, in the order added).
        controls.Add(composer, content, controlsY, width);
        if (hasPage)
        {
            // As wide as the window: a page with no frames stands centred in it, a group alone on its page has its frame to its edges (L6).
            var pageBounds = ElementBounds.Fixed(0, y, width, pages!.Height + 2 * AlbumPageElement.PadOf(pages) + stretch);
            content.WithChildren(pageBounds);
            composer.AddAlbumPage(pageBounds, pages, page, shown.Metrics!, naming.Look(shown), "page", out var element);
            element.Covered = controlRows.Covers;
            pageElement = element;
            // The full text of a name cut with "…" (A3b).
            foreach (var cut in element.CutTexts)
            {
                var hover = ElementBounds.Fixed(cut.X, y + cut.Y, cut.Width, cut.Height);
                content.WithChildren(hover);
                composer.AddAutoSizeHoverText(cut.Text, font, 300, hover);
            }
            y += pages.Height + 2 * AlbumPageElement.PadOf(pages) + stretch + 6;
            if (pagerAlone)
            {
                AddPager(composer, content, pages, pagerCentre, y);
                y += Line + 8;
            }
        }

        if (pagerInRow) AddPager(composer, content, pages!, pagerCentre, y);
        y += Line + 8;

        // The album's own row, at the bottom (A4: the author chose it over the one under the title).
        y += 2; // the stack of sheets reaches above the row
        header.Add(composer, content, y, width, facts);

        SetComposer(composer.EndChildElements());
        if (SingleComposer.GetTextInput("search") is { } input)
        {
            input.SetPlaceHolderText(Lang.Get("curiocatalogue:albumwindow-search"));
            input.SetValue(search.Text, setCaretPosToEnd: true);
        }
        SingleComposer.UnfocusOwnElements();
        header.Composed(SingleComposer, facts);
        ShowCollected();
    }

    private void AddTabs(GuiComposer composer, AlbumPages pages)
    {
        int? lit = pages.TabAt(page);
        var guiTabs = pages.Tabs.Select((t, i) => new GuiTab { Name = naming.TabName(shown.Collection!, pages, t), DataInt = i }).ToArray();
        // Outside the dialog on its left, as the handbook's (vssurvivalmod GuiDialogHandbook.cs:119#tabBounds).
        // 260: room for the longest ore name with its icon (L2c); the tabs stand right-aligned in it.
        var bounds = ElementBounds.Fixed(-260, GuiStyle.TitleBarHeight + TabsTop, 260, pages.Tabs.Count * TabHeight);
        var icons = AlbumNaming.TabIcons(pages).Select(code => DefinitionIcons.Find(capi.World, code)).ToArray();
        tabs = new AlbumTabs(capi, guiTabs, icons, bounds, OnTab);
        // Set after the constructor, which lights the first tab (vsapi GuiElementVerticalTabs.cs:52#Active).
        for (int i = 0; i < guiTabs.Length; i++) guiTabs[i].Active = i == lit;
        composer.AddInteractiveElement(tabs, "tabs");
    }

    private void AddPager(GuiComposer composer, ElementBounds content, AlbumPages pages, double centre, double y)
    {
        var (first, count) = pages.PagerAt(page);
        controlRows.AddPager(composer, content, page - first, count, step => Turn(page + step), centre, y);
    }

    // --- The level, pages, tabs, layouts ---

    private void OnLevel(string code, bool selected)
    {
        if (code.Length == 0 || album.Level == code) return;
        capi.Network.GetChannel(ModNetwork.Channel).SendPacket(new ChooseLevelRequest { Book = Shown(), Level = code });
    }

    /// <summary>Turns to a page of the tab shown (◀ ▶ do not leave the tab).</summary>
    private void Turn(int to)
    {
        if (shown.Pages is not { } pages || to == page) return;
        var (first, count) = pages.PagerAt(page);
        if (to < first || to >= first + count) return;
        page = to;
        Compose();
    }

    private void OnTab(int index, GuiTab tab)
    {
        if (shown.Pages is not { } pages) return;
        page = pages.Tabs[index].FirstPage;
        Compose(); // also when the page stays: the lit tabs are set again
    }

    private void OnTabChosen(string index, bool selected)
    {
        if (shown.Pages is not { } pages || !int.TryParse(index, out int i) || i < 0 || i >= pages.Tabs.Count) return;
        page = pages.Tabs[i].FirstPage;
        Compose();
    }

    private void OnLayout(string id, bool selected)
    {
        if (shown is not { Collection: not null, Level: not null, Pages: { } pages } || id == shown.Layout?.Id) return;
        shown.Choose(id);
        RelayOut(id, pages);
    }

    /// <summary>Lays the level out again and stays with the first piece of the page shown.</summary>
    private void RelayOut(string? layout, AlbumPages before)
    {
        string? first = before.Pages[page].Members.FirstOrDefault()?.Id;
        shown = Read(shown.Refused, shown.Collection, shown.Level, layout) with { Line = shown.Line };
        page = (first != null ? shown.Pages?.PageOf(first) : null) ?? 0;
        Compose();
    }

    // --- Search: the matches lit, the rest dimmed; Enter turns to the next page with a match (A2) ---

    private void OnSearch(string text)
    {
        if (search.Set(text)) pageElement?.Highlight(search.Matcher());
    }

    public override void OnKeyDown(KeyEvent args)
    {
        // A one-line input passes Enter on to the dialog (vsapi GuiElementEditableTextBase.cs:656#handled; A1).
        bool enter = args.KeyCode is (int)GlKeys.Enter or (int)GlKeys.KeypadEnter;
        if (enter && header.OnEnter())
        {
            args.Handled = true;
            return;
        }
        if (enter && SingleComposer?.GetTextInput("search") is { HasFocus: true } input && search.Matcher() is { } matches
            && shown.Pages?.NextPageWith(matches, page) is { } next)
        {
            args.Handled = true;
            if (next != page)
            {
                page = next;
                Compose();
                SingleComposer.FocusElement(SingleComposer.GetTextInput("search").TabIndex);
            }
            return;
        }
        base.OnKeyDown(args);
    }

    /// <summary>
    /// Escape while the name is edited goes back to the label, and with a dropdown open closes its list (L2c); either keeps the
    /// window open. False then: the game takes true for "closed" and steps back in its list of open dialogs (decompiled
    /// GuiManager.OnEscapePressed, <c>i--</c>), which would call this again and again.
    /// </summary>
    public override bool OnEscapePressed() => !header.Cancel() && !controlRows.CloseList() && base.OnEscapePressed();

    // --- Actions: requests to the server about the album as shown ---

    private void OnRename(string name) =>
        capi.Network.GetChannel(ModNetwork.Channel).SendPacket(new RenameLedgerRequest { Name = name, Book = Shown() });

    private bool OnWantList()
    {
        capi.Network.GetChannel(ModNetwork.Channel).SendPacket(new MakeWantListRequest { Book = Shown() });
        return true;
    }

    private void OnStartOver()
    {
        var item = Shown();
        new ConfirmDialog(capi, Lang.Get("curiocatalogue:confirm-restart"), ok =>
        {
            if (ok) capi.Network.GetChannel(ModNetwork.Channel).SendPacket(new ClearLedgerRequest { Book = item });
        }).TryOpen();
    }

    public override void OnGuiClosed()
    {
        pageElement?.OnGuiClosed();
        base.OnGuiClosed();
        BookWindow.Closed(this);
    }
}
