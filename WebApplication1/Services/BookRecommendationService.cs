using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models;

namespace WebApplication1.Services;

public sealed class BookRecommendationService(ApplicationDbContext db)
{
    public async Task<BookRecommendationsViewModel> GetRecommendationsAsync(string clientId)
    {
        var returnedBookIds = db.Loans
            .Where(loan => loan.ClientId == clientId && loan.ReturnedOn != null)
            .Select(loan => loan.BookCopy.BookId);

        var finishedBookIds = db.ReadingListItems
            .Where(item => item.ClientId == clientId && item.Status == ReadingStatus.Finished)
            .Select(item => item.BookId);

        var readBookIds = await returnedBookIds
            .Concat(finishedBookIds)
            .Distinct()
            .ToListAsync();

        if (readBookIds.Count == 0)
        {
            return new BookRecommendationsViewModel { HasReadingHistory = false };
        }

        var readBooks = await db.Books
            .AsNoTracking()
            .Where(book => readBookIds.Contains(book.Id))
            .Select(book => new { book.AuthorId, book.GenreId })
            .ToListAsync();

        var authorIds = readBooks.Select(book => book.AuthorId).Distinct().ToHashSet();
        var genreIds = readBooks.Select(book => book.GenreId).Distinct().ToHashSet();

        var candidates = await db.Books
            .AsNoTracking()
            .Include(book => book.Author)
            .Include(book => book.Genre)
            .Include(book => book.Publisher)
            .Include(book => book.BookCopies)
            .Where(book => !readBookIds.Contains(book.Id))
            .ToListAsync();

        var recommendations = new List<BookRecommendationViewModel>();

        foreach (var book in candidates)
        {
            var matchesAuthor = authorIds.Contains(book.AuthorId);
            var matchesGenre = genreIds.Contains(book.GenreId);
            if (!matchesAuthor && !matchesGenre)
            {
                continue;
            }

            var priority = matchesAuthor && matchesGenre ? 2 : 1;
            var reason = priority == 2
                ? "Atitinka jūsų skaitytus autorius ir žanrus."
                : matchesAuthor
                    ? "Rekomenduojama, nes skaitėte šio autoriaus knygas."
                    : "Rekomenduojama pagal jūsų mėgstamą žanrą.";

            recommendations.Add(new BookRecommendationViewModel
            {
                BookId = book.Id,
                Title = book.Title,
                Author = $"{book.Author.FirstName} {book.Author.LastName}".Trim(),
                Genre = book.Genre.Name,
                Publisher = book.Publisher.Name,
                Description = book.Description ?? "",
                CoverClass = book.CoverClass ?? "cover-blue",
                Reason = reason,
                Priority = priority
            });
        }

        return new BookRecommendationsViewModel
        {
            HasReadingHistory = true,
            Recommendations = recommendations
                .OrderByDescending(recommendation => recommendation.Priority)
                .ThenBy(recommendation => recommendation.Title)
                .ToList()
        };
    }
}
