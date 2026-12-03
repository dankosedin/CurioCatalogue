using System.Collections.Immutable;
using CurioCatalogue.Core;

namespace CurioCatalogue.Core.Tests;

/// <summary>
/// The album window's pages as data (docs/archive/plans-0.2/2026-11-04-album-view.md, A2, "The view on paper"): whole groups in order, side
/// by side then under each other; a group larger than a page cut by lines; tables of the values that occur; a picture's shape;
/// tabs with pages of their own; search. On made-up collections with round sizes: a cell 10, a heading line 5, a gap 2.
/// </summary>
public class AlbumPagesTests
{
    private static PageMetrics Metrics(int width, int height, int minGroupWidth = 0) =>
        new(width, height, Cell: 10, Heading: 5, Gap: 2, TextHeadingWidth: 30, MinGroupWidth: minGroupWidth);

    private static Dictionary<string, string> V(params (string, string)[] values) => values.ToDictionary(v => v.Item1, v => v.Item2);

    private static DefinedCollection Built(CollectionDefinition definition, IEnumerable<SourcePoint> points) =>
        DefinedCollection.Build(definition, points) switch
        {
            CollectionBuild.Built b => b.Collection,
            CollectionBuild.Invalid i => throw new Xunit.Sdk.XunitException("Invalid: " + string.Join("; ", i.Errors)),
            _ => throw new InvalidOperationException(),
        };

    private static AlbumPages Pages(DefinedCollection c, string level, string layout, PageMetrics m)
    {
        var l = c.Level(level)!;
        return AlbumPages.Build(c, l, l.Layouts.Single(x => x.Id == layout), m);
    }

    private static string[][] GroupsByPage(AlbumPages pages) =>
        pages.Pages.Select(p => p.Groups.Select(g => string.Join("/", g.Group.Values) + (g.Continued ? "+" : "")).ToArray()).ToArray();

    private static (int, int) At(GroupBox box, string memberId)
    {
        var cell = box.Cells.Single(c => c.Member.Id == memberId);
        return (cell.X, cell.Y);
    }

    // --- Tapestries: pictures as their own shape; ambush 3×1, salvation 2×2, notice 1×1 ---

    private static SourcePoint Piece(string piece, string picture, int x, int y) =>
        new(piece, V(("picture", picture), ("piece", piece)), new ItemKey(CollectibleKind.Block, "game:tapestry-north", piece), piece,
            V(("x", x.ToString()), ("y", y.ToString())));

    private static readonly DefinedCollection Tapestries = Built(
        new CollectionDefinition("tapestries",
            [new DimensionDef("picture", []), new DimensionDef("piece", [])],
            [new LevelDef("pieces", ["piece"], new Dictionary<string, Drop> { ["picture"] = Drop.Any },
                [new LayoutDef("pictures", ["picture"], new Arrangement.Shape())])],
            [], []),
        [
            Piece("ambush1", "ambush", 1, 1), Piece("ambush2", "ambush", 2, 1), Piece("ambush3", "ambush", 3, 1),
            Piece("salvation11", "salvation", 1, 1), Piece("salvation21", "salvation", 1, 2),
            Piece("salvation12", "salvation", 2, 1), Piece("salvation22", "salvation", 2, 2),
            Piece("notice", "notice", 1, 1),
        ]);

    [Fact]
    public void A_picture_is_laid_out_as_its_shape_under_its_heading()
    {
        var pages = Pages(Tapestries, "pieces", "pictures", Metrics(100, 100));
        var salvation = pages.Pages[0].Groups.Single(g => g.Group.Values[0] == "salvation");

        Assert.Equal((20, 25, 5), (salvation.Width, salvation.Height, salvation.HeadingHeight));
        Assert.Equal((salvation.X, salvation.Y + 5), At(salvation, "salvation11"));
        Assert.Equal((salvation.X + 10, salvation.Y + 5), At(salvation, "salvation12"));
        Assert.Equal((salvation.X, salvation.Y + 15), At(salvation, "salvation21"));
    }

    // --- By size (R7): a dimension with no name key makes tabs when it says so ---

    private static DefinedCollection BySize(bool tabs) => Built(
        new CollectionDefinition("tapestries",
            [new DimensionDef("picture", []), new DimensionDef("piece", []), new DimensionDef("size", ["1x1", "3x1", "2x2"], Tabs: tabs)],
            [new LevelDef("pieces", ["piece"], new Dictionary<string, Drop> { ["picture"] = Drop.Any, ["size"] = Drop.Any },
                [new LayoutDef("bysize", ["size", "picture"], new Arrangement.Shape())])],
            [], []),
        [
            Sized("ambush1", "ambush", 1, "3x1"), Sized("ambush2", "ambush", 2, "3x1"), Sized("ambush3", "ambush", 3, "3x1"),
            Sized("salvation", "salvation", 1, "2x2"), Sized("notice", "notice", 1, "1x1"),
        ]);

    private static SourcePoint Sized(string piece, string picture, int x, string size) =>
        new(piece, V(("picture", picture), ("piece", piece), ("size", size)), new ItemKey(CollectibleKind.Block, "game:tapestry-north", piece), piece,
            V(("x", x.ToString()), ("y", "1")));

    [Fact]
    public void A_dimension_with_tabs_makes_tabs_without_a_name_key_in_the_order_of_its_values()
    {
        var pages = Pages(BySize(tabs: true), "pieces", "bysize", Metrics(25, 15));

        Assert.Equal("size", pages.TabDimension!.Code);
        Assert.Equal(["1x1", "3x1", "2x2"], pages.Tabs.Select(t => t.Value).ToArray());
        Assert.Equal(1, pages.HeadingFrom);
    }

    [Fact]
    public void Without_tabs_a_dimension_with_no_name_key_makes_none()
    {
        Assert.Empty(Pages(BySize(tabs: false), "pieces", "bysize", Metrics(25, 15)).Tabs);
    }

    // --- A level with no members (the config's Exclude: ["*"]; R1, T1/G2.3) ---

    [Fact]
    public void A_level_with_no_members_has_one_empty_page_so_that_a_page_index_always_reads()
    {
        var none = Built(
            new CollectionDefinition("tapestries",
                [new DimensionDef("picture", []), new DimensionDef("piece", [])],
                [new LevelDef("pieces", ["piece"], new Dictionary<string, Drop> { ["picture"] = Drop.Any },
                    [new LayoutDef("pictures", ["picture"], new Arrangement.Shape())])],
                [], []),
            []);

        var pages = Pages(none, "pieces", "pictures", Metrics(100, 100));

        var only = Assert.Single(pages.Pages);
        Assert.Empty(only.Groups);
        Assert.Empty(only.Members);
        Assert.Equal((0, 1), pages.PagerAt(0));
        Assert.Null(pages.PageOf("ambush1"));
        Assert.Null(only.CellAt(0, 0, 10));
    }
    [Fact]
    public void Groups_stand_side_by_side_while_they_fit_the_width_then_on_the_next_line()
    {
        // ambush 30 + gap 2 + salvation 20 = 52 > 50: salvation goes under ambush (15 high), notice beside it, at 22 and then
        // moved right by salvation's share of the 18 left on the line (9, frames stretched: L11).
        var page = Pages(Tapestries, "pieces", "pictures", Metrics(50, 100)).Pages.Single();

        Assert.Equal(
            [("ambush", 0, 0), ("salvation", 0, 17), ("notice", 31, 17)],
            page.Groups.Select(g => (g.Group.Values[0], g.Frame.X, g.Frame.Y)).ToArray());
    }

    [Fact]
    public void A_group_that_does_not_fit_what_is_left_of_a_page_starts_the_next_one_whole()
    {
        // Height 35: ambush (15) on the first line; salvation (25) would end at 17 + 25 = 42. Two of its lines would fit (17 + 5 +
        // 10 = 32), but a group no larger than a page is never cut.
        var pages = Pages(Tapestries, "pieces", "pictures", Metrics(50, 35));

        Assert.Equal([["ambush"], ["salvation", "notice"]], GroupsByPage(pages));
        Assert.Equal(25, pages.Height);
    }

    [Fact]
    public void A_narrow_group_with_a_heading_is_as_wide_as_its_heading_needs()
    {
        var notice = Pages(Tapestries, "pieces", "pictures", Metrics(100, 100, minGroupWidth: 25)).Pages[0].Groups
            .Single(g => g.Group.Values[0] == "notice");

        Assert.Equal(25, notice.Width);
    }

    // --- Crystals, made up: grade × ore × rock, some points missing; ores have names, rocks an icon, grades neither ---

    private static readonly string[] Grades = ["poor", "rich"], Ores = ["copper", "tin", "iron"], Rocks = ["granite", "basalt", "slate"];

    private static readonly CollectionDefinition CrystalsDefinition =
        new("crystals",
            [
                new DimensionDef("grade", Grades),
                new DimensionDef("ore", Ores, NameKey: "game:ore-{value}"),
                new DimensionDef("rock", Rocks, NameKey: "game:rock-{value}", Icon: "game:rock-{value}"),
            ],
            [
                new LevelDef("richest", ["ore"], new Dictionary<string, Drop> { ["grade"] = Drop.Max, ["rock"] = Drop.Any },
                    [new LayoutDef("order", [], new Arrangement.InOrder())]),
                new LevelDef("all", ["grade", "ore", "rock"], new Dictionary<string, Drop>(),
                [
                    new LayoutDef("by-ore", ["ore"], new Arrangement.Table("grade", "rock")),
                    new LayoutDef("by-rock", ["rock"], new Arrangement.Table("grade", "ore")),
                ]),
            ],
            [], []);

    private static readonly SourcePoint[] CrystalPoints = (
        from g in Grades
        from o in Ores
        from r in Rocks
        // Tin never in slate; iron only in basalt and only poor.
        where !(o == "tin" && r == "slate") && !(o == "iron" && (r != "basalt" || g != "poor"))
        let code = $"crystal-{g}-{o}-{r}"
        select new SourcePoint(code, V(("grade", g), ("ore", o), ("rock", r)), new ItemKey(CollectibleKind.Item, "game:" + code, ""), code))
        .ToArray();

    private static readonly DefinedCollection Crystals = Built(CrystalsDefinition, CrystalPoints);

    [Fact]
    public void A_table_with_its_rows_reversed_has_the_highest_value_on_top_and_its_members_in_that_order()
    {
        // The crystals' grades, richest on top (L2b): the layout reverses the rows, the dimension keeps its order for max.
        var definition = CrystalsDefinition with
        {
            Levels = CrystalsDefinition.Levels
                .Select(l => l with { Layouts = l.Layouts.Select(y => y.Arrange is Arrangement.Table t ? y with { Arrange = t with { ReverseRows = true } } : y).ToList() })
                .ToList(),
        };
        var collection = Built(definition, CrystalPoints);
        var tin = Pages(collection, "all", "by-ore", Metrics(200, 200)).Pages[0].Groups.Single(g => g.Group.Values[0] == "tin");

        Assert.Equal([("rich", 15), ("poor", 25)],
            tin.Headings.Where(h => h.Dimension.Code == "grade").Select(h => (h.Value, h.Y - tin.Y)).OrderBy(h => h.Item2).ToArray());
        Assert.Equal((tin.X + 40, tin.Y + 15), At(tin, "rich-tin-basalt"));
        // The group's members, in the order taking new follows: rich before poor, by rock within each.
        Assert.Equal(["rich-tin-granite", "rich-tin-basalt", "poor-tin-granite", "poor-tin-basalt"], tin.Group.Members.Select(m => m.Id));
        // The richest of each ore is still the rich crystal: the dimension's order is unchanged.
        Assert.Equal("rich", collection.Level("richest")!.Find("copper")!.Values["grade"]);
    }

    [Fact]
    public void A_dimension_with_icons_only_by_its_table_is_headed_by_icons_a_cell_large()
    {
        // The ores given icons by a table alone, no template (L2b): by rock, the ore columns are a cell high, not a line of words.
        var definition = CrystalsDefinition with
        {
            Dimensions = CrystalsDefinition.Dimensions
                .Select(d => d.Code == "ore" ? d with { Icons = new Dictionary<string, string> { ["copper"] = "game:nugget-nativecopper" } } : d)
                .ToList(),
        };
        var basalt = Pages(Built(definition, CrystalPoints), "all", "by-rock", Metrics(200, 200)).Pages[0].Groups.Single(g => g.Group.Values[0] == "basalt");

        Assert.All(basalt.Headings.Where(h => h.Dimension.Code == "ore"), h => Assert.Equal((5, 10), (h.Y - basalt.Y, h.Height)));
        Assert.Equal(5 + 10, basalt.Headings.Where(h => h.Dimension.Code == "grade").Min(h => h.Y) - basalt.Y);
    }

    [Fact]
    public void A_table_has_only_the_values_that_occur_in_its_group_and_no_cell_where_no_member_is()
    {
        var tin = Pages(Crystals, "all", "by-ore", Metrics(200, 200)).Pages[0].Groups.Single(g => g.Group.Values[0] == "tin");

        // Rows by grade in words (30 wide), columns by rock as icons (a cell high): granite and basalt, no slate.
        Assert.Equal(
            [("grade", "poor", 0, 15), ("grade", "rich", 0, 25), ("rock", "granite", 30, 5), ("rock", "basalt", 40, 5)],
            tin.Headings.Select(h => (h.Dimension.Code, h.Value, h.X - tin.X, h.Y - tin.Y)).OrderBy(h => h.Item1).ThenBy(h => h.Item4).ThenBy(h => h.Item3).ToArray());
        Assert.Equal((50, 35), (tin.Width, tin.Height));
        Assert.Equal(4, tin.Cells.Count);
        Assert.Equal((tin.X + 40, tin.Y + 25), At(tin, "rich-tin-basalt"));
    }

    [Fact]
    public void A_point_of_the_table_with_no_member_is_left_empty()
    {
        // By rock: basalt has copper, tin and iron, but iron only poor.
        var basalt = Pages(Crystals, "all", "by-rock", Metrics(200, 200)).Pages[0].Groups.Single(g => g.Group.Values[0] == "basalt");

        Assert.Equal(5, basalt.Cells.Count);
        Assert.DoesNotContain(basalt.Cells, c => c.Member.Id == "rich-iron-basalt");
        // Columns by ore in words: a heading line high, not a cell.
        Assert.Equal(5 + 5, basalt.Cells.Min(c => c.Y) - basalt.Y);
    }

    [Fact]
    public void A_table_wider_than_the_page_widens_the_page()
    {
        var pages = Pages(Crystals, "all", "by-ore", Metrics(40, 200));

        Assert.Equal(60, pages.Width); // 30 for the grades, three rocks of copper.
    }

    [Fact]
    public void A_group_larger_than_a_page_goes_on_over_the_next_pages_by_lines_repeating_its_column_headings()
    {
        // Copper: heading 5 + rocks 10 + two grade lines of 10 = 35; a page of 25 holds the heading, the rocks and one line.
        var pages = Pages(Crystals, "all", "by-ore", Metrics(200, 25));
        var copper = pages.Pages.Take(2).Select(p => p.Groups.Single(g => g.Group.Values[0] == "copper")).ToArray();

        Assert.Equal([false, true], copper.Select(g => g.Continued).ToArray());
        Assert.All(copper, part => Assert.Equal(3, part.Headings.Count(h => h.Dimension.Code == "rock")));
        Assert.Equal(["poor-copper-granite", "poor-copper-basalt", "poor-copper-slate"], copper[0].Cells.Select(c => c.Member.Id).ToArray());
        Assert.Equal((0, 15), At(copper[1], "rich-copper-granite") switch { var (x, y) => (x - 30, y) });
        Assert.Equal(copper[0].Group, copper[1].Group);
    }

    [Fact]
    public void Members_in_order_wrap_to_the_page_and_a_layout_without_groups_has_no_heading()
    {
        var group = Pages(Crystals, "richest", "order", Metrics(25, 100)).Pages.Single().Groups.Single();

        Assert.Equal(0, group.HeadingHeight);
        Assert.Equal([(0, 0), (10, 0), (0, 10)], group.Cells.Select(c => (c.X, c.Y)).ToArray());
        Assert.Equal((20, 20), (group.Width, group.Height));
    }

    /// <summary>Members in order only, <paramref name="count"/> of them (crystals' `richest` has 16, butterflies 169).</summary>
    private static DefinedCollection Numbers(int count)
    {
        string[] values = Enumerable.Range(1, count).Select(i => "n" + i).ToArray();
        return Built(
            new CollectionDefinition("numbers", [new DimensionDef("n", values)],
                [new LevelDef("all", ["n"], new Dictionary<string, Drop>(), [new LayoutDef("order", [], new Arrangement.InOrder())])],
                [], []),
            values.Select(v => new SourcePoint(v, V(("n", v)), new ItemKey(CollectibleKind.Item, "game:" + v, ""), v)));
    }

    [Theory]
    [InlineData(16, 120, new[] { 8, 8 })] // `richest` (L6): 12 + 4 would leave the second line a third full
    [InlineData(25, 120, new[] { 9, 9, 7 })] // a grid: only the last line is shorter
    [InlineData(24, 120, new[] { 12, 12 })]
    [InlineData(5, 120, new[] { 5 })]
    public void Members_in_order_spread_evenly_over_the_lines_the_width_needs(int count, int width, int[] perLine)
    {
        var pages = Pages(Numbers(count), "all", "order", Metrics(width, 1000));
        var group = pages.Pages.Single().Groups.Single();

        Assert.Equal(perLine, group.Cells.GroupBy(c => c.Y).Select(l => l.Count()).ToArray());
        Assert.Equal(perLine[0] * 10, group.Width);
        Assert.Equal((width, perLine[0] * 10), (pages.Width, pages.UsedWidth));
    }

    [Fact]
    public void The_used_width_is_the_widest_page_s_and_never_more_than_the_groups_take()
    {
        // Ambush 30 + 2 + salvation 20 + 2 + notice 10 = 64 on a page of 100.
        var pages = Pages(Tapestries, "pieces", "pictures", Metrics(100, 100));

        Assert.Equal((100, 64), (pages.Width, pages.UsedWidth));
    }

    // --- Frames stretched over the page (L11): no light patches between them ---

    private static (string, Box)[] Frames(AlbumPage page) => page.Groups.Select(g => (g.Group.Values[0], g.Frame)).ToArray();

    [Fact]
    public void Frames_on_a_line_are_as_tall_as_the_tallest_and_share_the_room_left_on_its_right()
    {
        // Width 56: ambush 30 (15 high) + 2 + salvation 20 (25 high) = 52, the 4 left shared 2 + 2; notice on the last line,
        // alone, to the page's width and down to its bottom (27 + 15 = 42, the page's height).
        var pages = Pages(Tapestries, "pieces", "pictures", Metrics(56, 100));

        Assert.Equal(
            [("ambush", new Box(0, 0, 32, 25)), ("salvation", new Box(34, 0, 22, 25)), ("notice", new Box(0, 27, 56, 15))],
            Frames(pages.Pages.Single()));
    }

    [Fact]
    public void Frames_of_a_page_s_last_line_reach_down_to_the_tallest_page_s_bottom()
    {
        // Height 35: ambush alone (15 high) on the first page, salvation (25) and notice on the second: the pages are 25 high.
        var pages = Pages(Tapestries, "pieces", "pictures", Metrics(50, 35));

        Assert.Equal(25, pages.Height);
        Assert.Equal([("ambush", new Box(0, 0, 50, 25))], Frames(pages.Pages[0]));
        Assert.Equal([("salvation", new Box(0, 0, 29, 25)), ("notice", new Box(31, 0, 19, 25))], Frames(pages.Pages[1]));
    }

    [Fact]
    public void A_picture_stands_in_the_middle_of_its_frame()
    {
        var ambush = Pages(Tapestries, "pieces", "pictures", Metrics(56, 100)).Pages.Single().Groups.Single(g => g.Group.Values[0] == "ambush");

        // Its frame 32 × 25, the picture 30 × 15 (with its heading line): 1 to the right and 5 down, its cells with it.
        Assert.Equal(new Box(0, 0, 32, 25), ambush.Frame);
        Assert.Equal((1, 5), (ambush.X, ambush.Y));
        Assert.Equal((1, 10), At(ambush, "ambush1"));
    }

    [Fact]
    public void A_picture_narrower_than_its_name_stands_in_the_middle_of_its_frame_too()
    {
        // Groups at least 25 wide for their names: ambush 30, salvation 25, notice 25 at 59; the 16 left shared 5, 5, 6, so
        // notice (one piece of 10) has a frame from 69 to 100, its piece at 69 + (31 - 10) / 2 = 79, not in the middle of its 25.
        var notice = Pages(Tapestries, "pieces", "pictures", Metrics(100, 100, minGroupWidth: 25)).Pages.Single().Groups
            .Single(g => g.Group.Values[0] == "notice");

        Assert.Equal(new Box(69, 0, 31, 25), notice.Frame);
        Assert.Equal((79, 10), At(notice, "notice"));
    }

    [Fact]
    public void A_table_stands_at_its_frame_s_top_left()
    {
        // Crystals by ore: tables of different sizes side by side, so their frames are wider or taller than they are.
        var groups = Pages(Crystals, "all", "by-ore", Metrics(200, 500)).Pages.SelectMany(p => p.Groups).ToList();

        Assert.Contains(groups, g => g.Frame.Width > g.Width || g.Frame.Height > g.Height);
        Assert.All(groups, g => Assert.Equal((g.Frame.X, g.Frame.Y), (g.X, g.Y)));
    }

    [Fact]
    public void Groups_with_no_heading_have_no_frame_to_stretch()
    {
        var group = Pages(Numbers(5), "all", "order", Metrics(120, 1000)).Pages.Single().Groups.Single();

        Assert.Equal(new Box(0, 0, 50, 10), group.Frame);
    }

    // --- Tabs ---

    [Fact]
    public void No_tabs_when_everything_fits_one_page_nor_for_a_grouping_without_names()
    {
        Assert.Empty(Pages(Crystals, "all", "by-ore", Metrics(200, 500)).Tabs);
        Assert.Empty(Pages(Tapestries, "pieces", "pictures", Metrics(50, 30)).Tabs);
    }

    [Fact]
    public void A_tab_has_pages_of_its_own_though_its_groups_would_share_a_page()
    {
        // Copper 60 wide, tin 50, iron 40: all together copper and tin would stand side by side (35 high), iron on a second page.
        var pages = Pages(Crystals, "all", "by-ore", Metrics(130, 60));

        Assert.Equal("ore", pages.TabDimension!.Code);
        Assert.Equal([["copper"], ["tin"], ["iron"]], GroupsByPage(pages));
        Assert.Equal([("copper", 0, 1), ("tin", 1, 1), ("iron", 2, 1)], pages.Tabs.Select(t => (t.Value, t.FirstPage, t.PageCount)).ToArray());
        Assert.Equal(1, pages.TabAt(1));
    }

    [Fact]
    public void Inside_tabs_a_group_s_heading_leaves_the_tab_s_dimension_to_the_tab_when_it_has_more()
    {
        // By ore, then grade (the butterflies' family, then species, L4a): the tab names the ore, the frame the grade alone.
        var definition = CrystalsDefinition with
        {
            Levels = CrystalsDefinition.Levels
                .Select(l => l.Id != "all" ? l : l with { Layouts = [.. l.Layouts, new LayoutDef("by-ore-grade", ["ore", "grade"], new Arrangement.InOrder())] })
                .ToList(),
        };
        var collection = Built(definition, CrystalPoints);

        Assert.Equal(1, Pages(collection, "all", "by-ore-grade", Metrics(40, 30)).HeadingFrom);
        // No tabs (all on one page): the heading names both. One grouping dimension: the frame keeps it, though the tab says it too.
        Assert.Equal(0, Pages(collection, "all", "by-ore-grade", Metrics(200, 500)).HeadingFrom);
        Assert.Equal(0, Pages(collection, "all", "by-ore", Metrics(130, 60)).HeadingFrom);
    }

    [Fact]
    public void The_page_buttons_turn_the_pages_of_the_tab_and_without_tabs_all_pages()
    {
        // A page of 25: copper (35 high) and tin (35) take two pages each, iron (25) one.
        var pages = Pages(Crystals, "all", "by-ore", Metrics(200, 25));

        Assert.Equal([["copper"], ["copper+"], ["tin"], ["tin+"], ["iron"]], GroupsByPage(pages));
        Assert.Equal([(0, 2), (0, 2), (2, 2), (2, 2), (4, 1)], Enumerable.Range(0, 5).Select(pages.PagerAt).ToArray());

        var untabbed = Pages(Tapestries, "pieces", "pictures", Metrics(30, 15));
        Assert.Empty(untabbed.Tabs);
        Assert.Null(untabbed.TabAt(1));
        Assert.Equal((0, untabbed.Pages.Count), untabbed.PagerAt(1));
    }

    [Fact]
    public void A_tab_is_complete_when_all_its_members_are_collected()
    {
        var iron = Pages(Crystals, "all", "by-ore", Metrics(130, 60)).Tabs.Single(t => t.Value == "iron");

        Assert.False(iron.IsComplete(ImmutableHashSet<string>.Empty));
        Assert.True(iron.IsComplete(ImmutableHashSet.Create("poor-iron-basalt")));
        Assert.Equal(1, iron.Groups[0].CollectedCount(ImmutableHashSet.Create("poor-iron-basalt", "poor-tin-basalt")));
    }

    [Fact]
    public void A_tab_of_several_groups_is_complete_only_when_all_of_them_are()
    {
        // By ore, then grade: the copper tab has a group of poor copper and one of rich.
        var definition = CrystalsDefinition with
        {
            Levels = CrystalsDefinition.Levels
                .Select(l => l.Id != "all" ? l : l with { Layouts = [.. l.Layouts, new LayoutDef("by-ore-grade", ["ore", "grade"], new Arrangement.InOrder())] })
                .ToList(),
        };
        var copper = Pages(Built(definition, CrystalPoints), "all", "by-ore-grade", Metrics(40, 30)).Tabs.Single(t => t.Value == "copper");
        var poor = ImmutableHashSet.Create("poor-copper-granite", "poor-copper-basalt", "poor-copper-slate");

        Assert.Equal(2, copper.Groups.Count);
        Assert.False(copper.IsComplete(poor));
        Assert.True(copper.IsComplete(poor.Union(["rich-copper-granite", "rich-copper-basalt", "rich-copper-slate"])));
    }

    // --- Search and turning to a member ---

    [Fact]
    public void Search_turns_to_the_next_page_with_a_match_going_round_and_ending_with_the_page_itself()
    {
        var pages = Pages(Crystals, "all", "by-ore", Metrics(130, 60));
        bool Tin(Member m) => m.Values["ore"] == "tin";

        Assert.Equal(1, pages.NextPageWith(Tin, 0));
        Assert.Equal(1, pages.NextPageWith(Tin, 2));
        Assert.Equal(1, pages.NextPageWith(Tin, 1));
        Assert.Equal(2, pages.NextPageWith(m => m.Values["ore"] != "tin", 0));
        Assert.Null(pages.NextPageWith(_ => false, 0));
        Assert.Equal(1, pages.NextPageWith(m => m.Id == "rich-tin-basalt", 0)); // one match among the page's members
        Assert.Equal(2, pages.PageOf("poor-iron-basalt"));
        Assert.Equal(0, pages.PageOf("poor-copper-granite"));
        Assert.Null(pages.PageOf("rich-iron-basalt"));
    }

    // --- What a cell shows ---

    [Fact]
    public void A_collected_cell_shows_the_stack_put_in_and_a_missing_one_the_members_stacks()
    {
        var level = Crystals.Level("richest")!;
        var copper = level.Find("copper")!;
        var album = Album.New(Crystals, 5, "").ChooseLevel(Crystals, "richest") switch
        {
            LevelChoice.Chosen c => c.Album,
            _ => throw new InvalidOperationException(),
        };

        Assert.Equal(["crystal-rich-copper-granite", "crystal-rich-copper-basalt", "crystal-rich-copper-slate"], album.StacksToShow(copper));
        var collected = album.Collect([(copper.Id, new FilledBy(copper.Fillers[1], "the basalt one put in"))]);
        Assert.Equal(["the basalt one put in"], collected.StacksToShow(copper));
    }

    // --- The mouse over a page (A3b: the element finds what is under the mouse here) ---

    [Fact]
    public void A_point_finds_the_cell_it_is_in_and_cells_stand_edge_to_edge()
    {
        // Ambush at (0, 0), its frame no larger on a page of its width: its heading 5 high, then three cells 10 wide in a row.
        var page = Pages(Tapestries, "pieces", "pictures", Metrics(30, 100)).Pages.Single();

        Assert.Equal("ambush1", page.CellAt(0, 5, 10)?.Member.Id);
        Assert.Equal("ambush1", page.CellAt(9, 14, 10)?.Member.Id);
        Assert.Equal("ambush2", page.CellAt(10, 5, 10)?.Member.Id);
        Assert.Null(page.CellAt(5, 4, 10)); // the heading
        Assert.Null(page.CellAt(5, 15, 10)); // the gap under the picture
    }

    [Fact]
    public void A_point_of_a_table_with_no_member_is_background_and_a_heading_is_found_by_its_box()
    {
        // Iron: one row (poor) and one column (basalt). By rock, basalt's table has copper, tin and iron as columns, and only
        // poor iron; rich iron is background.
        var basalt = Pages(Crystals, "all", "by-rock", Metrics(200, 200)).Pages.Single(p => p.Groups.Any(g => g.Group.Values[0] == "basalt"));
        var box = basalt.Groups.Single(g => g.Group.Values[0] == "basalt");
        var richTin = box.Cells.Single(c => c.Member.Id.Contains("rich") && c.Member.Id.Contains("tin"));
        int ironX = box.Headings.Single(h => h.Value == "iron").X;

        Assert.Null(basalt.CellAt(ironX + 1, richTin.Y + 1, 10));
        Assert.Equal("iron", basalt.HeadingAt(ironX + 1, box.Y + 5)?.Value);
        Assert.Equal("rich", basalt.HeadingAt(box.X + 1, richTin.Y + 1)?.Value);
    }

    // --- Review 0.2 (teammate), R1a: what a definition or the config can make of a page ---

    [Fact]
    public void A_reversed_table_puts_a_value_its_dimension_does_not_list_at_the_bottom_where_it_ranks()
    {
        // A mod adds a grade "trace" the definition does not list: it "comes last and ranks lowest" (DimensionOrder), so with
        // the rows highest first (README: "reverseRows: true the highest row first") its row belongs at the bottom.
        var definition = CrystalsDefinition with
        {
            Levels = [CrystalsDefinition.Levels[1] with
            {
                Layouts = [new LayoutDef("by-ore", ["ore"], new Arrangement.Table("grade", "rock", ReverseRows: true))],
            }],
        };
        var points = CrystalPoints.Append(new SourcePoint("crystal-trace-copper-granite", V(("grade", "trace"), ("ore", "copper"), ("rock", "granite")),
            new ItemKey(CollectibleKind.Item, "game:crystal-trace-copper-granite", ""), "trace"));
        var collection = Built(definition, points);
        var copper = Pages(collection, "all", "by-ore", Metrics(200, 200)).Pages[0].Groups.Single(g => g.Group.Values[0] == "copper");

        Assert.Equal(["rich", "poor", "trace"],
            copper.Headings.Where(h => h.Dimension.Code == "grade").OrderBy(h => h.Y).Select(h => h.Value));
        // The group's members take the same order as the rows.
        Assert.Equal("trace", copper.Group.Members.Last().Values["grade"]);
    }

    // --- Pages to their edges (mutation, X3): groups that just fit, and groups cut over pages ---

    /// <summary>Groups `a`, `b`, … of members in order, as many members as <paramref name="sizes"/> says; each group has a heading.</summary>
    private static DefinedCollection Groups(int[] sizes)
    {
        var groups = sizes.Select((size, i) => (Name: ((char)('a' + i)).ToString(), Size: size)).ToArray();
        return Built(
            new CollectionDefinition("groups", [new DimensionDef("g", []), new DimensionDef("n", [])],
                [new LevelDef("all", ["n"], new Dictionary<string, Drop> { ["g"] = Drop.Any },
                    [new LayoutDef("groups", ["g"], new Arrangement.InOrder())])],
                [], []),
            from g in groups
            from j in Enumerable.Range(1, g.Size)
            let n = $"{g.Name}{j:00}"
            select new SourcePoint(n, V(("g", g.Name), ("n", n)), new ItemKey(CollectibleKind.Item, "game:" + n, ""), n));
    }

    /// <summary>Each page's groups as "name:x,y,width×height", a part after the first marked "+"; pages split by " | ".</summary>
    private static string Layout(AlbumPages pages) =>
        string.Join(" | ", pages.Pages.Select(p => string.Join(" ", p.Groups.Select(g =>
            $"{g.Group.Values[0]}{(g.Continued ? "+" : "")}:{g.X},{g.Y},{g.Width}x{g.Height}"))));

    // A cell 10, a heading 5, a gap 2; a page 59 wide holds 5 cells a line: 1 member is 10×15, 3 are 30×15, 11 are 4 + 4 + 3
    // (40×35), 16 are four lines of 4 (40×45).
    [Theory]
    [InlineData(new[] { 3, 2, 11 }, 52, 52, "a:0,0,30x15 b:32,0,20x15 c:0,17,40x35")] // a line to its last unit, a page to its last unit
    [InlineData(new[] { 3, 11 }, 52, 35, "a:0,0,30x15 | b:0,0,40x35")] // as high as a page: never cut, on the next page whole
    [InlineData(new[] { 1, 16 }, 59, 35, "a:0,0,10x15 b:0,17,40x15 | b+:0,0,40x35")] // cut under the line it would stand beside; three lines fill a page
    [InlineData(new[] { 1, 16 }, 59, 30, "a:0,0,10x15 | b:0,0,40x25 | b+:0,0,40x25")] // no room for a line under the first: from the next page
    [InlineData(new[] { 16 }, 59, 30, "a:0,0,40x25 | a+:0,0,40x25")] // cut from the top of a page
    [InlineData(new[] { 16, 1 }, 59, 30, "a:0,0,40x25 | a+:0,0,40x25 b:45,0,10x15")] // the next group beside the last part (moved by the frames' share)
    [InlineData(new[] { 16 }, 59, 12, "a:0,0,40x15 | a+:0,0,40x15 | a+:0,0,40x15 | a+:0,0,40x15")] // a line taller than a page: one a page
    [InlineData(new[] { 1, 1 }, 59, 12, "a:0,0,10x15 | b:0,0,10x15")] // a group of one line taller than a page: whole, a page each
    public void Groups_fill_a_line_and_a_page_to_the_last_unit_and_one_larger_than_a_page_is_cut_by_lines(int[] sizes, int width, int height, string layout)
    {
        Assert.Equal(layout, Layout(Pages(Groups(sizes), "all", "groups", Metrics(width, height))));
    }

    [Fact]
    public void A_part_of_a_picture_with_no_piece_in_it_stands_as_it_is()
    {
        // A picture of pieces at (1, 1) and (1, 3): its middle line has none. A page holds its heading and one line.
        var gap = Built(Tapestries.Definition, [Piece("top", "gap", 1, 1), Piece("bottom", "gap", 1, 3)]);

        var pages = Pages(gap, "pieces", "pictures", Metrics(10, 15));

        Assert.Equal([1, 0, 1], pages.Pages.Select(p => p.Groups.Single().Cells.Count).ToArray());
        Assert.Equal(new Box(0, 0, 10, 15), pages.Pages[1].Groups.Single().Frame);
    }

    [Fact]
    public void A_table_s_rows_headed_by_icons_are_a_cell_wide()
    {
        // By ore, rocks (icons) as rows, grades (words) as columns: copper is 10 + 2 × 10 wide, not 30 + 2 × 10.
        var definition = CrystalsDefinition with
        {
            Levels = CrystalsDefinition.Levels
                .Select(l => l.Id != "all" ? l : l with { Layouts = [new LayoutDef("by-ore", ["ore"], new Arrangement.Table("rock", "grade"))] })
                .ToList(),
        };
        var copper = Pages(Built(definition, CrystalPoints), "all", "by-ore", Metrics(200, 200)).Pages[0].Groups.Single(g => g.Group.Values[0] == "copper");

        Assert.Equal(30, copper.Width);
        Assert.All(copper.Headings.Where(h => h.Dimension.Code == "rock"), h => Assert.Equal(10, h.Width));
    }

    [Fact]
    public void A_group_with_no_heading_is_as_narrow_as_its_cells()
    {
        var group = Pages(Numbers(1), "all", "order", Metrics(120, 1000, minGroupWidth: 25)).Pages.Single().Groups.Single();

        Assert.Equal(10, group.Width);
    }

    [Fact]
    public void A_group_moved_takes_its_cells_and_headings_and_leaves_its_frame()
    {
        var member = Crystals.Level("all")!.Find("poor-copper-granite")!;
        var grade = Crystals.Definition.Dimensions.Single(d => d.Code == "grade");
        var box = new GroupBox(Crystals.Level("all")!.Groups(Crystals.Level("all")!.Layouts[0])[0], false, 1, 2, 30, 20, 5,
            [new PlacedMember(member, 3, 4)], [new PlacedHeading(grade, "poor", 5, 6, 7, 8)], new Box(1, 2, 30, 20));

        var moved = box.Shifted(10, 100);

        Assert.Equal((11, 102), (moved.X, moved.Y));
        Assert.Equal((13, 104), (moved.Cells[0].X, moved.Cells[0].Y));
        Assert.Equal((15, 106, 7, 8), (moved.Headings[0].X, moved.Headings[0].Y, moved.Headings[0].Width, moved.Headings[0].Height));
        Assert.Equal(box.Frame, moved.Frame);
        Assert.Equal((31, 22), (moved.Frame.Right, moved.Frame.Bottom));
    }
}
