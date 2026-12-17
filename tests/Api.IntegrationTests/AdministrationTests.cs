using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Api.IntegrationTests;

[Collection(SharedApi.Name)]
public sealed class AdministrationTests(ApiFixture api)
{
    private const string NewPassword = "Test_Only_Password_2";
    private static int _lastNumber;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Company_A_gets_nothing_from_company_B()
    {
        using var admin = await SignInAdminAsync();
        var companyA = await CreateCompanyAsync(admin, "Factory");
        var companyB = await CreateCompanyAsync(admin, "Pharmacy");
        var locationA = await CreateLocationAsync(admin, companyA);
        await CreateLocationAsync(admin, companyB);
        using var userA = await SignInNewUserAsync(admin, companyA);

        // Lists contain only company A.
        Assert.Equal([companyA], await IdsAsync(userA, "/api/v1/companies"));
        Assert.Equal([locationA], await IdsAsync(userA, "/api/v1/locations"));

        // Asking for company B by its id does not help.
        Assert.Empty(await IdsAsync(userA, $"/api/v1/locations?companyId={companyB}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(userA.GetAsync($"/api/v1/companies/{companyB}", Token)));

        // The Admin sees both.
        Assert.Single(await IdsAsync(admin, $"/api/v1/locations?companyId={companyB}"));
    }

    [Fact]
    public async Task Only_the_admin_can_manage_companies_and_users()
    {
        using var admin = await SignInAdminAsync();
        var company = await CreateCompanyAsync(admin, "Distributor");
        using var user = await SignInNewUserAsync(admin, company);

        Task<HttpResponseMessage>[] requests =
        [
            user.GetAsync("/api/v1/users", Token),
            user.PostAsJsonAsync("/api/v1/companies", new { name = "Mine", type = "Factory" }, Token),
            user.PostAsJsonAsync("/api/v1/locations", new { companyId = company, gln = NewGln(), name = "Mine" }, Token),
            user.PostAsJsonAsync("/api/v1/users", new { companyId = company, email = "x@company.test" }, Token),
            user.PutAsJsonAsync($"/api/v1/companies/{company}/active", new { isActive = false }, Token),
        ];

        foreach (var request in requests)
        {
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(request));
        }
    }

    [Fact]
    public void Every_table_with_a_company_has_the_company_filter()
    {
        using var scope = api.Services.CreateScope();
        var model = scope.ServiceProvider.GetRequiredService<PharmaTraceDbContext>().Model;

        var unprotected = model.GetEntityTypes()
            .Where(entity => entity.FindProperty("CompanyId") is not null)
            .Where(entity => entity.GetDeclaredQueryFilters().Count == 0)
            .Select(entity => entity.Name);

        Assert.Empty(unprotected);
    }

    [Fact]
    public async Task A_temporary_password_only_allows_a_password_change()
    {
        using var admin = await SignInAdminAsync();
        var company = await CreateCompanyAsync(admin, "Factory");
        var (_, email, temporaryPassword) = await CreateUserAsync(admin, company);

        using var user = api.CreateHttpsClient();
        using var login = await LoginAsync(user, email, temporaryPassword);
        var session = await login.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.True(session.GetProperty("user").GetProperty("mustChangePassword").GetBoolean());
        UseToken(user, session);

        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(user.GetAsync("/api/v1/companies", Token)));
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(ChangePasswordAsync(user, temporaryPassword, "short")));
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(ChangePasswordAsync(user, "wrong", NewPassword)));

        using var changed = await ChangePasswordAsync(user, temporaryPassword, NewPassword);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        UseToken(user, await changed.Content.ReadFromJsonAsync<JsonElement>(Token));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(user.GetAsync("/api/v1/companies", Token)));

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(LoginAsync(user, email, temporaryPassword)));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(LoginAsync(user, email, NewPassword)));
    }

    [Fact]
    public async Task A_deactivated_user_cannot_sign_in_or_continue()
    {
        using var admin = await SignInAdminAsync();
        var company = await CreateCompanyAsync(admin, "Factory");
        var (id, email, password) = await CreateUserAsync(admin, company);
        using var user = api.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(LoginAsync(user, email, password)));

        await SetActiveAsync(admin, $"/api/v1/users/{id}/active", false);
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(user.PostAsync("/api/v1/auth/refresh", null, Token)));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(LoginAsync(user, email, password)));

        await SetActiveAsync(admin, $"/api/v1/users/{id}/active", true);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(LoginAsync(user, email, password)));
    }

    [Fact]
    public async Task Nobody_from_a_deactivated_company_can_sign_in()
    {
        using var admin = await SignInAdminAsync();
        var company = await CreateCompanyAsync(admin, "Pharmacy");
        var (_, email, password) = await CreateUserAsync(admin, company);
        using var user = api.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(LoginAsync(user, email, password)));

        await SetActiveAsync(admin, $"/api/v1/companies/{company}/active", false);

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(user.PostAsync("/api/v1/auth/refresh", null, Token)));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(LoginAsync(user, email, password)));
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(
            admin.PostAsJsonAsync("/api/v1/users", new { companyId = company, email = NewEmail() }, Token)));
    }

    [Fact]
    public async Task A_password_reset_ends_the_old_password_and_login()
    {
        using var admin = await SignInAdminAsync();
        var company = await CreateCompanyAsync(admin, "Factory");
        var (id, email, oldPassword) = await CreateUserAsync(admin, company);
        using var user = api.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(LoginAsync(user, email, oldPassword)));

        using var reset = await admin.PostAsync($"/api/v1/users/{id}/reset-password", null, Token);
        var password = (await reset.Content.ReadFromJsonAsync<JsonElement>(Token))
            .GetProperty("temporaryPassword").GetString()!;

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(user.PostAsync("/api/v1/auth/refresh", null, Token)));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(LoginAsync(user, email, oldPassword)));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(LoginAsync(user, email, password)));
    }

    [Fact]
    public async Task The_admin_cannot_deactivate_the_own_account()
    {
        using var admin = await SignInAdminAsync();
        var users = await admin.GetFromJsonAsync<JsonElement>("/api/v1/users?pageSize=100", Token);
        var adminId = users.GetProperty("items").EnumerateArray()
            .Single(user => user.GetProperty("email").GetString() == ApiFixture.AdminEmail).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(
            admin.PutAsJsonAsync($"/api/v1/users/{adminId}/active", new { isActive = false }, Token)));
    }

    [Fact]
    public async Task A_name_a_gln_and_an_email_can_be_used_only_once()
    {
        using var admin = await SignInAdminAsync();
        var company = await CreateCompanyAsync(admin, "Factory");
        object newCompany = new { name = NewName(), type = "Factory" };
        object newLocation = new { companyId = company, gln = NewGln(), name = "Warehouse" };
        object newUser = new { companyId = company, email = NewEmail() };

        foreach (var (url, body) in new[]
        {
            ("/api/v1/companies", newCompany), ("/api/v1/locations", newLocation), ("/api/v1/users", newUser),
        })
        {
            // Both at the same time: the database, not a C# check, decides who is first.
            var statuses = await Task.WhenAll(
                StatusAsync(admin.PostAsJsonAsync(url, body, Token)),
                StatusAsync(admin.PostAsJsonAsync(url, body, Token)));

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], statuses.Order());
        }
    }

    [Fact]
    public async Task Wrong_input_is_refused()
    {
        using var admin = await SignInAdminAsync();
        var company = await CreateCompanyAsync(admin, "Factory");

        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(admin.PostAsJsonAsync(
            "/api/v1/locations", new { companyId = company, gln = "9506000134353", name = "Warehouse" }, Token)));
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(admin.PostAsJsonAsync(
            "/api/v1/companies", new { name = NewName(), type = 99 }, Token)));
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(
            admin.GetAsync("/api/v1/companies?pageSize=101", Token)));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(admin.PostAsJsonAsync(
            "/api/v1/users", new { companyId = Guid.NewGuid(), email = NewEmail() }, Token)));
    }

    [Fact]
    public async Task Pages_contain_every_company_once()
    {
        using var admin = await SignInAdminAsync();
        var word = $"Paging{Interlocked.Increment(ref _lastNumber)}x";
        var created = new List<Guid>();
        for (var number = 1; number <= 5; number++)
        {
            created.Add(await CreateCompanyAsync(admin, "Factory", $"{word} {number}"));
        }

        var found = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            found.AddRange(await IdsAsync(admin, $"/api/v1/companies?search={word}&pageSize=2&page={page}"));
        }

        Assert.Equal(created, found);
    }

    [Fact]
    public async Task Each_change_saves_one_audit_row_and_a_refused_change_saves_none()
    {
        using var admin = await SignInAdminAsync();
        var name = NewName();
        var company = await CreateCompanyAsync(admin, "Factory", name);
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaTraceDbContext>();
        var before = await db.AuditLogs.CountAsync(Token);

        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(
            admin.PostAsJsonAsync("/api/v1/companies", new { name, type = "Factory" }, Token)));
        Assert.Equal(before, await db.AuditLogs.CountAsync(Token));

        await SetActiveAsync(admin, $"/api/v1/companies/{company}/active", false);
        var actions = await db.AuditLogs.Where(entry => entry.TargetId == company)
            .OrderBy(entry => entry.HappenedAt).Select(entry => entry.Action).ToListAsync(Token);
        Assert.Equal(["CompanyCreated", "CompanyDeactivated"], actions);
    }

    private async Task<HttpClient> SignInAdminAsync()
    {
        var client = api.CreateHttpsClient();
        using var login = await LoginAsync(client, ApiFixture.AdminEmail, ApiFixture.AdminPassword);
        UseToken(client, await login.Content.ReadFromJsonAsync<JsonElement>(Token));
        return client;
    }

    private async Task<HttpClient> SignInNewUserAsync(HttpClient admin, Guid company)
    {
        var (_, email, password) = await CreateUserAsync(admin, company);
        var client = api.CreateHttpsClient();
        using var login = await LoginAsync(client, email, password);
        UseToken(client, await login.Content.ReadFromJsonAsync<JsonElement>(Token));
        using var changed = await ChangePasswordAsync(client, password, NewPassword);
        UseToken(client, await changed.Content.ReadFromJsonAsync<JsonElement>(Token));
        return client;
    }

    private static void UseToken(HttpClient client, JsonElement session) =>
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/v1/auth/login", new { email, password }, Token);

    private static Task<HttpResponseMessage> ChangePasswordAsync(HttpClient client, string current, string next) =>
        client.PostAsJsonAsync(
            "/api/v1/auth/change-password", new { currentPassword = current, newPassword = next }, Token);

    private static async Task<Guid> CreateCompanyAsync(HttpClient admin, string type, string? name = null) =>
        (await CreateAsync(admin, "/api/v1/companies", new { name = name ?? NewName(), type })).GetProperty("id").GetGuid();

    private static async Task<Guid> CreateLocationAsync(HttpClient admin, Guid companyId) =>
        (await CreateAsync(admin, "/api/v1/locations", new { companyId, gln = NewGln(), name = "Warehouse" }))
        .GetProperty("id").GetGuid();

    private static async Task<(Guid Id, string Email, string Password)> CreateUserAsync(HttpClient admin, Guid companyId)
    {
        var user = await CreateAsync(admin, "/api/v1/users", new { companyId, email = NewEmail() });
        return (user.GetProperty("userId").GetGuid(), user.GetProperty("email").GetString()!,
            user.GetProperty("temporaryPassword").GetString()!);
    }

    private static async Task<JsonElement> CreateAsync(HttpClient client, string url, object body)
    {
        using var response = await client.PostAsJsonAsync(url, body, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Token);
    }

    private static async Task SetActiveAsync(HttpClient admin, string url, bool isActive) =>
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(admin.PutAsJsonAsync(url, new { isActive }, Token)));

    private static async Task<HttpStatusCode> StatusAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;
        return response.StatusCode;
    }

    private static async Task<IReadOnlyList<Guid>> IdsAsync(HttpClient client, string url)
    {
        var page = await client.GetFromJsonAsync<JsonElement>(url, Token);
        return [.. page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid())];
    }

    private static string NewName() => $"Company {Interlocked.Increment(ref _lastNumber)}";

    private static string NewEmail() => $"user{Interlocked.Increment(ref _lastNumber)}@company.test";

    private static string NewGln()
    {
        var digits = $"950600{Interlocked.Increment(ref _lastNumber):D6}";
        var sum = digits.Select((digit, index) => (digit - '0') * (index % 2 == 0 ? 1 : 3)).Sum();
        return digits + (10 - sum % 10) % 10;
    }
}
