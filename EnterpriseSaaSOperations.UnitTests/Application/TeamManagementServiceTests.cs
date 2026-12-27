using Moq;

using EnterpriseSaaSOperations.Application.Abstractions;
using EnterpriseSaaSOperations.Application.Common;
using EnterpriseSaaSOperations.Application.Identity;
using EnterpriseSaaSOperations.Application.Teams;
using EnterpriseSaaSOperations.Domain.Entities;
using EnterpriseSaaSOperations.Domain.Enums;

namespace EnterpriseSaaSOperations.UnitTests.Application
{
    public class TeamManagementServiceTests
    {
        private readonly Mock<ITeamRepository> _teamRepositoryMock = new();
        private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();

        private readonly TeamManagementService _sut;

        public TeamManagementServiceTests()
        {
            _sut = new TeamManagementService(_teamRepositoryMock.Object, _unitOfWorkMock.Object);
        }

        [Fact]
        public async Task CreateAsync_ShouldThrow_WhenCurrentUserIsNull()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(() => _sut.CreateAsync(null!, "Engineering",
                                                                                   TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task CreateAsync_ShouldFail_WhenCallerIsMember()
        {
            CurrentUserAccessContext currentUser = CreateUserContext(UserRole.Member);

            TeamManagementResult result = await _sut.CreateAsync(currentUser, "Engineering", TestContext.Current.CancellationToken);

            Assert.Equal(new TeamManagementResult(Succeeded: false, Team: null,
                         Failure: TeamManagementFailure.CallerNotAdministratorOrOwner), result);

            _teamRepositoryMock.Verify(repository => repository.Add(It.IsAny<Team>()), Times.Never);

            _unitOfWorkMock.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Theory]
        [InlineData(UserRole.Administrator)]
        [InlineData(UserRole.Owner)]
        public async Task CreateAsync_ShouldSucceed_WhenCallerIsAdministratorOrOwner(
            UserRole role)
        {
            CurrentUserAccessContext currentUser = CreateUserContext(role);

            _unitOfWorkMock.Setup(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()))
                           .Returns(Task.CompletedTask);

            TeamManagementResult result = await _sut.CreateAsync(currentUser, " Engineering ", TestContext.Current.CancellationToken);

            Assert.True(result.Succeeded);
            Assert.Null(result.Failure);

            Team team = Assert.IsType<Team>(result.Team);

            Assert.Equal(currentUser.OrganizationId, team.OrganizationId);
            Assert.Equal("Engineering", team.Name);

            _teamRepositoryMock.Verify(repository => repository.Add(It.Is<Team>(addedTeam => ReferenceEquals(addedTeam, team))),
                                          Times.Once);

            _unitOfWorkMock.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task RenameAsync_ShouldThrow_WhenCurrentUserIsNull()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(() => _sut.RenameAsync(null!, teamId: 1, newName: "Engineering", 
                                                                                   TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task RenameAsync_ShouldFail_WhenCallerIsMember()
        {
            CurrentUserAccessContext currentUser = CreateUserContext(UserRole.Member);

            TeamManagementResult result = await _sut.RenameAsync(currentUser, teamId: 1, newName: "Engineering",
                                                                 TestContext.Current.CancellationToken);

            Assert.Equal(new TeamManagementResult(Succeeded: false, Team: null,
                                                  Failure: TeamManagementFailure.CallerNotAdministratorOrOwner), result);

            _teamRepositoryMock.Verify(repository => repository.GetByIdForUpdateAsync(It.IsAny<int>(), It.IsAny<int>(),
                                                                                      It.IsAny<CancellationToken>()),
                                          Times.Never);

            _unitOfWorkMock.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task RenameAsync_ShouldFail_WhenTeamDoesNotExist()
        {
            CurrentUserAccessContext currentUser = CreateUserContext();

            _teamRepositoryMock.Setup(repository => repository.GetByIdForUpdateAsync(5, currentUser.OrganizationId,
                                                                                     It.IsAny<CancellationToken>()))
                               .ReturnsAsync((Team?)null);

            TeamManagementResult result = await _sut.RenameAsync(currentUser, teamId: 5, newName: "Engineering",
                                                                 TestContext.Current.CancellationToken);

            Assert.Equal(new TeamManagementResult(Succeeded: false, Team: null, 
                                                  Failure: TeamManagementFailure.TeamNotFound), result);

            _teamRepositoryMock.Verify(repository => repository.GetByIdForUpdateAsync(5, currentUser.OrganizationId,
                                                                                      It.IsAny<CancellationToken>()), Times.Once);

            _unitOfWorkMock.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Theory]
        [InlineData(UserRole.Administrator)]
        [InlineData(UserRole.Owner)]
        public async Task RenameAsync_ShouldSucceed_WhenCallerIsAdministratorOrOwner(UserRole role)
        {
            CurrentUserAccessContext currentUser = CreateUserContext(role);
            Team team = new(currentUser.OrganizationId, "Operations");

            _teamRepositoryMock.Setup(repository => repository.GetByIdForUpdateAsync(teamId: 5, currentUser.OrganizationId,
                                                                                     It.IsAny<CancellationToken>()))
                               .ReturnsAsync(team);

            _unitOfWorkMock.Setup(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()))
                           .Returns(Task.CompletedTask);

            TeamManagementResult result = await _sut.RenameAsync(currentUser, teamId: 5, newName: " Engineering ",
                                                                 TestContext.Current.CancellationToken);

            Assert.True(result.Succeeded);
            Assert.Null(result.Failure);

            Team returnedTeam = Assert.IsType<Team>(result.Team);

            Assert.Same(team, returnedTeam);
            Assert.Equal("Engineering", returnedTeam.Name);

            _teamRepositoryMock.Verify(
                repository => repository.GetByIdForUpdateAsync(5, currentUser.OrganizationId, 
                                                               It.IsAny<CancellationToken>()), Times.Once);

            _unitOfWorkMock.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GetByIdAsync_ShouldThrow_WhenCurrentUserIsNull()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(
                            () => _sut.GetByIdAsync(null!, teamId: 5, TestContext.Current.CancellationToken));
        }

        [Theory]
        [InlineData(UserRole.Member)]
        [InlineData(UserRole.Administrator)]
        [InlineData(UserRole.Owner)]
        public async Task GetByIdAsync_ShouldReturnTeam_WhenTeamExists(UserRole role)
        {
            CurrentUserAccessContext currentUser = CreateUserContext(role);
            Team team = new(currentUser.OrganizationId, "Engineering");

            _teamRepositoryMock.Setup(repository => repository.GetByIdAsync(5, currentUser.OrganizationId,
                                                                            It.IsAny<CancellationToken>()))
                               .ReturnsAsync(team);

            Team? result = await _sut.GetByIdAsync(currentUser, teamId: 5, TestContext.Current.CancellationToken);

            Assert.Same(team, result);

            _teamRepositoryMock.Verify(repository => repository.GetByIdAsync(5, currentUser.OrganizationId,
                                                                             It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GetByIdAsync_ShouldReturnNull_WhenTeamDoesNotExist()
        {
            CurrentUserAccessContext currentUser = CreateUserContext();

            _teamRepositoryMock.Setup(repository => repository.GetByIdAsync(5, currentUser.OrganizationId, 
                                                                            It.IsAny<CancellationToken>()))
                               .ReturnsAsync((Team?)null);

            Team? result = await _sut.GetByIdAsync(currentUser, teamId: 5, TestContext.Current.CancellationToken);

            Assert.Null(result);

            _teamRepositoryMock.Verify(repository => repository.GetByIdAsync(5, currentUser.OrganizationId,
                                                                             It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GetPageAsync_ShouldThrow_WhenCurrentUserIsNull()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(() => _sut.GetPageAsync(null!, page: 1, pageSize: 20,
                                                                                    TestContext.Current.CancellationToken));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        public async Task GetPageAsync_ShouldThrow_WhenPageIsNotPositive(int page)
        {
            CurrentUserAccessContext currentUser = CreateUserContext();

            var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                                            () => _sut.GetPageAsync(currentUser, page, pageSize: 20,
                                                                    TestContext.Current.CancellationToken));

            Assert.Equal(nameof(page), exception.ParamName);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        [InlineData(101)]
        [InlineData(int.MaxValue)]
        public async Task GetPageAsync_ShouldThrow_WhenPageSizeIsOutOfRange(int pageSize)
        {
            CurrentUserAccessContext currentUser = CreateUserContext();

            var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                                            () => _sut.GetPageAsync(currentUser, page: 1, pageSize,
                                                                    TestContext.Current.CancellationToken));

            Assert.Equal(nameof(pageSize), exception.ParamName);
        }

        [Theory]
        [InlineData(UserRole.Member)]
        [InlineData(UserRole.Administrator)]
        [InlineData(UserRole.Owner)]
        public async Task GetPageAsync_ShouldReturnPagedResult_WhenRequestIsValid(UserRole role)
        {
            CurrentUserAccessContext currentUser = CreateUserContext(role);

            Team[] expectedTeams =
            [
                new(currentUser.OrganizationId, "Engineering"),
                new(currentUser.OrganizationId, "Operations"),
                new(currentUser.OrganizationId, "Finance")
            ];

            _teamRepositoryMock.Setup(repository => repository.CountByOrganizationAsync(currentUser.OrganizationId,
                                                                                        It.IsAny<CancellationToken>()))
                               .ReturnsAsync(8);

            _teamRepositoryMock.Setup(repository => repository.GetPageAsync(currentUser.OrganizationId,
                                                                            skip: 3, take: 3, It.IsAny<CancellationToken>()))
                               .ReturnsAsync(expectedTeams);

            PagedResult<Team> result = await _sut.GetPageAsync(currentUser, page: 2, pageSize: 3,
                                                               TestContext.Current.CancellationToken);

            Assert.Equal(expectedTeams, result.Items);
            Assert.Equal(2, result.Page);
            Assert.Equal(3, result.PageSize);
            Assert.Equal(8, result.TotalCount);

            _teamRepositoryMock.Verify(repository => repository.CountByOrganizationAsync(currentUser.OrganizationId,
                                                                                         It.IsAny<CancellationToken>()),
                                          Times.Once);

            _teamRepositoryMock.Verify(repository => repository.GetPageAsync(currentUser.OrganizationId, 3, 3,
                                                                             It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GetPageAsync_ShouldThrow_WhenSkipCalculationOverflows()
        {
            CurrentUserAccessContext currentUser = CreateUserContext();

            await Assert.ThrowsAsync<OverflowException>(() => _sut.GetPageAsync(currentUser, page: int.MaxValue,
                                                                                pageSize: 100, TestContext.Current.CancellationToken));

            _teamRepositoryMock.Verify(repository => repository.CountByOrganizationAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()),
                                          Times.Never);

            _teamRepositoryMock.Verify(repository => repository.GetPageAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(),
                                                                             It.IsAny<CancellationToken>()), Times.Never);
        }

        private static CurrentUserAccessContext CreateUserContext(UserRole role = UserRole.Owner)
        {
            return new(UserId: 1, OrganizationId: 10, Name: "Ben", Email: "ben@example.com", Role: role);
        }
    }
}
