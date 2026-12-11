namespace WebApplication1.Models;

public sealed class ClientAccount
{
    public ClientAccount(
        int id,
        string name,
        string initials,
        string email,
        string phone,
        string address = "")
    {
        Id = id;
        Name = name;
        Initials = initials;
        Email = email;
        Phone = phone;
        Address = address;
    }

    public int Id { get; set; }
    public string Name { get; set; }
    public string Initials { get; set; }
    public string Email { get; set; }
    public string Phone { get; set; }
    public string Address { get; set; }
}

public sealed record BookLoan(int Id, int ClientId, int BookId, string InventoryNumber, DateOnly IssuedOn, DateOnly DueOn)
{
    public DateOnly? ReturnedOn { get; set; }
}

public sealed record BookReview(int BookId, int? ClientId, string Author, int Rating, string Comment);
public sealed record ClientRestriction(int ClientId, string Reason, DateOnly AppliedOn);
public sealed record LibraryFine(int Id, int ClientId, decimal Amount, string Reason, DateOnly AssignedOn, DateOnly DueOn);
public sealed record FinePayment(int FineId, decimal Amount, DateTimeOffset PaidAt, string Method, string Currency);
public sealed record LibraryNotification(int Id, int ClientId, int LoanId, string Subject, string Message, DateTimeOffset SentAt)
{
    public bool IsRead { get; set; }
    public bool EmailSent { get; set; }
}

public sealed class LibraryActivity
{
    public List<BookLoan> Loans { get; init; } = [];
    public Dictionary<int, HashSet<int>> SavedBooks { get; init; } = [];
    public List<BookReview> Reviews { get; init; } = [];
    public List<ClientRestriction> Restrictions { get; init; } = [];
    public List<LibraryFine> Fines { get; init; } = [];
    public List<FinePayment> Payments { get; init; } = [];
    public List<LibraryNotification> Notifications { get; init; } = [];
}

public sealed record BookDetailsViewModel(LibraryBook Book, int AvailableCopies, bool IsSaved, bool IsRestricted, IReadOnlyList<BookReview> Reviews);
public sealed record ClientStatusViewModel(ClientAccount Client, ClientRestriction? Restriction);
public sealed record LoanOption(BookLoan Loan, LibraryBook Book, ClientAccount Client);
public sealed record FineStatusViewModel(LibraryFine Fine, FinePayment? Payment);
