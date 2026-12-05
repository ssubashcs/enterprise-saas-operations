using EnterpriseSaaSOperations.Application.Abstractions;
using EnterpriseSaaSOperations.Application.Auditing;
using EnterpriseSaaSOperations.Application.Identity;
using EnterpriseSaaSOperations.Application.Users;
using EnterpriseSaaSOperations.Domain.Entities;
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
            _sut = new UserRoleManagementService(_domainUserRepository.Object, _unitOfWork.Object, _auditLogRepository.Object);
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

        [Fact]
        public async Task ChangeRoleAsync_ShouldFail_WhenCallerIsNotOwner()
        {
            CurrentUserAccessContext currentUser = new(UserId: 1, OrganizationId: 1, Name: "Ben",
                                                       Email: "ben@example.com", Role: UserRole.Administrator);

            UserRoleChangeResult result = await _sut.ChangeRoleAsync(currentUser, targetUserId: 2, newRole: UserRole.Member,
                                                                     cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new UserRoleChangeResult(Succeeded: false, UserId: null, Role: null,
                                                  Failure: UserRoleChangeFailure.CallerNotOwner), result);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(It.IsAny<int>(),
                                                                                        It.IsAny<int>(),
                                                                                        It.IsAny<CancellationToken>()),
                                                                                            Times.Never);

            _auditLogRepository.Verify(repository => repository.Add(It.IsAny<AuditEntry>()), Times.Never);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(100)]
        [InlineData(999)]
        public async Task ChangeRoleAsync_ShouldFail_WhenRoleIsUndefined(int invalidRole)
        {
            CurrentUserAccessContext currentUser = new(UserId: 1, OrganizationId: 1, Name: "Ben",
                                                       Email: "ben@example.com", Role: UserRole.Owner);

            UserRoleChangeResult result = await _sut.ChangeRoleAsync(currentUser, targetUserId: 2,
                                                                     newRole: (UserRole)invalidRole, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new UserRoleChangeResult(Succeeded: false, UserId: null, Role: null,
                                                  Failure: UserRoleChangeFailure.InvalidRole), result);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(It.IsAny<int>(),
                                                                                        It.IsAny<int>(),
                                                                                        It.IsAny<CancellationToken>()),
                                                                                            Times.Never);

            _auditLogRepository.Verify(repository => repository.Add(It.IsAny<AuditEntry>()), Times.Never);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task ChangeRoleAsync_ShouldFail_WhenAssigningOwnerRole()
        {
            CurrentUserAccessContext currentUser = new(UserId: 1, OrganizationId: 1, Name: "Ben",
                                                       Email: "ben@example.com", Role: UserRole.Owner);

            UserRoleChangeResult result = await _sut.ChangeRoleAsync(currentUser, targetUserId: 2,newRole: UserRole.Owner,
                                                                     cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new UserRoleChangeResult(Succeeded: false, UserId: null, Role: null,
                                                  Failure: UserRoleChangeFailure.OwnerRoleCannotBeAssigned), result);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(It.IsAny<int>(),
                                                                                        It.IsAny<int>(),
                                                                                        It.IsAny<CancellationToken>()),
                                                                                            Times.Never);

            _auditLogRepository.Verify(repository => repository.Add(It.IsAny<AuditEntry>()), Times.Never);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task ChangeRoleAsync_ShouldFail_WhenTargetUserDoesNotExist()
        {
            CurrentUserAccessContext currentUser = new(UserId: 1, OrganizationId: 10, Name: "Ben",
                                                       Email: "ben@example.com", Role: UserRole.Owner);


            _domainUserRepository.Setup(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()))
                                                                .ReturnsAsync((User?)null);

            UserRoleChangeResult result = await _sut.ChangeRoleAsync(currentUser, targetUserId: 2, newRole: UserRole.Administrator,
                                                                     cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new UserRoleChangeResult(Succeeded: false, UserId: null, Role: null,
                                                  Failure: UserRoleChangeFailure.UserNotFound), result);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()),
                                                                                           Times.Once);

            _auditLogRepository.Verify(repository => repository.Add(It.IsAny<AuditEntry>()), Times.Never);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}
