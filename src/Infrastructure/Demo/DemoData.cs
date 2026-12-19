using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PharmaTrace.Application.Common;
using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Catalog;
using PharmaTrace.Domain.Common;
using PharmaTrace.Domain.Identity;
using PharmaTrace.Domain.Serialization;
using PharmaTrace.Infrastructure.Persistence;
using PharmaTrace.Infrastructure.Serialization;

namespace PharmaTrace.Infrastructure.Demo;

/// <summary>
/// Invented data to try the app. It is always the same, so a problem is easy to repeat.
/// It only adds what is missing, so it is safe to run again after a new milestone.
/// </summary>
public static class DemoData
{
    private static readonly DemoCompany[] Companies =
    [
        new("Nile Pharma Factory", CompanyType.Factory, "nile-pharma.test", ["Main factory", "Factory warehouse"], "9506020"),
        new("Delta Medical Factory", CompanyType.Factory, "delta-medical.test", ["Delta factory"], "9506030"),
        new("Cairo Distribution", CompanyType.Distributor, "cairo-distribution.test", ["Cairo store", "Giza store"]),
        new("Alexandria Distribution", CompanyType.Distributor, "alex-distribution.test", ["Alexandria store"]),
        new("Hope Pharmacy", CompanyType.Pharmacy, "hope-pharmacy.test", ["Nasr City shop", "Maadi shop"]),
        new("Sunrise Pharmacy", CompanyType.Pharmacy, "sunrise-pharmacy.test", ["Sunrise shop"]),
    ];

    // Invented names. They are not real medicines.
    private static readonly DemoProducts[] Products =
    [
        new("Nile Pharma Factory",
            ["Demorin", "Testacil", "Fakadol", "Samplexin", "Mockaprin", "Trialin", "Protocet", "Placeborin"]),
        new("Delta Medical Factory", ["Examplol", "Draftazole"]),
    ];

    private static readonly string[] Strengths = ["100 mg, 10 tablets", "250 mg, 20 tablets", "500 mg, 30 tablets"];

    /// <summary>Adds the missing rows and returns how many it added.</summary>
    public static async Task<DemoDataResult> AddAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        // Nobody is signed in here, so the company filter would hide every row. That is why the
        // queries below use IgnoreQueryFilters.
        var db = services.GetRequiredService<PharmaTraceDbContext>();
        var passwords = services.GetRequiredService<IPasswords>();
        var time = services.GetRequiredService<TimeProvider>();
        var today = time.Today();

        // The same local password as the first Admin, so there is no second password in the code.
        var password = services.GetRequiredService<IConfiguration>()["FirstAdmin:Password"];
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("FirstAdmin:Password is missing. The demo users need it.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var users = new List<string>();
        var glnNumber = 0;

        foreach (var demo in Companies)
        {
            var company = await db.Companies.IgnoreQueryFilters()
                .SingleOrDefaultAsync(saved => saved.Name == demo.Name, cancellationToken);
            if (company is null)
            {
                company = new Company(Guid.CreateVersion7(), demo.Name, demo.Type);
                db.Companies.Add(company);
            }

            // 950 is the GS1 prefix for examples. The SSCC of a carton starts with this number.
            if (demo.Gs1Prefix is not null && company.Gs1Prefix is null)
            {
                company.SetGs1Prefix(demo.Gs1Prefix);
            }

            foreach (var name in demo.Locations)
            {
                // 950 is the GS1 prefix for examples, so these codes belong to no real company.
                var gln = WithCheckDigit($"95060100{++glnNumber:D4}");
                if (!await db.Locations.IgnoreQueryFilters().AnyAsync(saved => saved.Gln == gln, cancellationToken))
                {
                    db.Locations.Add(new Location(Guid.CreateVersion7(), company.Id, gln, name));
                }
            }

            var email = $"user@{demo.EmailDomain}";
            users.Add(email);
            if (!await db.Users.IgnoreQueryFilters().AnyAsync(saved => saved.Email == email, cancellationToken))
            {
                var hash = passwords.Hash(password);
                var user = User.CreateForCompany(Guid.CreateVersion7(), email, hash, company);
                user.ChangePassword(hash); // A demo user can start at once, without a new password.
                db.Users.Add(user);
            }
        }

        var added = await db.SaveChangesAsync(cancellationToken);
        added += await AddProductsAsync(db, today, cancellationToken);
        added += await StartProductionAsync(db, today, cancellationToken);
        var packing = new DemoPacking(db, today, time.GetUtcNow());
        added += await packing.AddAsync(Products[0].Factory, Products[1].Factory, cancellationToken);
        added += await new DemoShipping(db, time.GetUtcNow())
            .AddAsync(Products[0].Factory, Products[1].Factory, cancellationToken);
        added += await new DemoReceiving(db, time).AddAsync(packing, Products[0].Factory, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new DemoDataResult(added, users);
    }

    private static async Task<int> AddProductsAsync(
        PharmaTraceDbContext db, DateOnly today, CancellationToken cancellationToken)
    {
        var productNumber = 0;

        foreach (var demo in Products)
        {
            var factory = await db.Companies.IgnoreQueryFilters()
                .SingleAsync(saved => saved.Name == demo.Factory, cancellationToken);

            foreach (var name in demo.Names.SelectMany(name => Strengths.Select(strength => $"{name} {strength}")))
            {
                var gtin = GtinOf(++productNumber);
                if (await db.Products.IgnoreQueryFilters().AnyAsync(saved => saved.Gtin == gtin, cancellationToken))
                {
                    continue;
                }

                var product = new Product(Guid.CreateVersion7(), factory.Id, gtin, name, boxesPerCarton: 50);
                db.Products.Add(product);

                // 0 to 3 batches: one expires soon, one is cancelled, so every case is on the screens.
                for (var number = 1; number <= productNumber % 4; number++)
                {
                    var expiry = number == 3 ? today.AddDays(20) : today.AddMonths(12 * number + productNumber % 12);
                    var batch = product.AddBatch(
                        Guid.CreateVersion7(),
                        new BatchDetails($"D{productNumber:D3}-{number:D2}", expiry, 500 * number),
                        today);
                    if (number == 2 && productNumber % 8 == 2)
                    {
                        batch.Cancel();
                    }

                    db.Batches.Add(batch);
                }
            }
        }

        return await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Starts a few batches, so there are boxes with serials. A started batch stays as it is.</summary>
    private static async Task<int> StartProductionAsync(
        PharmaTraceDbContext db, DateOnly today, CancellationToken cancellationToken)
    {
        string[] gtins = [GtinOf(1), GtinOf(9), GtinOf(25)];
        var batches = await db.Batches.IgnoreQueryFilters()
            .Where(batch => gtins.Contains(batch.Product!.Gtin) && batch.BatchNumber.EndsWith("-01"))
            .ToListAsync(cancellationToken);

        var added = 0;
        foreach (var batch in batches.Where(batch => batch.CanChange && !batch.IsExpired(today)))
        {
            batch.StartProduction(today);
            await db.SaveChangesAsync(cancellationToken);
            await db.InsertBoxesAsync(
                batch.ProductId, batch.Id, SerialNumber.CreateMany(batch.PlannedQuantity), cancellationToken);
            added += batch.PlannedQuantity;
        }

        return added;
    }

    internal const string GtinStart = "09506020";

    private static string GtinOf(int productNumber) => WithCheckDigit($"{GtinStart}{productNumber:D5}");

    private static string WithCheckDigit(string digits) => digits + Gs1.CheckDigit(digits);

    private sealed record DemoCompany(
        string Name, CompanyType Type, string EmailDomain, string[] Locations, string? Gs1Prefix = null);

    private sealed record DemoProducts(string Factory, string[] Names);
}

public sealed record DemoDataResult(int AddedRows, IReadOnlyList<string> Users);
