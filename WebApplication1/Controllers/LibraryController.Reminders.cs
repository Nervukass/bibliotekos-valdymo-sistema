/* Legacy JSON implementation removed.\nusing System.Net;
using System.Net.Mail;
using Microsoft.AspNetCore.Mvc;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

public partial class LibraryController
{
    [HttpGet]
    public IActionResult Reminders()
    {
        var denied = Require(LibraryRoles.Administrator);
        if (denied is not null) return denied;

        var data = store.Read();
        ViewData["LatestReminders"] = data.Notifications.GroupBy(item => item.LoanId)
            .ToDictionary(group => group.Key, group => group.MaxBy(item => item.Id)!);
        ViewData["EmailEnabled"] = !string.IsNullOrWhiteSpace(configuration["Email:Host"]);
        return View(LoanOptions(data.Loans.Where(item => item.ReturnedOn is null)).ToList());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SendReminder(int loanId)
    {
        var denied = Require(LibraryRoles.Administrator);
        if (denied is not null) return denied;

        var status = "Priminimas pateiktas kliento pranešimuose.";
        var error = store.Update(data =>
        {
            var option = LoanOptions(data.Loans.Where(item => item.Id == loanId && item.ReturnedOn is null)).SingleOrDefault();
            if (option is null) return "Pasirinkite aktyvų išdavimą.";

            var today = LibraryActivityStore.Today;
            var notification = data.Notifications.SingleOrDefault(item =>
                item.LoanId == loanId && DateOnly.FromDateTime(item.SentAt.LocalDateTime) == today);
            var firstReminderToday = notification is null;
            if (notification is null)
            {
                var id = data.Notifications.Count == 0 ? 1 : data.Notifications.Max(item => item.Id) + 1;
                var overdue = option.Loan.DueOn < today;
                var subject = overdue ? "Knygos grąžinimo terminas praėjo" : "Priminimas apie knygos grąžinimą";
                var book = $"„{option.Book.Title}“ (egz. {option.Loan.InventoryNumber})";
                var message = overdue
                    ? $"Knygos {book} grąžinimo terminas buvo {option.Loan.DueOn:yyyy-MM-dd}. Prašome ją grąžinti bibliotekoje."
                    : $"Prašome grąžinti knygą {book} iki {option.Loan.DueOn:yyyy-MM-dd}.";
                notification = new(id, option.Client.Id, loanId, subject, message, DateTimeOffset.UtcNow);
                data.Notifications.Add(notification);
            }

            var host = configuration["Email:Host"];
            if (string.IsNullOrWhiteSpace(host) || notification.EmailSent)
                return firstReminderToday ? null : "Priminimas apie šį išdavimą šiandien jau išsiųstas.";

            var recipient = configuration[$"Email:Recipients:{option.Client.Id}"];
            var from = configuration["Email:From"];
            if (string.IsNullOrWhiteSpace(recipient) || string.IsNullOrWhiteSpace(from))
            {
                status += " El. laiškui reikia nustatyti siuntėjo ir pasirinkto kliento adresus.";
                return null;
            }

            try
            {
                using var mail = new MailMessage(from, recipient, notification.Subject, notification.Message);
                using var smtp = new SmtpClient(host, configuration.GetValue("Email:Port", 587))
                {
                    EnableSsl = configuration.GetValue("Email:EnableSsl", true),
                    Timeout = 10_000
                };
                var username = configuration["Email:Username"];
                if (!string.IsNullOrWhiteSpace(username))
                    smtp.Credentials = new NetworkCredential(username, configuration["Email:Password"]);
                smtp.Send(mail);
                notification.EmailSent = true;
                status += " El. laiškas išsiųstas.";
            }
            catch (Exception exception) when (exception is SmtpException or FormatException or ArgumentException or InvalidOperationException)
            {
                status += " El. laiško išsiųsti nepavyko. Siuntimą galite pakartoti.";
            }

            return null;
        });
        return Result(error, status, nameof(Reminders));
    }

    public IActionResult Messages()
    {
        var denied = Require(LibraryRoles.Client);
        if (denied is not null) return denied;

        return View(store.Read().Notifications.Where(item => item.ClientId == CurrentClient.Id)
            .OrderByDescending(item => item.SentAt).ToList());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ReadMessage(int id)
    {
        var denied = Require(LibraryRoles.Client);
        if (denied is not null) return denied;
        var clientId = CurrentClient.Id;
        var error = store.Update(data =>
        {
            var notification = data.Notifications.SingleOrDefault(item => item.Id == id && item.ClientId == clientId);
            if (notification is null) return "Pranešimas nerastas.";
            notification.IsRead = true;
            return null;
        });
        return Result(error, "Pranešimas pažymėtas kaip perskaitytas.", nameof(Messages));
    }
}
*/
