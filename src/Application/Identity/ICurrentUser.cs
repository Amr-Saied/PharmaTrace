namespace PharmaTrace.Application.Identity;

/// <summary>Who sends this request. With no login, Id and CompanyId are null and IsAdmin is false.</summary>
public interface ICurrentUser
{
    Guid? Id { get; }

    Guid? CompanyId { get; }

    bool IsAdmin { get; }
}
