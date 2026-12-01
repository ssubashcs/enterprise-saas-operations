using EnterpriseSaaSOperations.Application.Abstractions;
using EnterpriseSaaSOperations.Application.Identity;
using EnterpriseSaaSOperations.Application.Users;
using EnterpriseSaaSOperations.Domain.Enums;

using Moq;

namespace EnterpriseSaaSOperations.UnitTests.Application
{
    public class UserRoleManagementServiceTests
    {
        private readonly Mock<IDomainUserRepository> _domainUserRepository = new();
        private readonly Mock<IUnitOfWork> _unitOfWork = new();
        private readonly Mock<IAuditLogRepository> _auditLogRepository = new();

        private readonly UserRoleManagementService _sut;

        public UserRoleManagementServiceTests()
        {
            _sut = new UserRoleManagementService(_domainUserRepository.Object, _unitOfWork.Object,
                                                 _auditLogRepository.Object);
        }

        [Fact]
        public async Task ChangeRoleAsync_ShouldThrow_WhenCurrentUserIsNull()
        {
            var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => _sut.ChangeRoleAsync(
                                                                                    currentUser: null!,
                                                                                    targetUserId: 10,
                                                                                    newRole: UserRole.Member,
                                                                                    cancellationToken: TestContext.Current.CancellationToken));

            Assert.Equal("currentUser", exception.ParamName);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        public async Task ChangeRoleAsync_ShouldThrow_WhenTargetUserIdIsNotPositive(int targetUserId)
        {
            CurrentUserAccessContext currentUser = new(UserId: 1, OrganizationId: 1, Name: "Ben",
                                                       Email: "ben@example.com", Role: UserRole.Owner);

            var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _sut.ChangeRoleAsync(
                                                                                          currentUser,
                                                                                          targetUserId,
                                                                                          UserRole.Member,
                                                                                          cancellationToken: TestContext.Current.CancellationToken));

            Assert.Equal("targetUserId", exception.ParamName);
        }
    }
}
