namespace SalesFlow.Application.Abstractions;
public sealed record IdentityInfo(string Id, string DisplayName, string? Email);
public interface IIdentityDirectory
{
    Task<IdentityInfo?> FindAsync(string id, CancellationToken ct = default);
    Task<IdentityInfo?> FindByEmailAsync(string email, CancellationToken ct = default);
    Task<bool> ExistsAsync(string identityUserId, CancellationToken cancellationToken = default);
}
