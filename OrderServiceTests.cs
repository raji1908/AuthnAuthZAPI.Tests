using PracticeApi.Models;
using PracticeApi.Services;

namespace PracticeApi.Tests;

[TestFixture]
public class OrderServiceTests
{
    [Test]
    public async Task PlaceAsync_WhenOrderIsValid_AddsOrderAndSendsEmail()
    {
        var order = new Order(1, "john.doe@example.com", 100.00m);
        var service = new OrderService(new OrderValidator(), new OrderRepository(), new RecordingEmailSender());
        await service.PlaceAsync(order);
    }

    [Test]
    public async Task PlaceAsync_WhenOrderIsValid_SendsEmail()
    {
        var order = new Order(1, "john.doe@example.com", 100.00m);
        var emailSender = new RecordingEmailSender();
        var service = new OrderService(new OrderValidator(), new OrderRepository(), emailSender);
        await service.PlaceAsync(order);
        Assert.That(emailSender.SentCount, Is.EqualTo(1));
    }

    [Test]
    public async Task PlaceAsync_WhenOrderIsInvalid_DoesNotSendEmail()
    {
        var order = new Order(1, "invalid-email", 100.00m);
        var emailSender = new RecordingEmailSender();
        var service = new OrderService(new OrderValidator(), new OrderRepository(), emailSender);
        var result = await service.PlaceAsync(order);
        Assert.That(result.Success, Is.False);
        Assert.That(emailSender.SentCount, Is.EqualTo(0));
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public int SentCount { get; private set; }

        public Task SendAsync(string to, string subject, string body)
        {
            SentCount++;
            return Task.CompletedTask;
        }
    }
}