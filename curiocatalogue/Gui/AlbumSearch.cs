using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Util;
using CurioCatalogue.Core;

namespace CurioCatalogue.Gui;

/// <summary>The album window's search (A2): which members match the text, by the names of what their cells show.</summary>
internal sealed class AlbumSearch
{
    private readonly Dictionary<string, string> names = new();
    private Album album = null!;

    /// <summary>The text searched for, as typed.</summary>
    public string Text { get; private set; } = "";

    /// <summary>The album read again: what its cells show may have changed. A matcher made earlier searches it from now on.</summary>
    public void Read(Album read)
    {
        album = read;
        names.Clear();
    }

    /// <summary>Sets the text; false when it is the same.</summary>
    public bool Set(string text)
    {
        if (text == Text) return false;
        Text = text;
        return true;
    }

    /// <summary>Whether a member matches the text; null when there is nothing to search for.</summary>
    public System.Func<Member, bool>? Matcher()
    {
        string text = Text.Trim().ToSearchFriendly().ToLowerInvariant();
        if (text.Length == 0) return null;
        return member => SearchName(member).Contains(text);
    }

    /// <summary>The names of what a cell shows (the stack put in, or every stack that fills the member), search-friendly as
    /// vanilla's search makes them (see <see cref="GridDialog"/>'s FilterByName).</summary>
    private string SearchName(Member member)
    {
        if (names.TryGetValue(member.Id, out var name)) return name;
        name = string.Join("\n", album.StacksToShow(member).OfType<ItemStack>().Where(s => s.Collectible != null)
            .Select(s => s.GetName().ToSearchFriendly().ToLowerInvariant()));
        return names[member.Id] = name;
    }
}
