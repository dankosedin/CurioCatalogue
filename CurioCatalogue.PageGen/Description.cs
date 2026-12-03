using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Renderers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace CurioCatalogue.PageGen;

/// <summary>A section of the description (or a ### subsection of one) with its body already rendered to HTML.</summary>
public sealed class Section
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public required string Html { get; init; }
    public List<Section> Subs { get; init; } = new();
}

/// <summary>One description (docs/moddb/description*.md) as data for the template.</summary>
public sealed class DescriptionData
{
    public required string Lang { get; init; }
    public required string Title { get; init; }
    public required string HookHtml { get; init; }
    public required string WarningHtml { get; init; }
    public required string HeroSrc { get; init; }
    public required string HeroAlt { get; init; }
    /// <summary>The list items of "What's inside", as inline HTML.</summary>
    public List<string> Items { get; init; } = new();
    public Dictionary<string, Section> Sections { get; init; } = new();
    /// <summary>The sections' keys in the description's order.</summary>
    public List<string> Keys { get; init; } = new();
    /// <summary>The <c>::: sequence</c> blocks in the description's order (already rendered into the sections' HTML).</summary>
    public List<Sequence.Info> Sequences { get; init; } = new();
    /// <summary>The links into the guide (docs/guide/) with a fragment: the file and the anchor; the generator checks that the heading exists.</summary>
    public List<(string File, string Anchor)> GuideAnchors { get; init; } = new();
}

/// <summary>Reads a description by the contract (docs/releasing.md). Problems are collected in the list, not thrown one by one.</summary>
public static class Description
{
    static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UsePipeTables().Use<Sequence.Extension>().Build();

    /// <param name="keys">
    /// Null for the English description, whose sections are found by the slugs of their titles; for a translation, the English
    /// keys, which its sections take by position (a section past them keeps "#position", and the generator reports the counts).
    /// </param>
    public static DescriptionData Parse(string markdown, string lang, Links links, List<string> problems, IReadOnlyList<string>? keys = null)
    {
        string where = $"Description ({lang})";
        var doc = Markdown.Parse(markdown, Pipeline);

        foreach (var html in doc.Descendants<HtmlBlock>())
            problems.Add($"{where}: HTML in the description (line {html.Line + 1}); use plain Markdown");
        foreach (var html in doc.Descendants<HtmlInline>())
            problems.Add($"{where}: HTML in the description (the tag {html.Tag}); use plain Markdown");

        var guideAnchors = new List<(string, string)>();
        foreach (var link in doc.Descendants<LinkInline>())
        {
            var path = link.IsImage ? null : links.PathOf(link.Url);
            if (path != null && path.StartsWith("docs/guide/") && path.Split('#', 2) is [var file, var anchor])
                guideAnchors.Add((file, anchor));
            link.Url = links.Absolute(link.Url, link.IsImage);
        }

        var sequences = Sequence.RenderAll(doc, markdown, where, problems, RenderBlock);

        // The head: everything before the first ##.
        int firstH2 = IndexOfHeading(doc, 2, 0);
        var head = doc.Take(firstH2).ToList();
        // Stryker disable once String : a part left empty here is a broken one, which adds a problem, and Generate throws before reading it
        string title = "", hookHtml = "", warningHtml = "", heroSrc = "", heroAlt = "";

        if (head.Count == 0 || head[0] is not HeadingBlock { Level: 1 } h1)
            problems.Add($"{where}: the head must start with the # title");
        else
            title = PlainText(h1.Inline);

        var afterTitle = head.Skip(1).ToList();
        if (afterTitle.Count == 0 || afterTitle[0] is not ParagraphBlock hook || ImageOf(hook) != null)
            problems.Add($"{where}: the first paragraph after the title must be the hook (text, not an image)");
        else
            hookHtml = InlineHtml(hook);

        var quote = afterTitle.OfType<QuoteBlock>().FirstOrDefault();
        if (quote == null) problems.Add($"{where}: the head needs the early-development warning as a blockquote");
        else warningHtml = string.Concat(quote.Select(RenderBlock));

        var heroPara = afterTitle.OfType<ParagraphBlock>().FirstOrDefault(p => ImageOf(p) != null);
        if (heroPara == null) problems.Add($"{where}: the head needs one image (the hero's) in a paragraph of its own");
        else
        {
            var img = ImageOf(heroPara)!;
            // Stryker disable once String : Markdig gives an image with no target the URL "", not null (checked 03.12.2026)
            heroSrc = img.Url ?? "";
            heroAlt = PlainText(img);
        }

        // The page shows the head's four parts only, so anything else there would be lost silently.
        foreach (var extra in afterTitle.Skip(1).Where(b => b != quote && b != heroPara))
            problems.Add($"{where}: the head has a block the page does not show (line {extra.Line + 1}); the head is the title, the hook, the warning and the hero image");

        // The sections.
        var sections = new Dictionary<string, Section>();
        var order = new List<string>();
        var items = new List<string>();
        for (int idx = firstH2, next; idx < doc.Count; idx = next)
        {
            var h2 = (HeadingBlock)doc[idx];
            next = IndexOfHeading(doc, 2, idx + 1);
            string name = PlainText(h2.Inline);
            string key = keys == null ? Slug(name) : order.Count < keys.Count ? keys[order.Count] : "#" + order.Count;
            var section = BuildSection(key, name, doc.Skip(idx + 1).Take(next - idx - 1).ToList(), where, problems, items);
            if (sections.ContainsKey(key)) problems.Add($"{where}: two sections with the key '{key}'");
            else sections[key] = section;
            order.Add(key);
        }

        return new DescriptionData
        {
            Lang = lang, Title = title, HookHtml = hookHtml, WarningHtml = warningHtml, HeroSrc = heroSrc, HeroAlt = heroAlt,
            Items = items, Sections = sections, Keys = order, Sequences = sequences, GuideAnchors = guideAnchors,
        };
    }

    static Section BuildSection(string key, string title, List<Block> body, string where, List<string> problems, List<string> items)
    {
        int firstH3 = IndexOfHeading(body, 3, 0);
        var lead = body.Take(firstH3).ToList();

        if (key == Contract.InsideKey)
        {
            // The icon table: the list's items by order; the paragraph under it is the section's body.
            if (lead.Count == 0 || lead[0] is not ListBlock list)
                problems.Add($"{where}: '{title}' must start with a list of {Contract.InsideItems} items");
            else
            {
                var listItems = list.OfType<ListItemBlock>().ToList();
                if (listItems.Count != Contract.InsideItems)
                    problems.Add($"{where}: the list in '{title}' has {listItems.Count} items, the page has {Contract.InsideItems} icons");
                // The list writes the <li>, so an item rendered alone is its blocks: its paragraph, stripped to inline HTML.
                foreach (var li in listItems) items.Add(StripOuter(string.Concat(li.Select(RenderBlock)), "p"));
                lead = lead.Skip(1).ToList();
            }
        }

        var subs = new List<Section>();
        for (int i = firstH3, next; i < body.Count; i = next)
        {
            next = IndexOfHeading(body, 3, i + 1);
            string t = PlainText(((HeadingBlock)body[i]).Inline);
            subs.Add(new Section { Key = Slug(t), Title = t, Html = string.Concat(body.Skip(i + 1).Take(next - i - 1).Select(RenderBlock)) });
        }

        return new Section { Key = key, Title = title, Html = string.Concat(lead.Select(RenderBlock)), Subs = subs };
    }

    /// <summary>The index of the first heading of <paramref name="level"/> at or after <paramref name="from"/>; the count of blocks if there is none.</summary>
    static int IndexOfHeading(IList<Block> blocks, int level, int from)
    {
        for (int i = from; i < blocks.Count; i++)
            if (blocks[i] is HeadingBlock h && h.Level == level) return i;
        return blocks.Count;
    }

    /// <summary>The slug of a title: lower case, apostrophes dropped, other non-alphanumerics become '-'.</summary>
    public static string Slug(string title)
    {
        var s = title.ToLowerInvariant().Replace("'", "").Replace("’", "");
        return Regex.Replace(s, "[^a-z0-9]+", "-").Trim('-');
    }

    internal static LinkInline? ImageOf(ParagraphBlock p)
    {
        var inlines = p.Inline?.ToList() ?? new List<Inline>();
        var img = inlines.OfType<LinkInline>().FirstOrDefault(l => l.IsImage);
        if (img == null) return null;
        bool onlyImage = inlines.All(x => x is LinkInline { IsImage: true } || x is LineBreakInline ||
                                          x is LiteralInline lit && string.IsNullOrWhiteSpace(lit.Content.ToString()));
        return onlyImage ? img : null;
    }

    internal static string PlainText(ContainerInline? c)
    {
        // Stryker disable once String : Markdig sets the inline of every heading, an empty one too (checked 03.12.2026), and a link is one itself
        if (c == null) return "";
        var sb = new StringBuilder();
        foreach (var x in c.Descendants())
            if (x is LiteralInline lit) sb.Append(lit.Content.ToString());
            else if (x is CodeInline code) sb.Append(code.Content);
        return sb.ToString();
    }

    static string RenderBlock(Block b)
    {
        var sw = new StringWriter();
        var renderer = new HtmlRenderer(sw);
        Pipeline.Setup(renderer);
        renderer.Render(b);
        return sw.ToString();
    }

    static string InlineHtml(LeafBlock b) => StripOuter(RenderBlock(b), "p");

    internal static string StripOuter(string html, string tag)
    {
        var m = Regex.Match(html.Trim(), $"^<{tag}[^>]*>(.*)</{tag}>$", RegexOptions.Singleline);
        return m.Success ? m.Groups[1].Value.Trim() : html.Trim();
    }
}

/// <summary>
/// Where relative links of the description point: images to raw files, links to blobs, both at a fixed ref.
/// A relative path is read from <see cref="Dir"/>, the description's folder in the repository (e.g. docs/moddb; a closing "/" is harmless, Resolve skips empty parts), as GitHub reads it.
/// </summary>
public sealed class Links
{
    public string RawBase { get; }
    public string BlobBase { get; }
    public string Dir { get; }

    public Links(string rawBase, string blobBase, string dir = "")
    {
        RawBase = rawBase.EndsWith('/') ? rawBase : rawBase + "/";
        BlobBase = blobBase.EndsWith('/') ? blobBase : blobBase + "/";
        Dir = dir;
    }

    /// <summary>The path in the repository (with a fragment) of a relative link, as GitHub reads it; null for an absolute URL, an anchor in the page or a path above the root.</summary>
    public string? PathOf(string? url)
    {
        if (string.IsNullOrEmpty(url) || url.StartsWith('#') || url.StartsWith("//") || Regex.IsMatch(url, "^[a-zA-Z][a-zA-Z0-9+.-]*:")) return null;
        // "/docs/x.md" is read from the repository's root, as GitHub reads it, not from the description's folder.
        return Resolve(url.StartsWith('/') ? url : Dir + "/" + url);
    }

    /// <summary>The absolute URL; a path that climbs above the repository's root stays relative, and the page check reports it.</summary>
    public string Absolute(string? url, bool image)
    {
        var path = PathOf(url);
        return path == null ? url ?? "" : (image ? RawBase : BlobBase) + path.Replace(" ", "%20");
    }

    /// <summary>"docs/moddb/../images/a.png" → "docs/images/a.png"; null above the root.</summary>
    static string? Resolve(string path)
    {
        var parts = new List<string>();
        foreach (var part in path.Split('/'))
        {
            if (part == "" || part == ".") continue;
            if (part == "..")
            {
                if (parts.Count == 0) return null;
                parts.RemoveAt(parts.Count - 1);
            }
            else parts.Add(part);
        }
        return string.Join('/', parts) + (path.EndsWith('/') ? "/" : "");
    }
}
