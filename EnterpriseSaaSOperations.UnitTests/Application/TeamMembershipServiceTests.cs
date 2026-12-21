using Moq;

using EnterpriseSaaSOperations.Application.Abstractions;
using EnterpriseSaaSOperations.Application.Identity;
using EnterpriseSaaSOperations.Application.Teams;
using EnterpriseSaaSOperations.Domain.Entities;
using EnterpriseSaaSOperations.Domain.Enums;

namespace EnterpriseSaaSOperations.UnitTests.Application
{
    public class TeamMembershipServiceTests
    {
        private readonly Mock<IDomainUserRepository> _domainUserRepository = new();
        private readonly Mock<ITeamRepository> _teamRepository = new();
        private readonly Mock<IUnitOfWork> _unitOfWork = new();

        private readonly TeamMembershipService _sut;

        public TeamMembershipServiceTests()
        {
            _sut = new TeamMembershipService(_domainUserRepository.Object, _teamRepository.Object, _unitOfWork.Object);
        }

        [Fact]
        public async Task AssignAsync_ShouldThrow_WhenCurrentUserIsNull()
        {
            var exception = await Assert.ThrowsAsync<ArgumentNullException>(
                                            () => _sut.AssignAsync(null!, userId: 2, teamId: 5, 
                                                                   cancellationToken: TestContext.Current.CancellationToken));

            Assert.Equal("currentUser", exception.ParamName);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        public async Task AssignAsync_ShouldThrow_WhenUserIdIsNotPositive(int userId)
        {
            CurrentUserAccessContext currentUser = CreateOwnerContext();

            var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                                            () => _sut.AssignAsync(currentUser, userId, teamId: 5,
                                                                   cancellationToken: TestContext.Current.CancellationToken));

            Assert.Equal("userId", exception.ParamName);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        public async Task AssignAsync_ShouldThrow_WhenTeamIdIsNotPositive(int teamId)
        {
            var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                                            () => _sut.AssignAsync(CreateOwnerContext(), userId: 2, teamId,
                                                                   cancellationToken: TestContext.Current.CancellationToken));

            Assert.Equal("teamId", exception.ParamName);
        }

        [Fact]
        public async Task AssignAsync_ShouldFail_WhenCallerIsNotAdministratorOrOwner()
        {
            TeamMembershipResult result = await _sut.AssignAsync(CreateOwnerContext(UserRole.Member),
                                                                 userId: 2, teamId: 5, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new TeamMembershipResult(Succeeded: false, UserId: null, TeamId: null, Failure: TeamMembershipFailure.CallerNotAdministratorOrOwner), 
                         result);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(It.IsAny<int>(),
                                                                                        It.IsAny<int>(), It.IsAny<CancellationToken>()),
                                            Times.Never);

            _teamRepository.Verify(repository => repository.GetByIdAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                                      Times.Never);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task AssignAsync_ShouldFail_WhenUserDoesNotExist()
        {
            _domainUserRepository.Setup(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()))
                                 .ReturnsAsync((User?)null);

            TeamMembershipResult result = await _sut.AssignAsync(CreateOwnerContext(), userId: 2, teamId: 5,
                                                                 cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new TeamMembershipResult(Succeeded: false, UserId: null, TeamId: null,
                                                  Failure: TeamMembershipFailure.UserNotFound), result);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()),
                                            Times.Once);    

            _teamRepository.Verify(repository => repository.GetByIdAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                                      Times.Never);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task AssignAsync_ShouldFail_WhenTeamDoesNotExist()
        {
            User targetUser = new(organizationId: 10, name: "John", email: "john@example.com");

            _domainUserRepository.Setup(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()))
                                 .ReturnsAsync(targetUser);

            _teamRepository.Setup(repository => repository.GetByIdAsync(5, 10, It.IsAny<CancellationToken>()))
                           .ReturnsAsync((Team?)null);

            TeamMembershipResult result = await _sut.AssignAsync(CreateOwnerContext(), userId: 2, teamId: 5,
                                                                 cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new TeamMembershipResult(Succeeded: false, UserId: null, TeamId: null,
                                                  Failure: TeamMembershipFailure.TeamNotFound), result);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()),
                                            Times.Once);

            _teamRepository.Verify(repository => repository.GetByIdAsync(5, 10, It.IsAny<CancellationToken>()), Times.Once);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Theory]
        [InlineData(UserRole.Administrator)]
        [InlineData(UserRole.Owner)]
        public async Task AssignAsync_ShouldSucceed_WhenUserAndTeamExist(UserRole callerRole)
        {
            CurrentUserAccessContext currentUser = CreateOwnerContext(callerRole);

            User targetUser = new(organizationId: 10, name: "John", email: "john@example.com");

            // Simulate an ID assigned by the database.
            typeof(User).GetProperty(nameof(User.Id))!.SetValue(targetUser, 2);

            Team team = new(organizationId: 10, name: "Operations");

            typeof(Team).GetProperty(nameof(Team.Id))!.SetValue(team, 5);

            _domainUserRepository.Setup(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()))
                                 .ReturnsAsync(targetUser);

            _teamRepository.Setup(repository => repository.GetByIdAsync(5, 10, It.IsAny<CancellationToken>()))
                           .ReturnsAsync(team);

            _unitOfWork.Setup(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()))
                       .Returns(Task.CompletedTask);

            TeamMembershipResult result = await _sut.AssignAsync(currentUser, userId: 2, teamId: 5,
                                                                 cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new TeamMembershipResult(Succeeded: true, UserId: 2, TeamId: 5, Failure: null), result);

            Assert.Equal(5, targetUser.TeamId);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()),
                                            Times.Once);

            _teamRepository.Verify(repository => repository.GetByIdAsync(5, 10, It.IsAny<CancellationToken>()), Times.Once);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task RemoveAsync_ShouldThrow_WhenCurrentUserIsNull()
        {
            var exception = await Assert.ThrowsAsync<ArgumentNullException>(
                                            () => _sut.RemoveAsync(null!, userId: 2, cancellationToken: TestContext.Current.CancellationToken));

            Assert.Equal("currentUser", exception.ParamName);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        public async Task RemoveAsync_ShouldThrow_WhenUserIdIsNotPositive(int userId)
        {
            var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                                            () => _sut.RemoveAsync(CreateOwnerContext(), userId,
                                                                   cancellationToken: TestContext.Current.CancellationToken));

            Assert.Equal("userId", exception.ParamName);
        }

        [Fact]
        public async Task RemoveAsync_ShouldFail_WhenCallerIsNotAdministratorOrOwner()
        {
            TeamMembershipResult result = await _sut.RemoveAsync(CreateOwnerContext(UserRole.Member),
                                                                 userId: 2, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new TeamMembershipResult(Succeeded: false, UserId: null, TeamId: null, Failure: TeamMembershipFailure.CallerNotAdministratorOrOwner), 
                                                  result);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(It.IsAny<int>(), It.IsAny<int>(), 
                                                                                        It.IsAny<CancellationToken>()),
                                            Times.Never);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task RemoveAsync_ShouldFail_WhenUserDoesNotExist()
        {
            _domainUserRepository.Setup(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()))
                                 .ReturnsAsync((User?)null);

            TeamMembershipResult result = await _sut.RemoveAsync(CreateOwnerContext(), userId: 2,
                                                                 cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new TeamMembershipResult(Succeeded: false, UserId: null, TeamId: null,
                                                  Failure: TeamMembershipFailure.UserNotFound), result);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()),
                                            Times.Once);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Theory]
        [InlineData(UserRole.Administrator)]
        [InlineData(UserRole.Owner)]
        public async Task RemoveAsync_ShouldSucceed_WhenUserExists(UserRole callerRole)
        {
            User targetUser = new(organizationId: 10, name: "John", email: "john@example.com");

            // Simulate an ID assigned by the database.
            typeof(User).GetProperty(nameof(User.Id))!.SetValue(targetUser, 2);

            targetUser.AssignToTeam(teamId: 5);

            _domainUserRepository.Setup(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()))
                                 .ReturnsAsync(targetUser);

            _unitOfWork.Setup(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()))
                       .Returns(Task.CompletedTask);

            TeamMembershipResult result = await _sut.RemoveAsync(CreateOwnerContext(callerRole), userId: 2,
                                                                 cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(new TeamMembershipResult(Succeeded: true, UserId: 2, TeamId: null, Failure: null),
                            result);

            Assert.Null(targetUser.TeamId);

            _domainUserRepository.Verify(repository => repository.GetByIdForUpdateAsync(2, 10, It.IsAny<CancellationToken>()),
                                            Times.Once);

            _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        private static CurrentUserAccessContext CreateOwnerContext(UserRole role = UserRole.Owner)
        {  
            return new(UserId: 1, OrganizationId: 10, Name: "Ben", Email: "ben@example.com", role);
        }
    }
}
