using Microsoft.AspNetCore.Mvc;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

public partial class LibraryController : Controller
{
    private readonly LibraryActivityStore store;
    private readonly IConfiguration configuration;

    public LibraryController(LibraryActivityStore store, IConfiguration configuration)
    {
        this.store = store;
        this.configuration = configuration;
    }

    private const string RoleSessionKey = "LibraryRole";

    private string? CurrentRole =>
        HttpContext.Session.GetString(RoleSessionKey)
        ?? HttpContext.Request.Cookies["LibraryRole"];

    private int CurrentClientId =>
        HttpContext.Session.GetInt32("LibraryClientId")
        ?? (int.TryParse(HttpContext.Request.Cookies["LibraryClientId"], out var id) ? id : 1);

    private static readonly IReadOnlyList<LibraryBook> Books =
    [
        new() { Id = 1, Title = "Altorių šešėly", Author = "Vincas Mykolaitis-Putinas", Genre = "Lietuvių klasika", Year = "1933", Isbn = "978-609-01-1234-5", Shelf = "A-12", TotalCopies = 5, CoverClass = "cover-gold", Description = "Psichologinis romanas apie Liudo Vasario vidinius išgyvenimus ir savęs paieškas." },
        new() { Id = 2, Title = "1984", Author = "George Orwell", Genre = "Distopija", Year = "1949", Isbn = "978-609-01-2234-6", Shelf = "B-04", TotalCopies = 4, CoverClass = "cover-red", Description = "Klasikinė distopija apie visuomenę, kurioje kiekvieną žmogaus žingsnį stebi Didysis Brolis." },
        new() { Id = 3, Title = "Mažasis princas", Author = "Antoine de Saint-Exupéry", Genre = "Grožinė literatūra", Year = "1943", Isbn = "978-609-01-3234-7", Shelf = "C-18", TotalCopies = 3, CoverClass = "cover-blue", Description = "Poetiška pasaka apie draugystę, atsakomybę ir tai, kas iš tiesų svarbu." },
        new() { Id = 4, Title = "Dievų miškas", Author = "Balys Sruoga", Genre = "Memuarai", Year = "1957", Isbn = "978-609-01-4234-8", Shelf = "A-07", TotalCopies = 2, CoverClass = "cover-green", Description = "Autoriaus atsiminimai iš Štuthofo koncentracijos stovyklos." },
        new() { Id = 5, Title = "Sapiens", Author = "Yuval Noah Harari", Genre = "Istorija", Year = "2011", Isbn = "978-609-01-5234-9", Shelf = "D-11", TotalCopies = 4, CoverClass = "cover-orange", Description = "Žmonijos istorija nuo pirmųjų Homo sapiens iki šiuolaikinio pasaulio." },
        new() { Id = 6, Title = "Balta drobulė", Author = "Antanas Škėma", Genre = "Lietuvių klasika", Year = "1958", Isbn = "978-609-01-6234-0", Shelf = "A-15", TotalCopies = 3, CoverClass = "cover-violet", Description = "Modernistinis romanas apie Antaną Garšvą ir jo trapią vidinę būseną." }
    ];

    private static readonly IReadOnlyList<ReservationViewModel> ReservationData =
    [
        new() { Reader = "Ugnė Rimkutė", ReaderInitials = "UR", BookTitle = "1984", RequestedOn = "2026-11-06", Queue = "1 eilėje", Status = "Laukia" },
        new() { Reader = "Tadas Mikutis", ReaderInitials = "TM", BookTitle = "Balta drobulė", RequestedOn = "2026-11-04", Queue = "2 eilėje", Status = "Laukia" },
        new() { Reader = "Emilija Žukaitė", ReaderInitials = "EŽ", BookTitle = "Sapiens", RequestedOn = "2026-11-02", Queue = "Paruošta atsiimti", Status = "Paruošta" }
    ];

    private static readonly IReadOnlyDictionary<string, PortalPageViewModel> Pages = CreatePages();

    public IActionResult Dashboard()
    {
        var denied = Require(LibraryRoles.Librarian);
        if (denied is not null) return denied;

        var loans = ActiveLoanRows(store.Read()).ToList();
        ViewBag.TotalBooks = Books.Sum(book => book.TotalCopies);
        ViewBag.ActiveLoans = loans.Count;
        ViewBag.Reservations = ReservationData.Count;
        ViewBag.OverdueLoans = loans.Count(loan => loan.Status == "Pavėluota");
        ViewBag.RecentLoans = loans.Take(3);
        ViewBag.WaitingReservations = ReservationData.Take(2);
        return View();
    }

    public IActionResult Page(string? id)
    {
        switch (id)
        {
            case "saved-books": return RedirectToAction(nameof(SavedBooks));
            case "messages": return RedirectToAction(nameof(Messages));
            case "fine-payment": return RedirectToAction(nameof(Fines));
            case "restrict-client":
            case "client-profiles": return RedirectToAction(nameof(ClientProfiles));
            case "due-reminder": return RedirectToAction(nameof(Reminders));
            case "assign-fine": return RedirectToAction(nameof(AssignFine));
            case "review-create": return RedirectToAction(nameof(Catalog));
            case "books-overview": return RedirectToAction(nameof(Catalog));
            case "loan-history":
                return RedirectToAction(nameof(LoanHistory));
            case "profile-edit":
                return RedirectToAction(nameof(EditProfile));
        }

        if (id is null || !Pages.TryGetValue(id, out var page)) return NotFound();

        var denied = Require(page.Role);
        if (denied is not null) return denied;

        if (id == "profile")
        {
            var client = CurrentClient;
            var data = store.Read();
            ViewData["ClientStatus"] = new ClientStatusViewModel(client, data.Restrictions.SingleOrDefault(item => item.ClientId == client.Id));
        }
        return View("PortalPage", page);
    }

    public IActionResult Catalog()
    {
        var denied = Require(LibraryRoles.Librarian, LibraryRoles.Client);
        return denied ?? View(CatalogBooks(store.Read()));
    }

    public IActionResult Book(int id)
    {
        var denied = Require(LibraryRoles.Librarian, LibraryRoles.Client);
        if (denied is not null) return denied;
        var book = FindBook(id);
        if (book is null) return NotFound();

        var data = store.Read();
        var restricted = IsClient && data.Restrictions.Any(item => item.ClientId == CurrentClient.Id);
        var saved = IsClient && data.SavedBooks.TryGetValue(CurrentClient.Id, out var savedBooks) && savedBooks.Contains(id);
        return View(new BookDetailsViewModel(
            book, AvailableCopies(book, data), saved, restricted, data.Reviews.Where(item => item.BookId == id).ToList()));
    }

    public IActionResult Loans()
    {
        var denied = Require(LibraryRoles.Librarian);
        return denied ?? View(ActiveLoanRows(store.Read()).ToList());
    }

    public IActionResult Reservations()
    {
        var denied = Require(LibraryRoles.Librarian);
        return denied ?? View(ReservationData);
    }

    public IActionResult Readers()
    {
        var denied = Require(LibraryRoles.Librarian);
        if (denied is not null) return denied;

        var data = store.Read();
        var readers = LibraryActivityStore.Clients.Select(client => new ReaderViewModel
        {
            Name = client.Name, Initials = client.Initials, Email = client.Email, Phone = client.Phone,
            ActiveLoans = data.Loans.Count(item => item.ClientId == client.Id && item.ReturnedOn is null),
            Status = data.Restrictions.Any(item => item.ClientId == client.Id) ? "Apribotas"
                : data.Fines.Any(fine => fine.ClientId == client.Id && !data.Payments.Any(payment => payment.FineId == fine.Id))
                    ? "Turi skolą" : "Aktyvus"
        });
        return View(readers);
    }

    private IActionResult? Require(params string[] roles)
    {
        var role = CurrentRole;
        if (role is not null && roles.Contains(role)) return null;

        TempData["RoleMessage"] = "Šis langas nepasiekiamas su pasirinkta role.";
        return RedirectToAction("Index", "Home");
    }

    private static IReadOnlyDictionary<string, PortalPageViewModel> CreatePages()
    {
        var pages = new List<PortalPageViewModel>
        {
            new()
            {
                Id = "profile", Role = LibraryRoles.Client, Section = "KLIENTO PASKYRA", Title = "Mano profilis",
                Description = "Kliento paskyros pagrindinis langas. Iš čia pasieksite visas savo paslaugas.",
                Actions = [
                    Action("Redaguoti profilį", "Pakeiskite savo kontaktinius duomenis.", "profile-edit"),
                    Action("Mano rezervacijos", "Peržiūrėkite rezervuotų knygų sąrašą.", "my-reservations"),
                    Action("Apmokėti baudą", "Atidarykite savo baudos apmokėjimo langą.", "fine-payment"),
                    Action("Rekomendacijos", "Atraskite jums siūlomas knygas.", "recommendations"),
                    Action("Skolinimosi istorija", "Peržiūrėkite ankstesnius išdavimus.", "loan-history"),
                    Action("Asmeniniai skaitiniai", "Atidarykite savo išsaugotų knygų sąrašą.", "saved-books"),
                    Action("Pranešimai", "Peržiūrėkite grąžinimo priminimus.", "messages"),
                    Action("Knygų peržiūra", "Raskite knygą ir palikite atsiliepimą.", "catalog")
                ]
            },
            new()
            {
                Id = "profile-edit", Role = LibraryRoles.Client, Section = "KLIENTO PASKYRA", Title = "Profilio redagavimas",
                Description = "Demonstracinė forma – duomenys jau užpildyti ir gali būti laikomi hardcode.", BackPageId = "profile",
                Details = [("Telefonas", "+370 600 00000"), ("Miestas", "Vilnius"), ("Pranešimai", "Įjungti")]
            },
            new()
            {
                Id = "my-reservations", Role = LibraryRoles.Client, Section = "KLIENTO PASKYRA", Title = "Rezervacijų sąrašas",
                Description = "Jūsų laukiančios ir paruoštos atsiimti knygos.", BackPageId = "profile",
                Details = [("1984", "1 vieta eilėje"), ("Balta drobulė", "Paruošta atsiimti iki lapkričio 14 d.")],
                Actions = [Action("Apmokėti baudą", "Atidarykite baudos apmokėjimo langą.", "fine-payment")]
            },
            new()
            {
                Id = "recommendations", Role = LibraryRoles.Client, Section = "KLIENTO PASKYRA", Title = "Rekomendacijos",
                Description = "Knygos, parinktos pagal jūsų ankstesnius skolinimus.", BackPageId = "profile",
                Details = [("Metai", "Alvydas Šlepikas"), ("Keliautojo laiku žmona", "Audrey Niffenegger"), ("Sapiens", "Yuval Noah Harari")]
            },

            new()
            {
                Id = "admin-dashboard", Role = LibraryRoles.Administrator, Section = "ADMINISTRATORIAUS POSISTEMĖ", Title = "Administratoriaus darbo vieta",
                Description = "Pasirinkite, kurią bibliotekos administravimo funkciją norite atlikti.",
                Details = [("Klientai", "124 aktyvūs"), ("Bibliotekininkai", "6 darbuotojai"), ("Šio mėnesio ataskaita", "Paruošta")],
                Actions = [
                    Action("Apriboti kliento profilį", "Valdykite kliento paskyros apribojimą.", "restrict-client"),
                    Action("Priskirti baudą", "Sukurkite baudą konkrečiam klientui.", "assign-fine"),
                    Action("Priminimai apie grąžinimą", "Siųskite klientui pranešimą apie grąžinimą.", "due-reminder"),
                    Action("Pranešti apie rezervaciją", "Siųskite SMS apie paruoštą knygą.", "reservation-notice"),
                    Action("Redaguoti bibliotekininko profilį", "Tvarkykite darbuotojų paskyras.", "librarian-profiles"),
                    Action("Sudaryti bibliotekos statistiką", "Atidarykite bibliotekos statistikos langą.", "statistics")
                ]
            },
            new() { Id = "reservation-notice", Role = LibraryRoles.Administrator, Section = "ADMINISTRATORIAUS POSISTEMĖ", Title = "Pranešimas apie knygos rezervaciją", Description = "SMS pranešimo klientui paruošimo langas.", BackPageId = "admin-dashboard", Details = [("Gavėjas", "+370 600 00000"), ("Knyga", "Balta drobulė"), ("Žinutė", "Knyga jau laukia jūsų bibliotekoje.")] },
            new() { Id = "librarian-profiles", Role = LibraryRoles.Administrator, Section = "ADMINISTRATORIAUS POSISTEMĖ", Title = "Bibliotekininkų profiliai", Description = "Bibliotekininkų paskyrų redagavimo langas.", BackPageId = "admin-dashboard", Details = [("Birutė Kazlauskė", "Katalogavimas"), ("Tomas Jonaitis", "Išdavimai"), ("Rasa Vaitkutė", "Grąžinimai")] },
            new() { Id = "statistics", Role = LibraryRoles.Administrator, Section = "ADMINISTRATORIAUS POSISTEMĖ", Title = "Bibliotekos statistika", Description = "Bibliotekos naudojimo suvestinė ir ataskaitos duomenys.", BackPageId = "admin-dashboard", Details = [("Išduota knygų", "348 šį mėnesį"), ("Naujos rezervacijos", "76"), ("Populiariausia knyga", "Mažasis princas")] },

            new()
            {
                Id = "issue-book", Role = LibraryRoles.Librarian, Section = "BIBLIOTEKININKO POSISTEMĖ", Title = "Knygos išdavimas",
                Description = "Užregistruokite knygos išdavimą klientui.",
                Details = [("Skaitytojas", "Mantas Jankauskas"), ("Knyga", "Mažasis princas"), ("Grąžinti iki", "2026-11-23")]
            },
            new() { Id = "renew-book", Role = LibraryRoles.Librarian, Section = "BIBLIOTEKININKO POSISTEMĖ", Title = "Knygos atnaujinimas", Description = "Pratęskite pasirinktos knygos skolinimosi terminą.", Details = [("Skaitytojas", "Ieva Petrauskaitė"), ("Knyga", "Altorių šešėly"), ("Naujas terminas", "2026-11-26")] },
            new() { Id = "add-book", Role = LibraryRoles.Librarian, Section = "BIBLIOTEKININKO POSISTEMĖ", Title = "Naujos knygos pridėjimas", Description = "Katalogo papildymo langas.", Details = [("Pavadinimas", "Nauja knyga"), ("Autorius", "Autoriaus vardas"), ("Lentyna", "E-03")] },
            new() { Id = "remove-book", Role = LibraryRoles.Librarian, Section = "BIBLIOTEKININKO POSISTEMĖ", Title = "Knygos pašalinimas", Description = "Pašalinkite nurašytą arba prarastą katalogo egzempliorių.", Details = [("Knyga", "Nurašytas egzempliorius"), ("Priežastis", "Sugadinta"), ("Būsena", "Laukia patvirtinimo")] },
            new() { Id = "book-condition", Role = LibraryRoles.Librarian, Section = "BIBLIOTEKININKO POSISTEMĖ", Title = "Knygos būklės peržiūra", Description = "Patikrinkite pasirinktos knygos fizinę būklę.", Details = [("Knyga", "Dievų miškas"), ("Būklė", "Gera"), ("Paskutinė apžiūra", "2026-10-29")], Actions = [Action("Vertinti knygos būklę", "Užregistruokite naują būklės įvertinimą.", "assess-condition")] },
            new() { Id = "assess-condition", Role = LibraryRoles.Librarian, Section = "BIBLIOTEKININKO POSISTEMĖ", Title = "Knygos būklės vertinimas", Description = "Demonstracinė knygos būklės įvertinimo forma.", BackPageId = "book-condition", Details = [("Knyga", "Dievų miškas"), ("Įvertinimas", "Gera"), ("Pastaba", "Viršelis šiek tiek nusidėvėjęs")] }
        };

        return pages.ToDictionary(page => page.Id);
    }

    private static PortalActionViewModel Action(string title, string description, string pageId) =>
        new() { Title = title, Description = description, PageId = pageId };
}
