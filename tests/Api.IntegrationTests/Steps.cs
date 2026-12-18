using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using PharmaTrace.Domain.Common;

namespace PharmaTrace.Api.IntegrationTests;

/// <summary>Small steps that many API tests need. They use the real API, as a person would.</summary>
internal static class Steps
{
    public const string NewPassword = "Test_Only_Password_2";
    private static int _lastNumber;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static int NextNumber() => Interlocked.Increment(ref _lastNumber);

    public static async Task<HttpClient> SignInAdminAsync(this ApiFixture api)
    {
        var client = api.CreateHttpsClient();
        using var login = await LoginAsync(client, ApiFixture.AdminEmail, ApiFixture.AdminPassword);
        UseToken(client, await login.Content.ReadFromJsonAsync<JsonElement>(Token));
        return client;
    }

    public static async Task<HttpClient> SignInNewUserAsync(this ApiFixture api, HttpClient admin, Guid company) =>
        (await api.SignInOperatorAsync(admin, company)).Client;

    public static async Task<(HttpClient Client, string Email)> SignInOperatorAsync(
        this ApiFixture api, HttpClient admin, Guid company)
    {
        var (_, email, password) = await CreateUserAsync(admin, company);
        var client = api.CreateHttpsClient();
        using var login = await LoginAsync(client, email, password);
        UseToken(client, await login.Content.ReadFromJsonAsync<JsonElement>(Token));
        using var changed = await ChangePasswordAsync(client, password, NewPassword);
        UseToken(client, await changed.Content.ReadFromJsonAsync<JsonElement>(Token));
        return (client, email);
    }

    public static void UseToken(HttpClient client, JsonElement session) =>
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());

    public static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/v1/auth/login", new { email, password }, Token);

    public static Task<HttpResponseMessage> ChangePasswordAsync(HttpClient client, string current, string next) =>
        client.PostAsJsonAsync(
            "/api/v1/auth/change-password", new { currentPassword = current, newPassword = next }, Token);

    public static async Task<Guid> CreateCompanyAsync(HttpClient admin, string type, string? name = null) =>
        (await CreateAsync(admin, "/api/v1/companies", new { name = name ?? NewName(), type })).GetProperty("id").GetGuid();

    public static async Task<Guid> CreateLocationAsync(HttpClient admin, Guid companyId) =>
        (await CreateAsync(admin, "/api/v1/locations", new { companyId, gln = NewGln(), name = "Warehouse" }))
        .GetProperty("id").GetGuid();

    public static async Task<(Guid Id, string Email, string Password)> CreateUserAsync(HttpClient admin, Guid companyId)
    {
        var user = await CreateAsync(admin, "/api/v1/users", new { companyId, email = NewEmail() });
        return (user.GetProperty("userId").GetGuid(), user.GetProperty("email").GetString()!,
            user.GetProperty("temporaryPassword").GetString()!);
    }

    public static string NextYear { get; } = DateTime.UtcNow.AddYears(1).ToString("yyyy-MM-dd", null);

    public static async Task<HttpClient> SignInFactoryAsync(this ApiFixture api, HttpClient admin) =>
        await api.SignInNewUserAsync(admin, await CreateCompanyAsync(admin, "Factory"));

    public static async Task<Guid> CreateProductAsync(HttpClient factory, string? gtin = null, string name = "Demorin") =>
        (await CreateAsync(factory, "/api/v1/products", new { gtin = gtin ?? NewGtin(), name, boxesPerCarton = 50 }))
        .GetProperty("id").GetGuid();

    public static async Task<Guid> CreateBatchAsync(
        HttpClient factory, Guid productId, string number = "B-1", string? expiryDate = null, int quantity = 1_000) =>
        (await CreateAsync(factory, "/api/v1/batches", NewBatch(productId, number, expiryDate, quantity)))
        .GetProperty("id").GetGuid();

    public static object NewBatch(
        Guid productId, string batchNumber = "B-1", string? expiryDate = null, int plannedQuantity = 1_000) =>
        new { productId, batchNumber, expiryDate = expiryDate ?? NextYear, plannedQuantity };

    public static async Task<JsonElement> CreateAsync(HttpClient client, string url, object body)
    {
        using var response = await client.PostAsJsonAsync(url, body, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Token);
    }

    public static async Task SetActiveAsync(HttpClient admin, string url, bool isActive) =>
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(admin.PutAsJsonAsync(url, new { isActive }, Token)));

    public static async Task<HttpStatusCode> StatusAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;
        return response.StatusCode;
    }

    public static async Task<IReadOnlyList<Guid>> IdsAsync(HttpClient client, string url)
    {
        var page = await client.GetFromJsonAsync<JsonElement>(url, Token);
        return [.. page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid())];
    }

    public static string NewName() => $"Company {NextNumber()}";

    public static string NewEmail() => $"user{NextNumber()}@company.test";

    public static string NewGln() => WithCheckDigit($"950600{NextNumber():D6}");

    public static string NewGs1Prefix() => $"95{NextNumber():D8}";

    public static string NewGtin() => WithCheckDigit($"09506000{NextNumber():D5}");

    private static string WithCheckDigit(string digits) => digits + Gs1.CheckDigit(digits);
}
