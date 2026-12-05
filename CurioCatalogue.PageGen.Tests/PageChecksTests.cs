using System.Text.RegularExpressions;
using CurioCatalogue.PageGen;
using static CurioCatalogue.PageGen.Tests.ModDbPageTests;

namespace CurioCatalogue.PageGen.Tests;

/// <summary>The checks of the whole page: the two languages against each other, the stages that stop on a problem, the inlining.</summary>
public class PageChecksTests
{
    // --- the two languages ------------------------------------------------------------------------------------------

    [Fact]
    public void Fewer_sections_in_uk_is_reported_once_and_compared_no_further()
    {
        var uk = Doc("uk", t => t[..t.IndexOf("## Section 6 uk", StringComparison.Ordinal)]);
        Assert.Equal(new[] { "The descriptions differ: en has 7 sections, uk has 6" }, Fails(Input(uk: uk)).Problems);
    }

    [Fact]
    public void Different_list_items_are_reported_with_both_counts()
    {
        var e = Fails(Input(uk: Doc("uk", items: 5)));
        Assert.Equal(new[]
        {
            "Description (uk): the list in 'Section 1 uk' has 5 items, the page has 6 icons",
            "The descriptions differ: 6 list items in en and 5 in uk",
        }, e.Problems);
    }

    [Fact]
    public void Different_sequences_are_listed_in_order()
    {
        var e = Fails(Input(en: WithSeq("en", Seq("en", 2, "a") + Seq("en", 2, "b")), uk: WithSeq("uk", Seq("uk", 2, "a"))));
        Assert.Equal(new[] { "The descriptions differ in sequences: en has [a (2), b (2)], uk has [a (2)]" }, e.Problems);
    }

    // --- stages -----------------------------------------------------------------------------------------------------

    [Fact]
    public void A_broken_description_stops_the_run_before_the_page_is_made()
    {
        // Were the page made, a limit of 0 bytes would add a problem of its own.
        var e = Fails(Input(en: Doc("en", t => t + "<div>x</div>\n")) with { MaxBytes = 0 });
        Assert.Equal("Description (en): HTML in the description (line 52); use plain Markdown", Assert.Single(e.Problems));
    }

    [Fact]
    public void A_broken_template_stops_the_run_and_names_the_template()
    {
        var e = Fails(Input(template: "<style>.cc { color: red; }</style>{{ if }}") with { MaxBytes = 0 });
        Assert.NotEmpty(e.Problems);
        Assert.All(e.Problems, p => Assert.StartsWith("Template: template.html(", p));
    }

    [Fact]
    public void A_template_without_style_is_reported()
    {
        var e = Fails(Input(template: "<div class=\"cc\">{{ version }}</div>"));
        Assert.Equal("The template has no <style>", Assert.Single(e.Problems));
    }

    // --- inlining ---------------------------------------------------------------------------------------------------

    [Fact]
    public void A_style_in_the_templates_body_is_inlined_and_removed()
    {
        var template = Template().Replace("<div class=\"hero\">", "<style>.cc-extra { color: red; }</style><div class=\"hero cc-extra\">");
        var html = ModDbPage.Generate(Input(template: template));

        Assert.DoesNotContain("<style", html);
        Assert.Contains("color:red", html);
    }

    [Fact]
    public void Css_that_the_inliner_cannot_apply_is_reported()
    {
        // ":visited" is not in the template check's list; PreMailer warns about it (checked 03.12.2026).
        var e = Fails(Input(template: Template().Replace("</style>", ".cc a:visited { color: red; }\n</style>")));
        Assert.Equal("CSS could not be inlined: PreMailer.Net is unable to process the pseudo class/element '.cc a:visited' due to a limitation in CsQuery.",
            Assert.Single(e.Problems));
    }

    [Fact]
    public void Either_base_on_the_local_disk_makes_a_preview()
    {
        var html = ModDbPage.Generate(Input() with { BlobBase = "file:///C:/repo/" });
        Assert.Contains("href=\"file:///C:/repo/docs/guide.md\"", html);
    }

    [Fact]
    public void A_preview_still_refuses_a_path_above_the_repository()
    {
        var e = Fails(Input(en: Doc("en", t => t.Replace("](../guide.md)", "](../../../guide.md)"))) with { RawBase = "file:///C:/repo/" });
        Assert.Contains(e.Problems, p => p == "A relative or unknown link is left in the page: ../../../guide.md");
    }

    // --- sequences --------------------------------------------------------------------------------------------------

    [Fact]
    public void A_sequence_takes_the_place_of_its_block_and_ends_before_the_next_paragraph()
    {
        var html = ModDbPage.Generate(Input(en: WithSeq("en", Seq("en")), uk: WithSeq("uk", Seq("uk"))));

        Assert.Single(Regex.Matches(html, @"album-chest-1\.en\.png"));
        Assert.Matches(@"Caption 3 of en, <strong>bold</strong>\.</figcaption></figure>\s*</div></div>\s*<p[^>]*><img [^>]*shot\.en\.png", html);
    }
}
