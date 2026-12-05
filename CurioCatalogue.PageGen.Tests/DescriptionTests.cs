using CurioCatalogue.PageGen;
using static CurioCatalogue.PageGen.Tests.ModDbPageTests;

namespace CurioCatalogue.PageGen.Tests;

/// <summary>One description read alone (<see cref="Description.Parse"/>): what it gives the template, and its problems word for word.</summary>
public class DescriptionTests
{
    static readonly Links Links = new(Raw, Blob, "docs/moddb");

    static DescriptionData Parse(string markdown, string lang = "en", IReadOnlyList<string>? keys = null)
    {
        var problems = new List<string>();
        var d = Description.Parse(markdown, lang, Links, problems, keys);
        Assert.Empty(problems);
        return d;
    }

    /// <summary>A short head (lines 1–7), then a section "S" (line 9) whose body starts on line 11.</summary>
    const string Head = "# T\n\nH.\n\n> W.\n\n![h](h.png)\n\n## S\n\n";

    static List<string> Problems(string markdown)
    {
        var problems = new List<string>();
        Description.Parse(markdown, "en", Links, problems);
        return problems;
    }

    // --- what the template gets -------------------------------------------------------------------------------------

    [Fact]
    public void The_head_and_every_section_are_read_whole()
    {
        var d = Parse(Doc("en", subs: 2));

        Assert.Equal(("en", "Title en", "The hook en."), (d.Lang, d.Title, d.HookHtml));
        Assert.Equal("<p><strong>Early development.</strong> Back up your world.</p>\n", d.WarningHtml);   // the template draws the quote
        Assert.Equal((Raw + "docs/images/hero.png", "The hero"), (d.HeroSrc, d.HeroAlt));
        // Inline HTML, no paragraph: it goes into a table cell, and a <p> there has the margins of whoever shows it (X3b).
        Assert.Equal(Enumerable.Range(1, 6).Select(n => $"<strong>Item {n}</strong> of en."), d.Items);
        Assert.Equal(Contract.SectionKeys, d.Keys);
        Assert.Equal(new[] { ("docs/guide/README.md", "collections") }, d.GuideAnchors);
        Assert.Empty(d.Sequences);

        string Text(string title) => $"<p>Text of {title}, see <a href=\"{Blob}docs/guide.md\">the guide</a> and <code>CONTRIBUTING.md</code>.</p>\n";
        Assert.Equal(Text("What's new"), d.Sections["whats-new"].Html);
        Assert.Equal("<p>The paragraph under the list (en).</p>\n", d.Sections["whats-inside"].Html);
        Assert.Equal(Text("Collections")
                     + $"<p>See <a href=\"{Blob}docs/guide/README.md#collections\">collections</a>.</p>\n"
                     + $"<p><img src=\"{Raw}docs/images/shot.en.png\" alt=\"A shot\" /></p>\n",
            d.Sections["collections"].Html);
        Assert.Equal(Text("License"), d.Sections["license"].Html);   // the last section runs to the end

        var credits = d.Sections["credits"];
        Assert.Equal(("credits", "Credits", Text("Credits")), (credits.Key, credits.Title, credits.Html));
        Assert.Equal(new[] { ("sub-1-en", "Sub 1 en", "<p>Text of sub 1.</p>\n"), ("sub-2-en", "Sub 2 en", "<p>Text of sub 2.</p>\n") },
            credits.Subs.Select(s => (s.Key, s.Title, s.Html)));
        Assert.All(d.Sections.Values.Where(s => s.Key != "credits"), s => Assert.Empty(s.Subs));
    }

    [Fact]
    public void A_translation_takes_the_english_keys_by_position()
    {
        var d = Parse(Doc("uk"), "uk", Contract.SectionKeys);

        Assert.Equal(Contract.SectionKeys, d.Keys);
        Assert.Equal("Section 5 uk", d.Sections["credits"].Title);
        // "What's inside" by its position, not by its title.
        Assert.Equal(6, d.Items.Count);
        Assert.Equal("<p>The paragraph under the list (uk).</p>\n", d.Sections["whats-inside"].Html);
    }

    [Fact]
    public void A_translation_section_past_the_english_ones_keeps_its_position()
    {
        var d = Parse(Doc("uk"), "uk", Contract.SectionKeys.Take(5).ToList());
        Assert.Equal(Contract.SectionKeys.Take(5).Append("#5").Append("#6"), d.Keys);
    }

    [Fact]
    public void An_item_of_more_than_a_paragraph_keeps_its_blocks_whole()
    {
        var d = Parse(Doc("en", t => t.Replace("- **Item 1** of en.\n", "- **Item 1** of en.\n  - a sub-item\n")));
        Assert.Equal("<p><strong>Item 1</strong> of en.</p>\n<ul>\n<li>a sub-item</li>\n</ul>", d.Items[0]);
    }

    [Fact]
    public void A_description_without_sections_is_all_head()
    {
        var d = Parse("# T\n\nH.\n\n> W.\n\n![Hero](h.png)\n");
        Assert.Equal(("T", "H.", "Hero"), (d.Title, d.HookHtml, d.HeroAlt));
        Assert.Empty(d.Keys);
    }

    [Fact]
    public void Code_in_a_title_is_part_of_its_text()
    {
        var d = Parse(Doc("en", t => t.Replace("### Sub 1 en", "### The `ledger` book")));
        Assert.Equal(("the-ledger-book", "The ledger book"), (d.Sections["credits"].Subs[0].Key, d.Sections["credits"].Subs[0].Title));
    }

    [Fact]
    public void Only_links_into_the_guide_with_a_fragment_are_checked_as_headings()
    {
        // A fragment outside the guide, an image in the guide's folder, a link to the guide with no fragment: none is a heading link.
        var d = Parse(Doc("en", t => t + "[c](../../CONTRIBUTING.md#translations) ![pic](../guide/pic.png#x) [g](../guide/README.md)\n"));
        Assert.Equal(new[] { ("docs/guide/README.md", "collections") }, d.GuideAnchors);
    }

    // --- problems, word for word ------------------------------------------------------------------------------------

    [Fact]
    public void A_description_that_starts_with_a_section_has_no_head()
    {
        Assert.Equal(new[]
        {
            "Description (en): the head must start with the # title",
            "Description (en): the first paragraph after the title must be the hook (text, not an image)",
            "Description (en): the head needs the early-development warning as a blockquote",
            "Description (en): the head needs one image (the hero's) in a paragraph of its own",
        }, Problems("## S\n\nText.\n"));
    }

    [Fact]
    public void An_image_with_text_beside_it_is_no_hero()
    {
        Assert.Equal(new[]
        {
            "Description (en): the head needs one image (the hero's) in a paragraph of its own",
            "Description (en): the head has a block the page does not show (line 7); the head is the title, the hook, the warning and the hero image",
        }, Problems("# T\n\nH.\n\n> W.\n\n![h](h.png) and text\n"));
    }

    [Fact]
    public void Html_is_reported_with_its_line()
    {
        Assert.Equal(new[] { "Description (en): HTML in the description (line 11); use plain Markdown" }, Problems(Head + "<div>x</div>\n"));
    }

    [Fact]
    public void Two_sections_with_one_title_are_reported()
    {
        Assert.Equal(new[] { "Description (en): two sections with the key 's'" }, Problems(Head + "Text.\n\n## S\n\nText.\n"));
    }

    [Fact]
    public void Whats_inside_must_start_with_its_list()
    {
        Assert.Equal(new[] { "Description (en): 'What's inside' must start with a list of 6 items" },
            Problems(Head + "Text.\n\n## What's inside\n\nIntro.\n\n- An item.\n"));
    }

    [Fact]
    public void An_unknown_block_is_reported_with_its_line_and_nothing_else()
    {
        Assert.Equal(new[] { "Description (en): an unknown block '::: note' (line 11); only '::: sequence <name>' is known" },
            Problems(Head + "::: note\n\nText.\n\n:::\n"));
    }

    [Theory]
    [InlineData("::: sequence s\n\n![a](a.png)\n\nA.\n\n![b](b.png)\n\n:::\n", 17)]
    [InlineData("::: sequence s\n\nA.\n\nB.\n\n:::\n", 13)]
    public void A_frame_without_its_image_or_caption_is_reported_with_its_line(string sequence, int line)
    {
        Assert.Equal(new[] { $"Description (en): the sequence on line 11: a frame is an image in a paragraph of its own and a caption paragraph under it (line {line})" },
            Problems(Head + sequence));
    }

    [Fact]
    public void A_sequence_unclosed_at_the_very_end_is_reported()
    {
        Assert.Equal(new[] { "Description (en): the sequence on line 11 is not closed with ':::'" },
            Problems(Head + "::: sequence s\n\n![a](a.png)\n\nA.\n\n![b](b.png)\n\nB."));
    }

    [Fact]
    public void The_exception_lists_every_problem()
    {
        var nl = Environment.NewLine;
        Assert.Equal($"The ModDB page cannot be generated:{nl}  - a{nl}  - b", new ContractException(new[] { "a", "b" }).Message);
    }

    // --- links ------------------------------------------------------------------------------------------------------

    [Fact]
    public void Bases_without_a_closing_slash_get_one()
    {
        var links = new Links("https://r.example/x", "https://b.example/y");
        Assert.Equal("https://r.example/x/a.png", links.Absolute("a.png", true));
        Assert.Equal("https://b.example/y/a.md", links.Absolute("a.md", false));
    }

    [Theory]
    [InlineData("docs/moddb", "../images/", Blob + "docs/images/")]      // a folder keeps its closing slash
    [InlineData("docs/moddb/", "a.md", Blob + "docs/moddb/a.md")]
    [InlineData("", "a.md", Blob + "a.md")]
    public void The_descriptions_folder_with_or_without_a_closing_slash(string dir, string url, string expected) =>
        Assert.Equal(expected, new Links(Raw, Blob, dir).Absolute(url, false));

    [Fact]
    public void No_url_stays_empty() => Assert.Equal("", new Links(Raw, Blob).Absolute(null, false));
}
