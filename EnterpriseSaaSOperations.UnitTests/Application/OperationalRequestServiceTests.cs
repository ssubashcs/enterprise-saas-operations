using Microsoft.Extensions.Logging;
using Moq;

using EnterpriseSaaSOperations.Application.Abstractions;
using EnterpriseSaaSOperations.Application.Identity;
using EnterpriseSaaSOperations.Application.OperationalRequests;
using EnterpriseSaaSOperations.Domain.Entities;
using EnterpriseSaaSOperations.Domain.Enums;

namespace EnterpriseSaaSOperations.UnitTests.Application
{
    public class OperationalRequestServiceTests
    {
        private readonly Mock<IOperationalRequestRepository> _repositoryMock = new();
        private readonly Mock<ITeamRepository> _teamRepositoryMock = new();
        private readonly Mock<IDomainUserRepository> _domainUserRepositoryMock = new();
        private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
        private readonly Mock<IAuditLogRepository> _auditLogRepositoryMock = new();
        private readonly Mock<ILogger<OperationalRequestService>> _loggerMock = new();

        private readonly OperationalRequestService _sut;

        public OperationalRequestServiceTests()
        {
            _sut = new OperationalRequestService(_repositoryMock.Object, _teamRepositoryMock.Object,
                                                 _domainUserRepositoryMock.Object, _unitOfWorkMock.Object, 
                                                 _auditLogRepositoryMock.Object, _loggerMock.Object);
        }

        [Fact]
        public async Task CreateAsync_ShouldThrow_WhenCurrentUserIsNull()
        {
            await Assert.ThrowsAsync<ArgumentNullException>(
                            () => _sut.CreateAsync(currentUser: null!, title: "Printer issue",
                                                   description: "The printer is offline.", priority: RequestPriority.High,
                                                   TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task CreateAsync_ShouldCreateRequest_WhenInputIsValid()
        {
            CurrentUserAccessContext currentUser = CreateUserContext();
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;

            const string title = "Printer issue";
            const string description = "The printer is offline.";
            const RequestPriority priority = RequestPriority.High;

            _repositoryMock.Setup(repository => repository.AddAsync(It.IsAny<OperationalRequest>(), It.IsAny<CancellationToken>()))
                           .Returns(Task.CompletedTask);

            OperationalRequest request = await _sut.CreateAsync(currentUser, title, description, priority, cancellationToken);

            Assert.Equal(currentUser.OrganizationId, request.OrganizationId);
            Assert.Equal(currentUser.UserId, request.RequesterUserId);
            Assert.Equal(title, request.Title);
            Assert.Equal(description, request.Description);
            Assert.Equal(priority, request.Priority);

            _repositoryMock.Verify(repository => repository.AddAsync(It.Is<OperationalRequest>(
                                                               addedRequest => ReferenceEquals(addedRequest, request)),
                                                               cancellationToken), Times.Once);
        }

        [Fact]
        public async Task GetByIdAsync_ShouldReturnRequest_WhenRequestExists()
        {
            const int requestId = 5;
            const int organizationId = 10;

            OperationalRequest expectedRequest = new(organizationId, requesterUserId: 1, title: "Printer issue",
                                                     description: "The printer is offline.", RequestPriority.High);

            CancellationToken cancellationToken = TestContext.Current.CancellationToken;

            _repositoryMock.Setup(repository => repository.GetByIdAsync(requestId, organizationId, cancellationToken))
                           .ReturnsAsync(expectedRequest);

            OperationalRequest? result = await _sut.GetByIdAsync(requestId, organizationId, cancellationToken);

            Assert.Same(expectedRequest, result);

            _repositoryMock.Verify(repository => repository.GetByIdAsync(requestId, organizationId, cancellationToken),
                                   Times.Once);
        }

        [Fact]
        public async Task GetByIdAsync_ShouldReturnNull_WhenRequestDoesNotExist()
        {
            const int requestId = 5;
            const int organizationId = 10;

            CancellationToken cancellationToken = TestContext.Current.CancellationToken;

            _repositoryMock.Setup(repository => repository.GetByIdAsync(requestId, organizationId, cancellationToken))
                           .ReturnsAsync((OperationalRequest?)null);

            OperationalRequest? result = await _sut.GetByIdAsync(requestId, organizationId, cancellationToken);

            Assert.Null(result);

            _repositoryMock.Verify(repository => repository.GetByIdAsync(requestId, organizationId, cancellationToken),
                                   Times.Once);
        }

        private static CurrentUserAccessContext CreateUserContext(UserRole role = UserRole.Owner)
        {
            return new(UserId: 1, OrganizationId: 10, Name: "Ben", Email: "ben@example.com", Role: role);
        }
    }
}
