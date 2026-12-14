using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models;

public static class CopyLabels
{
    public static string Condition(CopyCondition value) => value switch
    {
        CopyCondition.Excellent => "Tobula",
        CopyCondition.Good => "Gera",
        CopyCondition.Worn => "Nusidėvėjusi",
        CopyCondition.Damaged => "Nusidėvėjusi", // "Sugadinta" nerodoma; reikšmė sistemoje lieka
        _ => value.ToString()
    };

    // Būklės, kurias galima pasirinkti naujuose puslapiuose (Damaged lieka sistemoje, bet nerodomas).
    public static readonly CopyCondition[] Selectable = [CopyCondition.Excellent, CopyCondition.Good, CopyCondition.Worn];

    // Būklė, po kurios siūloma egzempliorių pašalinti.
    public static bool SuggestsRemoval(CopyCondition value) => value is CopyCondition.Worn or CopyCondition.Damaged;

    public static string Availability(CopyAvailability value) => value switch
    {
        CopyAvailability.Available => "Laisvas",
        CopyAvailability.Loaned => "Išduotas",
        CopyAvailability.Reserved => "Rezervuotas",
        CopyAvailability.Lost => "Pamestas",
        CopyAvailability.Removed => "Pašalintas",
        _ => value.ToString()
    };

    public static string ConditionClass(CopyCondition value) =>
        value == CopyCondition.Damaged ? "copy-status copy-worn" : $"copy-status copy-{value.ToString().ToLowerInvariant()}";

    public static string AvailabilityClass(CopyAvailability value) => $"copy-status copy-{value.ToString().ToLowerInvariant()}";
}

public sealed record AuthorOption(string FirstName, string LastName, string? Country);

public sealed class AddBookViewModel
{
    [Required(ErrorMessage = "Įveskite knygos pavadinimą."), StringLength(250, ErrorMessage = "Pavadinimas negali būti ilgesnis nei 250 simbolių.")]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "Įveskite autoriaus vardą."), StringLength(100, ErrorMessage = "Vardas negali būti ilgesnis nei 100 simbolių.")]
    public string AuthorFirstName { get; set; } = "";

    [Required(ErrorMessage = "Įveskite autoriaus pavardę."), StringLength(100, ErrorMessage = "Pavardė negali būti ilgesnė nei 100 simbolių.")]
    public string AuthorLastName { get; set; } = "";

    [StringLength(100, ErrorMessage = "Šalies pavadinimas per ilgas.")]
    public string? AuthorCountry { get; set; }

    [Required(ErrorMessage = "Įveskite žanrą."), StringLength(100, ErrorMessage = "Žanras negali būti ilgesnis nei 100 simbolių.")]
    public string Genre { get; set; } = "";

    [Required(ErrorMessage = "Įveskite leidyklą."), StringLength(200, ErrorMessage = "Leidyklos pavadinimas negali būti ilgesnis nei 200 simbolių.")]
    public string Publisher { get; set; } = "";

    [Required(ErrorMessage = "Įveskite puslapių skaičių."), Range(1, 10000, ErrorMessage = "Puslapių skaičius turi būti nuo 1 iki 10 000.")]
    public int? Pages { get; set; }

    [Required(ErrorMessage = "Įveskite kalbą."), StringLength(50, ErrorMessage = "Kalbos pavadinimas per ilgas.")]
    public string Language { get; set; } = "Lietuvių";

    [Required(ErrorMessage = "Nurodykite leidimo datą.")]
    public DateOnly? PublishedOn { get; set; }

    [StringLength(20, ErrorMessage = "ISBN per ilgas."), RegularExpression(@"^[0-9Xx\-\s]{10,20}$", ErrorMessage = "Neteisingas ISBN formatas.")]
    public string? Isbn { get; set; }

    [StringLength(2000, ErrorMessage = "Aprašymas negali būti ilgesnis nei 2000 simbolių.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Nurodykite egzempliorių skaičių."), Range(1, 50, ErrorMessage = "Egzempliorių skaičius turi būti nuo 1 iki 50.")]
    public int? Copies { get; set; } = 1;

    [Required(ErrorMessage = "Nurodykite vietą bibliotekoje."), StringLength(50, ErrorMessage = "Vietos žymėjimas per ilgas.")]
    public string Location { get; set; } = "";

    public CopyCondition Condition { get; set; } = CopyCondition.Good;

    public IReadOnlyList<string> Genres { get; set; } = [];
    public IReadOnlyList<string> Publishers { get; set; } = [];
    public IReadOnlyList<AuthorOption> Authors { get; set; } = [];
}

public sealed class BookCopyRowViewModel
{
    public int Id { get; init; }
    public required string BookTitle { get; init; }
    public required string Author { get; init; }
    public required string InventoryNumber { get; init; }
    public required string Location { get; init; }
    public CopyCondition Condition { get; init; }
    public CopyAvailability Availability { get; init; }
}

public sealed class RemoveConfirmationViewModel
{
    public int CopyId { get; init; }
    public required string BookTitle { get; init; }
    public required string Author { get; init; }
    public required string InventoryNumber { get; init; }
    public required string Location { get; init; }
    public CopyCondition Condition { get; init; }
    public CopyAvailability Availability { get; init; }
    public bool HasActiveLoan { get; init; }
    public bool HasLoanHistory { get; init; }
    public bool IsLastCopy { get; init; }
}

public sealed class AssessConditionViewModel
{
    public int CopyId { get; set; }
    public string BookTitle { get; set; } = "";
    public string Author { get; set; } = "";
    public string InventoryNumber { get; set; } = "";
    public string Location { get; set; } = "";
    public CopyCondition CurrentCondition { get; set; }

    [Required(ErrorMessage = "Pasirinkite naują būklę.")]
    public CopyCondition? NewCondition { get; set; }
}

public sealed class RenewLoanViewModel
{
    public int LoanId { get; set; }
    public string Reader { get; set; } = "";
    public string BookTitle { get; set; } = "";
    public string InventoryNumber { get; set; } = "";
    public DateOnly CurrentDueOn { get; set; }

    [Required(ErrorMessage = "Nurodykite naują grąžinimo terminą.")]
    public DateOnly? NewDueOn { get; set; }
}
