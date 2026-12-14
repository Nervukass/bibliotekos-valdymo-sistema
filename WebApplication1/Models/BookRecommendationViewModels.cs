namespace WebApplication1.Models;

public sealed record BookRecommendationViewModel
{
    public int BookId { get; init; }
    public required string Title { get; init; }
    public required string Author { get; init; }
    public required string Genre { get; init; }
    public string? Publisher { get; init; }
    public required string Description { get; init; }
    public required string CoverClass { get; init; }
    public required string Reason { get; init; }
    public int Priority { get; init; }
}

public sealed class BookRecommendationsViewModel
{
    public IReadOnlyList<BookRecommendationViewModel> Recommendations { get; init; } = [];
    public bool HasReadingHistory { get; init; }
}
