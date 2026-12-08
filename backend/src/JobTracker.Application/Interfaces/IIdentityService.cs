using JobTracker.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace JobTracker.Application.Interfaces;

/// <summary>Wraps ASP.NET Core Identity operations so Application handlers stay framework-thin.</summary>
public interface IIdentityService
{
    Task<ApplicationUser?> FindByEmailAsync(string email, CancellationToken ct = default);
    Task<ApplicationUser?> FindByIdAsync(Guid id, CancellationToken ct = default);
    Task<bool> CheckPasswordAsync(ApplicationUser user, string password);
    Task<IdentityResult> CreateAsync(ApplicationUser user, string password);
    Task<IdentityResult> ChangePasswordAsync(ApplicationUser user, string currentPassword, string newPassword);
    Task<IdentityResult> UpdateAsync(ApplicationUser user);
    Task<bool> IsLockedOutAsync(ApplicationUser user);
    Task<IdentityResult> AccessFailedAsync(ApplicationUser user);
    Task<IList<string>> GetRolesAsync(ApplicationUser user);
}
