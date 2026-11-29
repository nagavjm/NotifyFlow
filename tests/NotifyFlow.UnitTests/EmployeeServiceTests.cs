using NotifyFlow.Common.Exceptions;
using NotifyFlow.Employee.Application.DTOs;
using NotifyFlow.Employee.Application.Services;
using NotifyFlow.Employee.Application.Validators;
using NotifyFlow.Employee.Infrastructure.Persistence;
using NotifyFlow.Messaging.Contracts.Constants;
using NotifyFlow.Messaging.Contracts.Events;

namespace NotifyFlow.UnitTests;

public sealed class EmployeeServiceTests
{
    private sealed class CapturingPublisher : IEmployeeEventPublisher
    {
        public List<EmailRequestedEvent> Published { get; } = [];
        public Task PublishAsync(EmailRequestedEvent @event, CancellationToken cancellationToken = default)
        {
            Published.Add(@event);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task CreateAsync_ValidRequest_SavesEmployeeAndPublishesWelcomeEvent()
    {
        var repo = new InMemoryEmployeeRepository();
        var publisher = new CapturingPublisher();
        var service = new EmployeeServiceImpl(
            repo,
            publisher,
            new CreateEmployeeRequestValidator(),
            new UpdateEmployeeRequestValidator());

        var result = await service.CreateAsync(
            new CreateEmployeeRequest("Nagarajan", "user@gmail.com", "Engineering"),
            "corr-1001");

        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal("user@gmail.com", result.Email);
        Assert.Single(publisher.Published);
        Assert.Equal(TemplateCodes.EmployeeWelcome, publisher.Published[0].TemplateCode);
        Assert.Equal("EmployeeService", publisher.Published[0].SourceService);
        Assert.Equal("corr-1001", publisher.Published[0].CorrelationId);
    }

    [Fact]
    public async Task CreateAsync_InvalidEmail_ThrowsValidationException()
    {
        var repo = new InMemoryEmployeeRepository();
        var publisher = new CapturingPublisher();
        var service = new EmployeeServiceImpl(
            repo,
            publisher,
            new CreateEmployeeRequestValidator(),
            new UpdateEmployeeRequestValidator());

        await Assert.ThrowsAsync<AppValidationException>(() =>
            service.CreateAsync(new CreateEmployeeRequest("Nagarajan", "not-an-email", "Engineering"), "corr-1"));
    }
}
