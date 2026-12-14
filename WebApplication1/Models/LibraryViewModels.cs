namespace WebApplication1.Models;

public static class LibraryRoles
{
    public const string Client = "Client";
    public const string Administrator = "Admin";
    public const string Librarian = "Librarian";

    public static readonly string[] All = [Client, Administrator, Librarian];

    public static string DisplayName(string? role) => role switch
    {
        Client => "Klientas",
        Administrator => "Administratorius",
        Librarian => "Bibliotekininkas",
        _ => "Svečias"
    };
}

public sealed class PortalActionViewModel
{
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string PageId { get; init; }
}

public sealed class PortalPageViewModel
{
    public required string Id { get; init; }
    public required string Section { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string Role { get; init; }
    public string? BackPageId { get; init; }
    public IReadOnlyList<(string Label, string Value)> Details { get; init; } = [];
    public IReadOnlyList<PortalActionViewModel> Actions { get; init; } = [];
}

public sealed record LibraryBook
{
    public int Id { get; init; }
    public required string Title { get; init; }
    public required string Author { get; init; }
    public required string Genre { get; init; }
    public required string Year { get; init; }
    public required string Isbn { get; init; }
    public required string Shelf { get; init; }
    public required string Description { get; init; }
    public int AvailableCopies { get; init; }
    public int TotalCopies { get; init; }
    public required string CoverClass { get; init; }
}

public sealed class LoanViewModel
{
    public int Id { get; init; }
    public required string Reader { get; init; }
    public required string ReaderInitials { get; init; }
    public required string BookTitle { get; init; }
    public required string Author { get; init; }
    public string InventoryNumber { get; init; } = "";
    public required string DueDate { get; init; }
    public required string Status { get; init; }
}

public sealed class ClientLoanViewModel
{
    public int BookId { get; init; }
    public required string BookTitle { get; init; }
    public required string InventoryNumber { get; init; }
    public DateOnly IssuedOn { get; init; }
    public DateOnly DueOn { get; init; }
    public DateOnly? ReturnedOn { get; init; }
}

public sealed class ClientReservationViewModel
{
    public int Id { get; init; }
    public int BookId { get; init; }
    public required string BookTitle { get; init; }
    public required string Author { get; init; }
    public DateTimeOffset ReservedAt { get; init; }
    public int QueueNumber { get; init; }
    public DateOnly? ExpectedIssueOn { get; init; }
    public ReservationStatus Status { get; init; }
}

public sealed class ClientFineViewModel
{
    public int Id { get; init; }
    public decimal Amount { get; init; }
    public required string Reason { get; init; }
    public DateOnly AssignedOn { get; init; }
    public DateOnly DueOn { get; init; }
    public FineStatus Status { get; init; }
}

public sealed record IssueClientOption(string Id, string Name, string Email);

public sealed record IssueBookCopyOption(int Id, string Title, string Author, string InventoryNumber);

public sealed class IssueBookViewModel
{
    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Pasirinkite klientą.")]
    public string ClientId { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Range(1, int.MaxValue, ErrorMessage = "Pasirinkite knygos egzempliorių.")]
    public int BookCopyId { get; set; }

    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Nurodykite grąžinimo terminą.")]
    public DateOnly? DueOn { get; set; }

    public DateOnly IssuedOn { get; set; }
    public IReadOnlyList<IssueClientOption> Clients { get; set; } = [];
    public IReadOnlyList<IssueBookCopyOption> BookCopies { get; set; } = [];
}

public sealed class IssueConfirmationViewModel
{
    public required string ClientId { get; init; }
    public required string ClientName { get; init; }
    public required string ClientEmail { get; init; }
    public int BookCopyId { get; init; }
    public required string BookTitle { get; init; }
    public required string Author { get; init; }
    public required string InventoryNumber { get; init; }
    public DateOnly IssuedOn { get; init; }
    public DateOnly DueOn { get; init; }
}

public sealed class ReservationViewModel
{
    public required string Reader { get; init; }
    public required string ReaderInitials { get; init; }
    public required string BookTitle { get; init; }
    public required string RequestedOn { get; init; }
    public required string Queue { get; init; }
    public required string Status { get; init; }
}

public sealed class ReaderViewModel
{
    public required string Name { get; init; }
    public required string Initials { get; init; }
    public required string Email { get; init; }
    public required string Phone { get; init; }
    public int ActiveLoans { get; init; }
    public required string Status { get; init; }
}

public sealed class ClientProfileEditViewModel
{
    [System.ComponentModel.DataAnnotations.Required(
        ErrorMessage = "Įveskite vardą.")]
    [System.ComponentModel.DataAnnotations.StringLength(
        100,
        ErrorMessage = "Vardas negali būti ilgesnis nei 100 simbolių.")]
    public string Name { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required(
        ErrorMessage = "Įveskite el. paštą.")]
    [System.ComponentModel.DataAnnotations.EmailAddress(
        ErrorMessage = "Įveskite teisingą el. pašto adresą.")]
    public string Email { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required(
        ErrorMessage = "Įveskite telefono numerį.")]
    [System.ComponentModel.DataAnnotations.StringLength(30)]
    public string Phone { get; set; } = "";

    [System.ComponentModel.DataAnnotations.StringLength(
        200,
        ErrorMessage = "Adresas negali būti ilgesnis nei 200 simbolių.")]
    public string Address { get; set; } = "";
}
