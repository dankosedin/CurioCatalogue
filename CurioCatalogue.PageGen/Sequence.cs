using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Extensions.CustomContainers;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace CurioCatalogue.PageGen;

/// <summary>
/// The <c>::: sequence &lt;name&gt;</c> block of the description: frames, each an image paragraph and a caption paragraph under it,
/// rendered as a row of frames one per width, turned by the scroll bar or a swipe, no arrows (Decisions, "Sequences on ModDB", of
/// docs/archive/plans-0.2/2026-11-04-mod-description.md). The look is the template's CSS (classes seq, seq-row, seq-frame).
/// </summary>
public static class Sequence
{
    /// <summary>A sequence as the cross-check of the two languages sees it.</summary>
    public sealed record Info(string Name, int Frames);

    /// <summary>Only the block parser of Markdig's custom containers: their inline form (<c>::text::</c>) is not wanted.</summary>
    public sealed class Extension : IMarkdownExtension
    {
        public void Setup(MarkdownPipelineBuilder pipeline)
        {
            if (!pipeline.BlockParsers.Contains<CustomContainerParser>())
                pipeline.BlockParsers.InsertBefore<ThematicBreakParser>(new CustomContainerParser());
        }

        public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer) { }
    }

    /// <summary>
    /// Replaces every <c>:::</c> block of the document by the HTML of its sequence; anything else written with <c>:::</c> is a problem.
    /// Links must already be absolute. <paramref name="source"/> is the description's text, to see whether a block is closed.
    /// </summary>
    public static List<Info> RenderAll(MarkdownDocument doc, string source, string where, List<string> problems, Func<Block, string> render)
    {
        var infos = new List<Info>();
        var names = new HashSet<string>();
        foreach (var c in doc.Descendants<CustomContainer>().ToList())
        {
            int line = c.Line + 1;
            if (c.Info != "sequence")
            {
                problems.Add($"{where}: an unknown block '::: {c.Info}' (line {line}); only '::: sequence <name>' is known");
                continue;
            }
            // Stryker disable once String : Markdig gives a "::: sequence" line with no name the arguments "", not null (checked 03.12.2026)
            string name = (c.Arguments ?? "").Trim();
            if (!Regex.IsMatch(name, "^[a-z0-9]+(-[a-z0-9]+)*$"))
                problems.Add($"{where}: the sequence on line {line} needs a name of lower-case letters, digits and '-': '::: sequence album-chest'");
            else if (!names.Add(name))
                problems.Add($"{where}: two sequences named '{name}'");
            if (!source.AsSpan(c.Span.Start, c.Span.Length).TrimEnd().EndsWith(":::"))
                problems.Add($"{where}: the sequence on line {line} is not closed with ':::'");

            var frames = Frames(c, where, line, problems);
            infos.Add(new Info(name, frames.Count));
            var html = Html(frames, render);
            Replace(c, html);
        }
        return infos;
    }

    /// <summary>The frames: image paragraph, caption paragraph, again and again; at least two.</summary>
    static List<(LinkInline Image, ParagraphBlock Caption)> Frames(CustomContainer c, string where, int line, List<string> problems)
    {
        var frames = new List<(LinkInline, ParagraphBlock)>();
        var blocks = c.ToList();
        for (int i = 0; i < blocks.Count; i += 2)
        {
            var img = blocks[i] is ParagraphBlock p ? Description.ImageOf(p) : null;
            var caption = i + 1 < blocks.Count ? blocks[i + 1] as ParagraphBlock : null;
            if (img == null || caption == null
                || caption.Inline?.Descendants<LinkInline>().Any(l => l.IsImage) == true)
            {
                problems.Add($"{where}: the sequence on line {line}: a frame is an image in a paragraph of its own and a caption paragraph under it (line {blocks[i].Line + 1})");
                return frames;
            }
            frames.Add((img, caption));
        }
        if (frames.Count < 2) problems.Add($"{where}: the sequence on line {line} has {frames.Count} frame(s); a sequence has two or more");
        return frames;
    }

    static string Html(List<(LinkInline Image, ParagraphBlock Caption)> frames, Func<Block, string> render)
    {
        var sb = new StringBuilder();
        sb.Append("<div class=\"seq\"><div class=\"seq-row\">\n");
        foreach (var (img, caption) in frames)
        {
            string alt = WebUtility.HtmlEncode(Description.PlainText(img));
            // Stryker disable once String : Markdig gives an image with no target the URL "", not null (checked 03.12.2026)
            string src = WebUtility.HtmlEncode(img.Url ?? "");
            string captionHtml = Description.StripOuter(render(caption), "p");
            sb.Append($"<figure class=\"seq-frame\"><img src=\"{src}\" alt=\"{alt}\">");
            sb.Append($"<figcaption>{captionHtml}</figcaption></figure>\n");
        }
        sb.Append("</div></div>\n");
        return sb.ToString();
    }

    /// <summary>The container gives its place to a raw HTML block, which the renderer writes as it is.</summary>
    static void Replace(CustomContainer c, string html)
    {
        var parent = c.Parent!;
        int at = parent.IndexOf(c);
        var block = new HtmlBlock(null);
        var lines = new StringLineGroup(1);
        foreach (var l in html.TrimEnd('\n').Split('\n')) lines.Add(new StringSlice(l));
        block.Lines = lines;
        parent.RemoveAt(at);
        parent.Insert(at, block);
    }
}
