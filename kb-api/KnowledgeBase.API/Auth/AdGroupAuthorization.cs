using Microsoft.AspNetCore.Authorization;
using System.Security.Principal;

namespace KnowledgeBase.API.Auth;

// -------------------------------------------------------------------------
// Policy name constant — use this everywhere instead of magic strings
// -------------------------------------------------------------------------
public static class AuthPolicy
{
    public const string KnowledgeBaseUser = "KnowledgeBaseUser";
}

// -------------------------------------------------------------------------
// Requirement: user must be a member of the configured AD group
// -------------------------------------------------------------------------
public class AdGroupRequirement(string groupName) : IAuthorizationRequirement
{
    public string GroupName { get; } = groupName;
}

// -------------------------------------------------------------------------
// Handler: checks Windows identity group membership
// -------------------------------------------------------------------------
public class AdGroupAuthorizationHandler
    : AuthorizationHandler<AdGroupRequirement>
{
    private readonly ILogger<AdGroupAuthorizationHandler> _logger;

    public AdGroupAuthorizationHandler(ILogger<AdGroupAuthorizationHandler> logger)
    {
        _logger = logger;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AdGroupRequirement requirement)
    {
        var user = context.User;

        if (user.Identity is not WindowsIdentity windowsIdentity)
        {
            _logger.LogWarning("Auth failed: identity is not a WindowsIdentity.");
            context.Fail();
            return Task.CompletedTask;
        }

        if (!windowsIdentity.IsAuthenticated)
        {
            _logger.LogWarning("Auth failed: user is not authenticated.");
            context.Fail();
            return Task.CompletedTask;
        }

        // Check if user belongs to the required AD group.
        // WindowsPrincipal.IsInRole handles both DOMAIN\Group and just Group name.
        var principal = new WindowsPrincipal(windowsIdentity);
        if (principal.IsInRole(requirement.GroupName))
        {
            _logger.LogDebug("Auth success: {User} is in group {Group}",
                windowsIdentity.Name, requirement.GroupName);
            context.Succeed(requirement);
        }
        else
        {
            _logger.LogWarning("Auth failed: {User} is not in group {Group}",
                windowsIdentity.Name, requirement.GroupName);
            context.Fail();
        }

        return Task.CompletedTask;
    }
}
