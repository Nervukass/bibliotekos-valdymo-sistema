using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

namespace WebApplication1.Data;

public sealed class ApplicationUser : IdentityUser
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? Gender { get; set; }
    public string? Address { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    public bool IsRestricted { get; set; }
    public string DisplayName => $"{FirstName} {LastName}".Trim();
}

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole, string>(options)
{
    public DbSet<Author> Authors => Set<Author>(); public DbSet<Genre> Genres => Set<Genre>();
    public DbSet<Publisher> Publishers => Set<Publisher>(); public DbSet<Book> Books => Set<Book>();
    public DbSet<BookCopy> BookCopies => Set<BookCopy>(); public DbSet<Loan> Loans => Set<Loan>();
    public DbSet<Reservation> Reservations => Set<Reservation>(); public DbSet<BookReviewEntity> BookReviews => Set<BookReviewEntity>();
    public DbSet<ReadingListItem> ReadingListItems => Set<ReadingListItem>(); public DbSet<Fine> Fines => Set<Fine>();
    public DbSet<FinePaymentEntity> FinePayments => Set<FinePaymentEntity>(); public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<LibraryReport> LibraryReports => Set<LibraryReport>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Genre>().HasIndex(x => x.Name).IsUnique(); b.Entity<Publisher>().HasIndex(x => x.Name).IsUnique();
        b.Entity<BookCopy>().HasIndex(x => x.InventoryNumber).IsUnique();
        b.Entity<BookReviewEntity>().HasIndex(x => new { x.ClientId, x.BookId }).IsUnique();
        b.Entity<ReadingListItem>().HasIndex(x => new { x.ClientId, x.BookId }).IsUnique();
        b.Entity<Book>().Property(x => x.Title).HasMaxLength(250).IsRequired();
        b.Entity<Fine>().Property(x => x.Amount).HasPrecision(12, 2);
        b.Entity<FinePaymentEntity>().Property(x => x.Amount).HasPrecision(12, 2);
        b.Entity<Book>().HasOne(x => x.Author).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.Entity<Book>().HasOne(x => x.Genre).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.Entity<Book>().HasOne(x => x.Publisher).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.Entity<Loan>().HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Loan>().HasOne(x => x.Librarian).WithMany().HasForeignKey(x => x.LibrarianId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Loan>().HasIndex(x => x.BookCopyId).IsUnique().HasFilter("\"ReturnedOn\" IS NULL");
        b.Entity<Reservation>().HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Reservation>().HasIndex(x => new { x.ClientId, x.BookId })
            .IsUnique()
            .HasFilter("\"Status\" IN (0, 1)");
        b.Entity<BookReviewEntity>().HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Cascade);
    }
}
