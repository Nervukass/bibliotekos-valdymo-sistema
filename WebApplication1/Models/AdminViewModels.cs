using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models;

public sealed record ClientRowViewModel(string Id, string Name, string Email, bool IsRestricted, decimal UnpaidFines, int OverdueLoans);

public sealed record UserOptionViewModel(string Id, string Name);

public sealed record LibrarianRowViewModel(string Id, string Name, string Email, string? Phone);

public sealed record ReminderRowViewModel(
    int LoanId, string Client, string Book, string InventoryNumber, DateOnly DueOn, DateTimeOffset? LastSentAt, bool LastSentByEmail);

public sealed record ReservationNoticeRowViewModel(
    int ReservationId, string Client, string Phone, string Book, int QueueNumber, ReservationStatus Status, int FreeCopies, DateTimeOffset? LastSentAt);

public sealed class EditUserViewModel
{
    public string Id { get; set; } = "";
    public bool IsLibrarian { get; set; }

    [Required(ErrorMessage = "Įveskite vardą."), StringLength(100)]
    public string FirstName { get; set; } = "";

    [Required(ErrorMessage = "Įveskite pavardę."), StringLength(100)]
    public string LastName { get; set; } = "";

    [Required(ErrorMessage = "Įveskite el. paštą."), EmailAddress(ErrorMessage = "Įveskite teisingą el. pašto adresą.")]
    public string Email { get; set; } = "";

    [StringLength(30)]
    public string? PhoneNumber { get; set; }

    [StringLength(30)]
    public string? Gender { get; set; }

    [StringLength(200)]
    public string? Address { get; set; }
}

public sealed record StatisticsViewModel(
    DateOnly From, DateOnly To, IReadOnlyList<(string Label, string Value)> Figures, IReadOnlyList<LibraryReport> Reports);
