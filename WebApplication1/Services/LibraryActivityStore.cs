using System.Text.Json;
using WebApplication1.Models;

namespace WebApplication1.Services;

public sealed class LibraryActivityStore(IWebHostEnvironment environment, IConfiguration configuration)
{
    private readonly object gate = new();
    private readonly string path = Path.GetFullPath(
        configuration["Library:DataPath"] ?? "App_Data/library-activity.json", environment.ContentRootPath);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static readonly IReadOnlyList<ClientAccount> Clients =
    [
        new(1, "Austėja Petrauskaitė", "AP", "austeja@example.test", "+370 600 00000"),
        new(2, "Ieva Petrauskaitė", "IP", "ieva.petrauskaite@email.lt", "+370 612 12345"),
        new(3, "Mantas Jankauskas", "MJ", "mantas.jankauskas@email.lt", "+370 614 56789"),
        new(4, "Gabija Kazlauskė", "GK", "gabija.kazlauske@email.lt", "+370 687 32109"),
        new(5, "Lukas Vaitkus", "LV", "lukas.vaitkus@email.lt", "+370 699 45678")
    ];

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    public LibraryActivity Read()
    {
        lock (gate) return Load();
    }

    public string? Update(Func<LibraryActivity, string?> change)
    {
        lock (gate)
        {
            var data = Load();
            var error = change(data);
            if (error is null) Save(data);
            return error;
        }
    }

    private LibraryActivity Load()
    {
        if (File.Exists(path))
        {
            using var input = File.OpenRead(path);
            return JsonSerializer.Deserialize<LibraryActivity>(input, JsonOptions)
                ?? throw new InvalidDataException("Nepavyko nuskaityti bibliotekos duomenų.");
        }

        var today = Today;
        var data = new LibraryActivity
        {
            Loans =
            [
                new(1, 2, 1, "INV-001-04", today.AddDays(-12), today.AddDays(2)),
                new(2, 3, 3, "INV-003-03", today.AddDays(-8), today.AddDays(6)),
                new(3, 4, 4, "INV-004-02", today.AddDays(-19), today.AddDays(-5)),
                new(4, 5, 2, "INV-002-01", today.AddDays(-6), today.AddDays(8)),
                new(5, 1, 1, "INV-001-05", today.AddDays(-10), today.AddDays(4)),
                new(6, 1, 3, "INV-003-02", today.AddDays(-30), today.AddDays(-16)) { ReturnedOn = today.AddDays(-17) },
                new(7, 1, 4, "INV-004-01", today.AddDays(-50), today.AddDays(-36)) { ReturnedOn = today.AddDays(-36) },
                new(8, 2, 2, "INV-002-02", today.AddDays(-4), today.AddDays(10)),
                new(9, 3, 2, "INV-002-03", today.AddDays(-3), today.AddDays(11)),
                new(10, 4, 2, "INV-002-04", today.AddDays(-2), today.AddDays(12)),
                new(11, 3, 6, "INV-006-02", today.AddDays(-5), today.AddDays(9)),
                new(12, 5, 6, "INV-006-03", today.AddDays(-1), today.AddDays(13))
            ],
            SavedBooks = new() { [1] = [3, 5] },
            Reviews =
            [
                new(1, null, "Justė R.", 5, "Įtraukianti ir ilgai atmintyje išliekanti knyga."),
                new(3, null, "Tomas K.", 5, "Trumpa istorija, prie kurios norisi sugrįžti.")
            ],
            Fines =
            [
                new(1, 1, 2m, "Pavėluotas grąžinimas", today.AddDays(-2), today.AddDays(12)),
                new(2, 4, 2m, "Pavėluotas grąžinimas", today.AddDays(-1), today.AddDays(13))
            ]
        };
        Save(data);
        return data;
    }

    private void Save(LibraryActivity data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + ".tmp";
        using (var output = File.Create(temporaryPath))
        {
            JsonSerializer.Serialize(output, data, JsonOptions);
        }
        File.Move(temporaryPath, path, overwrite: true);
    }
}
