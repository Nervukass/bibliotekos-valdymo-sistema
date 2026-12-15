using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models;

namespace WebApplication1.Controllers;

public partial class LibraryController
{
    private const int ReminderDaysBefore = 7;

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    // ---------- Darbo vieta ----------

    private async Task<PortalPageViewModel> AdminDashboard() => new()
    {
        Id = "admin-dashboard",
        Role = LibraryRoles.Administrator,
        Section = "ADMINISTRATORIAUS POSISTEMĖ",
        Title = "Administratoriaus darbo vieta",
        Description = "Pasirinkite, kurią bibliotekos administravimo funkciją norite atlikti.",
        Details =
        [
            ("Klientai", (await users.GetUsersInRoleAsync(LibraryRoles.Client)).Count.ToString()),
            ("Bibliotekininkai", (await users.GetUsersInRoleAsync(LibraryRoles.Librarian)).Count.ToString()),
            ("Aktyvūs išdavimai", (await db.Loans.CountAsync(x => x.ReturnedOn == null)).ToString())
        ],
        Actions =
        [
            AdminAction("Klientų profiliai", "Redaguokite arba apribokite klientų paskyras.", "client-profiles"),
            AdminAction("Priskirti baudą", "Sukurkite baudą konkrečiam klientui.", "assign-fine"),
            AdminAction("Priminimai apie grąžinimą", "Praneškite klientui apie grąžinimo terminą.", "due-reminder"),
            AdminAction("Pranešti apie rezervaciją", "Praneškite klientui apie rezervacijos būseną.", "reservation-notice"),
            AdminAction("Bibliotekininkų profiliai", "Tvarkykite darbuotojų paskyras.", "librarian-profiles"),
            AdminAction("Bibliotekos statistika", "Sudarykite ir atsisiųskite ataskaitą.", "statistics")
        ]
    };

    private static PortalActionViewModel AdminAction(string title, string description, string pageId) =>
        new() { Title = title, Description = description, PageId = pageId };

    // ---------- Klientai ----------

    [Authorize(Roles = LibraryRoles.Administrator)]
    public async Task<IActionResult> ClientProfiles()
    {
        var today = Today;
        var fines = await db.Fines.Where(x => x.Status == FineStatus.Unpaid)
            .GroupBy(x => x.ClientId).Select(g => new { g.Key, Sum = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.Key, x => x.Sum);
        var overdue = await db.Loans.Where(x => x.ReturnedOn == null && x.DueOn < today)
            .GroupBy(x => x.ClientId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        return View((await users.GetUsersInRoleAsync(LibraryRoles.Client))
            .OrderBy(x => x.LastName).ThenBy(x => x.FirstName)
            .Select(x => new ClientRowViewModel(x.Id, x.DisplayName, x.Email ?? "—", x.IsRestricted,
                fines.GetValueOrDefault(x.Id), overdue.GetValueOrDefault(x.Id)))
            .ToList());
    }

    [Authorize(Roles = LibraryRoles.Administrator), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RestrictClient(string clientId, bool restrict, string? reason)
    {
        var client = await FindInRole(clientId, LibraryRoles.Client);
        if (client is null) return NotFound();

        var text = reason?.Trim();
        if (restrict && (string.IsNullOrEmpty(text) || text.Length > 300))
            return Done(false, "Įrašykite apribojimo priežastį iki 300 ženklų.", nameof(ClientProfiles));

        client.IsRestricted = restrict;
        db.Notifications.Add(NewNotification(client.Id,
            restrict ? "Jūsų profilis apribotas" : "Profilio apribojimas atšauktas",
            restrict ? $"Priežastis: {text}" : "Galite vėl naudotis visomis bibliotekos paslaugomis."));
        await db.SaveChangesAsync();
        return Done(true, restrict ? "Kliento profilis apribotas." : "Profilio apribojimas atšauktas.", nameof(ClientProfiles));
    }

    // ---------- Profilių redagavimas ----------

    [Authorize(Roles = LibraryRoles.Administrator)]
    public async Task<IActionResult> Librarians() =>
        View((await users.GetUsersInRoleAsync(LibraryRoles.Librarian))
            .OrderBy(x => x.LastName).ThenBy(x => x.FirstName)
            .Select(x => new LibrarianRowViewModel(x.Id, x.DisplayName, x.Email ?? "—", x.PhoneNumber))
            .ToList());

    [Authorize(Roles = LibraryRoles.Administrator), HttpGet]
    public async Task<IActionResult> EditUser(string id)
    {
        var (user, isLibrarian) = await FindEditable(id);
        if (user is null) return NotFound();

        return View(new EditUserViewModel
        {
            Id = user.Id, IsLibrarian = isLibrarian, FirstName = user.FirstName, LastName = user.LastName,
            Email = user.Email ?? "", PhoneNumber = user.PhoneNumber, Gender = user.Gender, Address = user.Address
        });
    }

    [Authorize(Roles = LibraryRoles.Administrator), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditUser(EditUserViewModel model)
    {
        var (user, isLibrarian) = await FindEditable(model.Id);
        if (user is null) return NotFound();
        model.IsLibrarian = isLibrarian;
        if (!ModelState.IsValid) return View(model);

        user.FirstName = model.FirstName.Trim();
        user.LastName = model.LastName.Trim();
        user.Email = user.UserName = model.Email.Trim();
        user.PhoneNumber = model.PhoneNumber?.Trim();
        user.Gender = model.Gender?.Trim();
        user.Address = model.Address?.Trim();

        var result = await users.UpdateAsync(user);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return View(model);
        }

        return Done(true, "Profilis atnaujintas.", isLibrarian ? nameof(Librarians) : nameof(ClientProfiles));
    }

    // ---------- Baudos ----------

    [Authorize(Roles = LibraryRoles.Administrator), HttpGet]
    public async Task<IActionResult> AssignFine(string? clientId)
    {
        ViewData["SelectedClient"] = clientId;
        return View((await users.GetUsersInRoleAsync(LibraryRoles.Client))
            .OrderBy(x => x.LastName).ThenBy(x => x.FirstName)
            .Select(x => new UserOptionViewModel(x.Id, $"{x.DisplayName} ({x.Email})"))
            .ToList());
    }

    [Authorize(Roles = LibraryRoles.Administrator), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignFine(string clientId, string? amount, string? reason, DateOnly dueOn)
    {
        var client = await FindInRole(clientId, LibraryRoles.Client);
        var text = reason?.Trim();
        var validAmount = decimal.TryParse(amount?.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var euros);

        if (client is null || !ModelState.IsValid || !validAmount || euros is < 0.01m or > 1000m
            || euros != decimal.Round(euros, 2) || string.IsNullOrEmpty(text) || text.Length > 300 || dueOn < Today)
            return Done(false, "Pasirinkite klientą, nurodykite sumą nuo 0,01 iki 1000 EUR, priežastį ir galiojantį terminą.", nameof(AssignFine), new { clientId });

        db.Fines.Add(new Fine
        {
            ClientId = client.Id, AdministratorId = UserId, Amount = euros, Reason = text,
            AssignedOn = Today, DueOn = dueOn, Status = FineStatus.Unpaid
        });
        var notification = NewNotification(client.Id, "Jums priskirta bauda",
            $"Suma: {euros:0.00} EUR. Priežastis: {text}. Apmokėti iki {dueOn:yyyy-MM-dd}.");
        db.Notifications.Add(notification);
        await db.SaveChangesAsync();

        var email = await TrySendEmail(client, notification);
        return Done(true, $"Bauda priskirta klientui. {email}", nameof(AssignFine), new { clientId });
    }

    // ---------- Grąžinimo priminimai ----------

    [Authorize(Roles = LibraryRoles.Administrator), HttpGet]
    public async Task<IActionResult> Reminders()
    {
        var loans = await ActiveLoans().OrderBy(x => x.DueOn).ToListAsync();
        var clientIds = loans.Select(x => x.ClientId).Distinct().ToList();
        var sent = await db.Notifications.Where(x => clientIds.Contains(x.RecipientId)).ToListAsync();

        return View(loans.Select(loan =>
        {
            var last = sent.Where(x => x.RecipientId == loan.ClientId && x.Subject == ReminderSubject(loan))
                .MaxBy(x => x.SentAt);
            return new ReminderRowViewModel(loan.Id, loan.Client.DisplayName, loan.BookCopy.Book.Title,
                loan.BookCopy.InventoryNumber, loan.DueOn, last?.SentAt, last?.Type == NotificationType.Email);
        }).ToList());
    }

    [Authorize(Roles = LibraryRoles.Administrator), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SendReminder(int loanId)
    {
        var loan = await ActiveLoans().SingleOrDefaultAsync(x => x.Id == loanId);
        if (loan is null) return Done(false, "Pasirinkite aktyvų išdavimą.", nameof(Reminders));
        if (loan.DueOn > Today.AddDays(ReminderDaysBefore))
            return Done(false, $"Priminimas siunčiamas likus ne daugiau kaip {ReminderDaysBefore} dienoms.", nameof(Reminders));

        var subject = ReminderSubject(loan);
        if (await SentToday(loan.ClientId, subject))
            return Done(false, "Priminimas apie šį išdavimą šiandien jau išsiųstas.", nameof(Reminders));

        var book = $"„{loan.BookCopy.Book.Title}“ (egz. {loan.BookCopy.InventoryNumber})";
        var notification = NewNotification(loan.ClientId, subject, loan.DueOn < Today
            ? $"Knygos {book} grąžinimo terminas buvo {loan.DueOn:yyyy-MM-dd}. Prašome ją grąžinti bibliotekoje."
            : $"Prašome grąžinti knygą {book} iki {loan.DueOn:yyyy-MM-dd}.");
        db.Notifications.Add(notification);
        await db.SaveChangesAsync();

        var email = await TrySendEmail(loan.Client, notification);
        return Done(true, $"Priminimas išsaugotas kliento pranešimuose. {email}", nameof(Reminders));
    }

    private IQueryable<Loan> ActiveLoans() =>
        db.Loans.Include(x => x.Client).Include(x => x.BookCopy).ThenInclude(x => x.Book).Where(x => x.ReturnedOn == null);

    // Tema identifikuoja egzempliorių ir terminą, todėl pratęsus išdavimą priminimą galima siųsti iš naujo.
    private static string ReminderSubject(Loan loan) =>
        $"Grąžinimo priminimas: {loan.BookCopy.InventoryNumber}, iki {loan.DueOn:yyyy-MM-dd}";

    // ---------- Rezervacijų pranešimai ----------

    [Authorize(Roles = LibraryRoles.Administrator), HttpGet]
    public async Task<IActionResult> ReservationNotices()
    {
        var reservations = await OpenReservations().OrderBy(x => x.BookId).ThenBy(x => x.QueueNumber).ToListAsync();
        var bookIds = reservations.Select(x => x.BookId).Distinct().ToList();
        var free = await db.BookCopies.Where(x => bookIds.Contains(x.BookId) && x.Availability == CopyAvailability.Available)
            .GroupBy(x => x.BookId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        var clientIds = reservations.Select(x => x.ClientId).Distinct().ToList();
        var sent = await db.Notifications.Where(x => clientIds.Contains(x.RecipientId)).ToListAsync();

        return View(reservations.Select(r => new ReservationNoticeRowViewModel(
            r.Id, r.Client.DisplayName, r.Client.PhoneNumber ?? "—", r.Book.Title, r.QueueNumber, r.Status,
            free.GetValueOrDefault(r.BookId),
            sent.Where(x => x.RecipientId == r.ClientId && x.Subject == ReservationSubject(r)).MaxBy(x => x.SentAt)?.SentAt))
            .ToList());
    }

    [Authorize(Roles = LibraryRoles.Administrator), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SendReservationNotice(int reservationId)
    {
        var reservation = await OpenReservations().SingleOrDefaultAsync(x => x.Id == reservationId);
        if (reservation is null) return Done(false, "Rezervacija nerasta.", nameof(ReservationNotices));

        var subject = ReservationSubject(reservation);
        if (await SentToday(reservation.ClientId, subject))
            return Done(false, "Pranešimas apie šią rezervaciją šiandien jau išsiųstas.", nameof(ReservationNotices));

        var free = await db.BookCopies.CountAsync(x => x.BookId == reservation.BookId && x.Availability == CopyAvailability.Available);
        var ready = reservation.Status == ReservationStatus.Ready || reservation.QueueNumber <= free;
        var notification = NewNotification(reservation.ClientId, subject, ready
            ? $"Knyga „{reservation.Book.Title}“ jau laukia jūsų bibliotekoje."
            : $"Jūsų vieta knygos „{reservation.Book.Title}“ rezervacijos eilėje: {reservation.QueueNumber}.");
        db.Notifications.Add(notification);
        await db.SaveChangesAsync();

        var email = await TrySendEmail(reservation.Client, notification);
        return Done(true, $"Pranešimas išsaugotas kliento pranešimuose (SMS nesiunčiama). {email}", nameof(ReservationNotices));
    }

    private IQueryable<Reservation> OpenReservations() =>
        db.Reservations.Include(x => x.Client).Include(x => x.Book)
            .Where(x => x.Status == ReservationStatus.Waiting || x.Status == ReservationStatus.Ready);

    private static string ReservationSubject(Reservation r) => $"Rezervacija Nr. {r.Id}: {r.Book.Title}";

    // ---------- Statistika ----------

    [Authorize(Roles = LibraryRoles.Administrator), HttpGet]
    public async Task<IActionResult> Statistics(DateOnly? from, DateOnly? to)
    {
        var end = to ?? Today;
        var start = from ?? end.AddMonths(-1);
        if (start > end) (start, end) = (end, start);

        return View(new StatisticsViewModel(start, end, await Figures(start, end),
            await db.LibraryReports.OrderByDescending(x => x.CreatedAt).Take(20).ToListAsync()));
    }

    [Authorize(Roles = LibraryRoles.Administrator), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveReport(DateOnly from, DateOnly to, string? title, string? conclusions)
    {
        if (!ModelState.IsValid || from > to || string.IsNullOrWhiteSpace(title) || title.Trim().Length > 200)
            return Done(false, "Nurodykite ataskaitos pavadinimą (iki 200 ženklų) ir teisingą laikotarpį.", nameof(Statistics));

        db.LibraryReports.Add(new LibraryReport
        {
            Title = title.Trim(), PeriodStart = from, PeriodEnd = to,
            Content = string.Join('\n', (await Figures(from, to)).Select(x => $"{x.Label}: {x.Value}")),
            Conclusions = conclusions?.Trim(), AdministratorId = UserId, CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
        return Done(true, "Ataskaita išsaugota.", nameof(Statistics), new { from = from.ToString("yyyy-MM-dd"), to = to.ToString("yyyy-MM-dd") });
    }

    [Authorize(Roles = LibraryRoles.Administrator)]
    public async Task<IActionResult> DownloadReport(int id)
    {
        var report = await db.LibraryReports.FindAsync(id);
        if (report is null) return NotFound();

        var text = $"{report.Title}\nLaikotarpis: {report.PeriodStart:yyyy-MM-dd} – {report.PeriodEnd:yyyy-MM-dd}\n\n{report.Content}\n";
        if (!string.IsNullOrWhiteSpace(report.Conclusions)) text += $"\nIšvados:\n{report.Conclusions}\n";
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(text)).ToArray(),
            "text/plain; charset=utf-8", $"ataskaita-{report.Id}.txt");
    }

    private async Task<IReadOnlyList<(string Label, string Value)>> Figures(DateOnly from, DateOnly to)
    {
        var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local)).ToUniversalTime();
        var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Local)).ToUniversalTime();
        var today = Today;

        var loans = db.Loans.Where(x => x.IssuedOn >= from && x.IssuedOn <= to);
        var popular = await loans.GroupBy(x => x.BookCopy.Book.Title)
            .Select(g => new { Title = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Title).FirstOrDefaultAsync();
        var fines = db.Fines.Where(x => x.AssignedOn >= from && x.AssignedOn <= to && x.Status != FineStatus.Cancelled);
        var paid = await db.FinePayments.Where(x => x.PaidAt >= start && x.PaidAt < end).SumAsync(x => x.Amount);

        return
        [
            ("Išduota knygų", (await loans.CountAsync()).ToString()),
            ("Grąžinta knygų", (await db.Loans.CountAsync(x => x.ReturnedOn >= from && x.ReturnedOn <= to)).ToString()),
            ("Šiuo metu vėluojama", (await db.Loans.CountAsync(x => x.ReturnedOn == null && x.DueOn < today)).ToString()),
            ("Populiariausia knyga", popular is null ? "—" : $"{popular.Title} ({popular.Count})"),
            ("Naujos rezervacijos", (await db.Reservations.CountAsync(x => x.ReservedAt >= start && x.ReservedAt < end)).ToString()),
            ("Nauji atsiliepimai", (await db.BookReviews.CountAsync(x => x.CreatedAt >= start && x.CreatedAt < end)).ToString()),
            ("Priskirta baudų", $"{await fines.CountAsync()} ({await fines.SumAsync(x => x.Amount):0.00} EUR)"),
            ("Apmokėta baudų", $"{paid:0.00} EUR"),
            ("Knygų egzemplioriai", (await db.BookCopies.CountAsync(x => x.Availability != CopyAvailability.Removed)).ToString())
        ];
    }

    // ---------- Bendra ----------

    private async Task<ApplicationUser?> FindInRole(string? id, string role)
    {
        if (string.IsNullOrEmpty(id)) return null;
        var user = await users.FindByIdAsync(id);
        return user is not null && await users.IsInRoleAsync(user, role) ? user : null;
    }

    // Administratorius redaguoja tik klientų ir bibliotekininkų paskyras.
    private async Task<(ApplicationUser? User, bool IsLibrarian)> FindEditable(string? id)
    {
        var librarian = await FindInRole(id, LibraryRoles.Librarian);
        var user = librarian ?? await FindInRole(id, LibraryRoles.Client);
        if (user is not null && await users.IsInRoleAsync(user, LibraryRoles.Administrator)) user = null;
        return (user, librarian is not null);
    }

    private static Notification NewNotification(string recipientId, string subject, string text) => new()
    {
        RecipientId = recipientId, Subject = subject, Text = text,
        SentAt = DateTimeOffset.UtcNow, Type = NotificationType.Sms
    };

    private async Task<bool> SentToday(string recipientId, string subject)
    {
        var since = new DateTimeOffset(DateTime.Today).ToUniversalTime();
        return await db.Notifications.AnyAsync(x => x.RecipientId == recipientId && x.Subject == subject && x.SentAt >= since);
    }

    // Grąžina sakinį apie el. laišką. Pavykus išsiųsti, pranešimo tipas pakeičiamas į Email.
    private async Task<string> TrySendEmail(ApplicationUser recipient, Notification notification)
    {
        var host = configuration["Email:Host"];
        var from = configuration["Email:From"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(recipient.Email))
            return "El. laiškas nesiųstas, nes nenustatytas SMTP serveris.";

        try
        {
            using var mail = new MailMessage(from, recipient.Email, notification.Subject, notification.Text);
            using var smtp = new SmtpClient(host, configuration.GetValue("Email:Port", 587))
            {
                EnableSsl = configuration.GetValue("Email:EnableSsl", true),
                Timeout = 10_000
            };
            var username = configuration["Email:Username"];
            if (!string.IsNullOrWhiteSpace(username))
                smtp.Credentials = new NetworkCredential(username, configuration["Email:Password"]);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await smtp.SendMailAsync(mail, timeout.Token);
        }
        catch (Exception exception) when (exception is SmtpException or FormatException or ArgumentException
            or InvalidOperationException or OperationCanceledException)
        {
            return "El. laiško išsiųsti nepavyko.";
        }

        notification.Type = NotificationType.Email;
        await db.SaveChangesAsync();
        return "El. laiškas išsiųstas.";
    }

    private IActionResult Done(bool success, string message, string action, object? values = null)
    {
        TempData[success ? "ActivitySuccess" : "ActivityError"] = message;
        return RedirectToAction(action, values);
    }
}
