using CurioCatalogue.Core;

namespace CurioCatalogue.Core.Tests;

public class MultisetTests
{
    private static ItemKey K(string name) => new(CollectibleKind.Item, "game:" + name, "");
    private static Entry E(string name, int count) => new(K(name), count, new object());

    [Fact]
    public void Sum_merges_an_item_in_the_order_it_first_appears_and_drops_empty_lines()
    {
        var sum = Multiset.Sum([E("b", 0), E("a", 2), E("c", -1), E("b", 3), E("a", 1)]);

        Assert.Equal([(K("a"), 3), (K("b"), 3)], sum.Select(e => (e.Key, e.Count)));
    }
}
