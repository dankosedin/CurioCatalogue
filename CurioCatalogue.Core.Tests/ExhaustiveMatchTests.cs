using ExhaustiveMatching;

namespace CurioCatalogue.Core.Tests;

/// <summary>The exception of a switch that met a value its cases do not name (docs/development.md, Exhaustive switch).</summary>
public class ExhaustiveMatchTests
{
    [Fact]
    public void Failed_names_the_value_and_its_type_or_says_it_was_null()
    {
        Assert.Equal("Unexpected value 5 of type System.Int32 in an exhaustive match", ExhaustiveMatch.Failed(5).Message);
        Assert.Equal("Unexpected null value in an exhaustive match", ExhaustiveMatch.Failed(null).Message);
        Assert.Equal("Unexpected case in an exhaustive match", ExhaustiveMatch.Failed().Message);
    }
}
