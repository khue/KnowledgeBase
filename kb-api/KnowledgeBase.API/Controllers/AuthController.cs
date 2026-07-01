using KnowledgeBase.API.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Principal;

namespace KnowledgeBase.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthPolicy.KnowledgeBaseUser)]
public class AuthController : ControllerBase
{
    /// <summary>
    /// Returns the current authenticated user's info.
    /// React calls this on startup to confirm auth and get display name.
    /// </summary>
    [HttpGet("me")]
    public ActionResult<CurrentUserDto> GetMe()
    {
        var identity = HttpContext.User.Identity as WindowsIdentity;
        if (identity is null) return Unauthorized();

        // identity.Name is typically "DOMAIN\username"
        var fullName = identity.Name ?? "";
        var parts = fullName.Split('\\');
        var username = parts.Length > 1 ? parts[1] : fullName;
        var domain   = parts.Length > 1 ? parts[0] : "";

        return Ok(new CurrentUserDto(
            Username:    username,
            Domain:      domain,
            DisplayName: fullName,
            IsAuthenticated: identity.IsAuthenticated
        ));
    }
}

public record CurrentUserDto(
    string Username,
    string Domain,
    string DisplayName,
    bool IsAuthenticated
);
