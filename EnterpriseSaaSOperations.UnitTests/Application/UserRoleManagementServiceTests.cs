using System.Text.Json;

using Moq;

using EnterpriseSaaSOperations.Application.Abstractions;
using EnterpriseSaaSOperations.Application.Auditing;
using EnterpriseSaaSOperations.Application.Identity;
using EnterpriseSaaSOperations.Application.Users;
using EnterpriseSaaSOperations.Domain.Entities;
using EnterpriseSaaSOperations.Domain.Enums;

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
            CurrentUserAccessContext currentUser = CreateCurrentUserContext();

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
            CurrentUserAccessContext currentUser = CreateCurrentUserContext(UserRole.Administrator);

            UserRoleChangeResult result = await _sut.ChangeRoleAsync(currentUser, targetUserId: 2, newRole: UserRole.Member,
                                                                     cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new UserRoleChangeResult(Succeeded: false, UserId: null, Role: null,
                                                  Failure: UserRoleChangeFailure.CallerNotOwner), result);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(It.IsAny<int>(), It.IsAny<int>(),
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
            CurrentUserAccessContext currentUser = CreateCurrentUserContext();

            UserRoleChangeResult result = await _sut.ChangeRoleAsync(currentUser, targetUserId: 2,
                                                                     newRole: (UserRole)invalidRole, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new UserRoleChangeResult(Succeeded: false, UserId: null, Role: null,
                                                  Failure: UserRoleChangeFailure.InvalidRole), result);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(It.IsAny<int>(), It.IsAny<int>(),
                                                                                        It.IsAny<CancellationToken>()),
                                                                                            Times.Never);

            _auditLogRepository.Verify(repository => repository.Add(It.IsAny<AuditEntry>()), Times.Never);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task ChangeRoleAsync_ShouldFail_WhenAssigningOwnerRole()
        {
            CurrentUserAccessContext currentUser = CreateCurrentUserContext();

            UserRoleChangeResult result = await _sut.ChangeRoleAsync(currentUser, targetUserId: 2,newRole: UserRole.Owner,
                                                                     cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new UserRoleChangeResult(Succeeded: false, UserId: null, Role: null,
                                                  Failure: UserRoleChangeFailure.OwnerRoleCannotBeAssigned), result);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(It.IsAny<int>(), It.IsAny<int>(),
                                                                                        It.IsAny<CancellationToken>()),
                                                                                            Times.Never);

            _auditLogRepository.Verify(repository => repository.Add(It.IsAny<AuditEntry>()), Times.Never);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task ChangeRoleAsync_ShouldFail_WhenTargetUserDoesNotExist()
        {
            CurrentUserAccessContext currentUser = CreateCurrentUserContext();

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

        [Fact]
        public async Task ChangeRoleAsync_ShouldFail_WhenTargetUserIsOwner()
        {
            CurrentUserAccessContext currentUser = CreateCurrentUserContext();

            User targetUser = new(organizationId: 10, name: "John", email: "john@example.com", role: UserRole.Owner);

            _domainUserRepository.Setup(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()))
                                 .ReturnsAsync(targetUser);

            UserRoleChangeResult result = await _sut.ChangeRoleAsync(currentUser, targetUserId: 2, newRole: UserRole.Administrator,
                                                                     cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new UserRoleChangeResult(Succeeded: false, UserId: null, Role: null,
                                                  Failure: UserRoleChangeFailure.OwnerRoleCannotBeChanged), result);

            Assert.Equal(UserRole.Owner, targetUser.Role);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(2, 10,
                                            It.IsAny<CancellationToken>()), Times.Once);

            _auditLogRepository.Verify(repository => repository.Add(It.IsAny<AuditEntry>()), Times.Never);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task ChangeRoleAsync_ShouldSucceedAndCreateAuditEntry_WhenRoleChangeIsValid()
        {
            CurrentUserAccessContext currentUser = CreateCurrentUserContext();

            User targetUser = CreatePersistedUser();

            _domainUserRepository.Setup(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()))
                                 .ReturnsAsync(targetUser);

            AuditEntry? capturedAuditEntry = null;

            _auditLogRepository.Setup(repository => repository.Add(It.IsAny<AuditEntry>()))
                               .Callback<AuditEntry>(auditEntry => capturedAuditEntry = auditEntry);

            _unitOfWork.Setup(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()))
                       .Returns(Task.CompletedTask);

            DateTimeOffset beforeOperation = DateTimeOffset.UtcNow;

            UserRoleChangeResult result = await _sut.ChangeRoleAsync(currentUser, targetUserId: 2, newRole: UserRole.Administrator,
                                                                     cancellationToken: TestContext.Current.CancellationToken);

            DateTimeOffset afterOperation = DateTimeOffset.UtcNow;

            Assert.Equal(new UserRoleChangeResult(Succeeded: true, UserId: 2, Role: UserRole.Administrator,
                            Failure: null), result);

            Assert.Equal(UserRole.Administrator, targetUser.Role);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(2, 10,
                                            It.IsAny<CancellationToken>()), Times.Once);

            _auditLogRepository.Verify(repository => repository.Add(It.IsAny<AuditEntry>()), Times.Once);

            Assert.NotNull(capturedAuditEntry);

            Assert.Equal(10, capturedAuditEntry.OrganizationId);
            Assert.Equal(1, capturedAuditEntry.ActorUserId);
            Assert.Equal(AuditAction.UserRoleChanged, capturedAuditEntry.Action);
            Assert.Equal(AuditTargetType.User, capturedAuditEntry.TargetType);
            Assert.Equal(2, capturedAuditEntry.TargetId);

            Assert.InRange(capturedAuditEntry.OccurredAtUtc, beforeOperation, afterOperation);

            Assert.Equal(TimeSpan.Zero, capturedAuditEntry.OccurredAtUtc.Offset);

            string detailsJson = Assert.IsType<string>(capturedAuditEntry.DetailsJson);

            using JsonDocument details = JsonDocument.Parse(detailsJson);

            Assert.Equal("Member", details.RootElement.GetProperty("previousRole").GetString());
            Assert.Equal("Administrator", details.RootElement.GetProperty("newRole").GetString());

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task ChangeRoleAsync_ShouldSucceedWithoutAudit_WhenRoleIsUnchanged()
        {
            CurrentUserAccessContext currentUser = CreateCurrentUserContext();

            User targetUser = CreatePersistedUser();

            _domainUserRepository.Setup(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()))
                                 .ReturnsAsync(targetUser);

            _unitOfWork.Setup(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()))
                       .Returns(Task.CompletedTask);

            UserRoleChangeResult result = await _sut.ChangeRoleAsync(currentUser, targetUserId: 2, newRole: UserRole.Member,
                                                                     cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new UserRoleChangeResult(Succeeded: true, UserId: 2, Role: UserRole.Member, Failure: null), result);

            Assert.Equal(UserRole.Member, targetUser.Role);

            _auditLogRepository.Verify(repository => repository.Add(It.IsAny<AuditEntry>()), Times.Never);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        private static CurrentUserAccessContext CreateCurrentUserContext(UserRole role = UserRole.Owner)
        {
            return new(UserId: 1, OrganizationId: 10, Name: "Ben", Email: "ben@example.com", role);
        }

        private static User CreatePersistedUser()
        {
            User user = new(organizationId: 10, name: "John", email: "john@example.com", role: UserRole.Member);

            // Simulate an ID assigned by the database.
            typeof(User).GetProperty(nameof(User.Id))!.SetValue(user, 2);

            return user;
        }
    }
}
