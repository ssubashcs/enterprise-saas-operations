using EnterpriseSaaSOperations.Domain.Entities;

namespace EnterpriseSaaSOperations.Application.Teams
{
    public sealed record TeamManagementResult(bool Succeeded,
                                              Team? Team,
                                              TeamManagementFailure? Failure);
}
