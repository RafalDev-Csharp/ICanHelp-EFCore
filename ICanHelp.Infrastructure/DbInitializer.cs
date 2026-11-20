using ICanHelp.Core.Entities;
using ICanHelp.Core.ValueObjects;
using ICanHelp.Infrastructure.DAL;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ICanHelp.Infrastructure;

/// <summary>On application start: applies pending migrations and seeds the categories.</summary>
internal sealed class DbInitializer(IServiceProvider serviceProvider) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // A hosted service is a singleton, the DbContext is scoped - so we create a scope.
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ICanHelpDbContext>();

        if (!db.Database.GetMigrations().Any())
        {
            return; // no migrations yet (dotnet ef migrations add Init)
        }

        await WaitForDatabaseAsync(db, cancellationToken);
        await db.Database.MigrateAsync(cancellationToken);

        if (await db.Categories.AnyAsync(cancellationToken))
        {
            return;
        }

        db.Categories.AddRange(CreateCategories());
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>
    /// Azure SQL serverless (free offer) pauses after an hour without traffic; the first login after that fails
    /// (error 40613 "database is not currently available") while it resumes, which takes up to about a minute.
    /// Without waiting, the app would crash on start and App Service would restart it in a loop.
    /// </summary>
    private static async Task WaitForDatabaseAsync(ICanHelpDbContext db, CancellationToken cancellationToken)
    {
        var delay = TimeSpan.FromSeconds(5);
        var deadline = DateTime.UtcNow.AddMinutes(3);
        while (true)
        {
            try
            {
                await db.Database.OpenConnectionAsync(cancellationToken);
                await db.Database.CloseConnectionAsync();
                return;
            }
            catch (Exception ex) when (FindSqlException(ex) is { } sql && !IsTransient(sql))
            {
                return; // e.g. 4060 – the database does not exist yet; MigrateAsync creates it (local Docker)
            }
            catch (Exception ex) when (FindSqlException(ex) is not null && DateTime.UtcNow < deadline)
            {
                await Task.Delay(delay, cancellationToken);
                delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 30));
            }
        }
    }

    // Azure SQL transient errors: resuming / reconfiguring / busy, -2 = timeout, 233 / 10053 / 10054 = connection dropped
    private static readonly HashSet<int> TransientErrors = [40613, 40197, 40501, 49918, 49919, 49920, 4221, 10928, 10929, -2, 233, 10053, 10054];

    // EF wraps the SqlException (e.g. in InvalidOperationException "…transient failure…")
    private static Microsoft.Data.SqlClient.SqlException? FindSqlException(Exception? ex)
    {
        for (; ex is not null; ex = ex.InnerException)
        {
            if (ex is Microsoft.Data.SqlClient.SqlException sql)
            {
                return sql;
            }
        }

        return null;
    }

    private static bool IsTransient(Microsoft.Data.SqlClient.SqlException ex) =>
        ex.Errors.Cast<Microsoft.Data.SqlClient.SqlError>().Any(error => TransientErrors.Contains(error.Number));

    private static IEnumerable<Category> CreateCategories()
    {
        var data = new Dictionary<string, string[]>
        {
            // Nazwy kategorii = klucze ikon na froncie (ICanHelp.Web/src/app/core/categories/category-icons.ts).
            ["Hydraulika"] =
                ["Cieknący kran / spłuczka", "Udrażnianie odpływu", "Montaż armatury i AGD", "Inne"],
            ["Elektryka"] =
                ["Gniazdka i włączniki", "Montaż lamp", "Drobne awarie", "Inne"],
            ["Drobne naprawy domowe"] =
                ["Złota rączka", "Drzwi, okna, zamki", "Wieszanie półek, karniszy, obrazów", "Uszczelnianie, silikonowanie", "Inne"],
            ["Malowanie i wykończenia"] =
                ["Malowanie ścian", "Tapetowanie", "Drobne poprawki (gips, fugi)", "Inne"],
            ["Meble i montaż"] =
                ["Składanie mebli", "Naprawa mebli", "Montaż TV i sprzętu na ścianie", "Inne"],
            ["Ogród i podwórko"] =
                ["Koszenie trawy", "Przycinanie drzew i krzewów", "Sprzątanie posesji", "Odśnieżanie", "Inne"],
            ["Sprzątanie"] =
                ["Sprzątanie mieszkania", "Mycie okien", "Sprzątanie po remoncie", "Pranie tapicerki", "Inne"],
            ["Przeprowadzki i transport"] =
                ["Pomoc przy przeprowadzce", "Wniesienie / zniesienie", "Przewóz rzeczy", "Wywóz gratów", "Inne"],
            ["Auto i rower"] =
                ["Wymiana kół i opon", "Drobne naprawy auta", "Rozruch, pomoc na drodze", "Serwis roweru", "Inne"],
            ["Komputery i elektronika"] =
                ["Pomoc z komputerem / telefonem", "Internet, Wi-Fi, drukarka", "Naprawa sprzętu RTV/AGD", "Inne"],
            ["Korepetycje i nauka"] =
                ["Matematyka i przedmioty ścisłe", "Języki obce", "Przygotowanie do egzaminów", "Nauka gry na instrumencie", "Inne"],
            ["Porady i pomoc codzienna"] =
                ["Opieka nad zwierzętami", "Zakupy i sprawy do załatwienia", "Pomoc osobom starszym", "Pisma i formalności", "Inne"]
        };

        foreach (var (categoryName, subcategories) in data)
        {
            var category = new Category(Id.New(), categoryName);

            foreach (var subcategoryName in subcategories)
            {
                category.AddSubcategory(Id.New(), subcategoryName);
            }

            yield return category;
        }
    }
}
