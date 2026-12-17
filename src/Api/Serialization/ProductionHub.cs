using Microsoft.AspNetCore.SignalR;
using PharmaTrace.Domain.Identity;
using PharmaTrace.Infrastructure.Identity;

namespace PharmaTrace.Api.Serialization;

/// <summary>
/// Tells open batch pages that a batch changed. It sends only the batch id. The page then reads the
/// numbers from the normal API, so the same access rules protect them.
/// </summary>
internal sealed class ProductionHub : Hub
{
    public const string BatchChanged = "batchChanged";
    public const string AdminGroup = "admins";

    public static string CompanyGroup(string companyId) => $"company:{companyId}";

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.IsInRole(nameof(Role.Admin)) is true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, AdminGroup, Context.ConnectionAborted);
        }
        else if (Context.User?.FindFirst(JwtSettings.CompanyClaim)?.Value is { } companyId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, CompanyGroup(companyId), Context.ConnectionAborted);
        }
    }
}
