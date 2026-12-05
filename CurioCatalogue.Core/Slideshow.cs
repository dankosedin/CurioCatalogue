namespace CurioCatalogue.Core;

/// <summary>
/// A cell cycling through a member's stacks (a member filled by any of several items, while missing): one stack a second,
/// held while the mouse is over it, as the handbook's slideshow (A2, "The cell").
/// </summary>
/// <param name="Index">The stack shown, of however many the cell has.</param>
/// <param name="Shown">Seconds it has been shown.</param>
/// <remarks>A struct: it is ticked for every cycling cell every frame, and a tick must make no garbage (docs/modding.md,
/// "Memory and garbage").</remarks>
public readonly record struct Slideshow(int Index, double Shown)
{
    public const double SecondsPerStack = 1;

    public static readonly Slideshow Start = new(0, 0);

    /// <summary>The slideshow <paramref name="seconds"/> later: the next stack after each full second, round to the first.</summary>
    public Slideshow Tick(double seconds, int count, bool hovered)
    {
        if (hovered || count < 2) return this;
        double shown = Shown + seconds;
        // Stryker disable once Arithmetic : SecondsPerStack is 1, so dividing and multiplying by it are the same
        int steps = (int)(shown / SecondsPerStack);
        // Stryker disable once Arithmetic : SecondsPerStack is 1, so dividing and multiplying by it are the same
        double passed = steps * SecondsPerStack;
        return new Slideshow((Index + steps) % count, shown - passed);
    }
}
