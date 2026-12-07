using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using PracticeApi.Controllers;
using PracticeApi.Models;
using PracticeApi.Services;

namespace PracticeApi.Tests;

[TestFixture]
public class OrdersControllerTests
{
    // Hand-written fake: records what the controller passed in and returns a canned result.
    private sealed class FakeOrderService : IOrderService
    {
        private readonly PlaceOrderResult? _placeResult;
        private readonly GetOrderResult? _getResult;
        private readonly GetOrdersResult? _getOrdersResult;

        public FakeOrderService(PlaceOrderResult result) => _placeResult = result;
        public FakeOrderService(GetOrderResult result) => _getResult = result;
        public FakeOrderService(GetOrdersResult result) => _getOrdersResult = result;

        public List<Order> Received { get; } = [];

        public Task<PlaceOrderResult> PlaceAsync(Order order)
        {
            Received.Add(order);
            return Task.FromResult(_placeResult!);
        }

        public Task<GetOrderResult> Get(int orderId)
        {
            return Task.FromResult(_getResult!);
        }

        public Task<GetOrdersResult> GetOrders(int page, int? pageSize)
        {
            return Task.FromResult(_getOrdersResult!);
        }
    }

    // The controller returns anonymous types, so read their properties through JSON.
    private static JsonElement ToJson(object? value) =>
        JsonSerializer.SerializeToElement(value);

    private static readonly Order ValidOrder = new(1, "jane@example.com", 25m);

    [Test]
    public async Task Place_WhenServiceSucceeds_ReturnsOkWithMessageAndId()
    {
        var service = new FakeOrderService(new PlaceOrderResult(true, []));
        var controller = new OrdersController(service);

        var result = await controller.Place(ValidOrder);

        var ok = result as OkObjectResult;
        Assert.That(ok, Is.Not.Null);
        Assert.That(ok!.StatusCode, Is.EqualTo(200));
        var body = ToJson(ok.Value);
        Assert.That(body.GetProperty("message").GetString(), Is.EqualTo("Order placed"));
        Assert.That(body.GetProperty("Id").GetInt32(), Is.EqualTo(ValidOrder.Id));
    }

        [Test]
    public async Task Get_ReturnsNotFoundForMissingOrder_WithRealService()
    {
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), new RecordingEmailSender()));

        var result = await controller.Get(999);

        var notFound = result as NotFoundObjectResult;
        Assert.That(notFound, Is.Not.Null);
        var body = ToJson(notFound!.Value);
        Assert.That(body.GetProperty("error").GetString(), Is.EqualTo("Order 999 not found"));
    }

    [Test]
    public async Task Place_WhenServiceFails_ReturnsBadRequestWithErrors()
    {
        var errors = new[] { "Total must be greater than zero.", "CustomerEmail must be a valid email." };
        var service = new FakeOrderService(new PlaceOrderResult(false, errors));
        var controller = new OrdersController(service);

        var result = await controller.Place(new Order(2, "bad", 0m));

        var bad = result as BadRequestObjectResult;
        Assert.That(bad, Is.Not.Null);
        Assert.That(bad!.StatusCode, Is.EqualTo(400));
        var returned = ToJson(bad.Value).GetProperty("errors").EnumerateArray()
            .Select(e => e.GetString()).ToArray();
        Assert.That(returned, Is.EqualTo(errors));
    }

    [Test]
    public async Task Place_PassesTheSameOrderToTheService()
    {
        var service = new FakeOrderService(new PlaceOrderResult(true, []));
        var controller = new OrdersController(service);

        await controller.Place(ValidOrder);

        Assert.That(service.Received, Has.Count.EqualTo(1));
        Assert.That(service.Received[0], Is.SameAs(ValidOrder));
    }

    [Test]
    public async Task Place_WithRealServiceAndInvalidOrder_ReturnsBadRequest()
    {
        // Wider test: real OrderService + OrderValidator, with only the email sender faked.
        var emailSender = new RecordingEmailSender();
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), emailSender));

        var result = await controller.Place(new Order(3, "no-at-sign", -5m));

        Assert.That(result, Is.TypeOf<BadRequestObjectResult>());
        Assert.That(emailSender.SentCount, Is.EqualTo(0));
    }

    [Test]
    public async Task Place_WithRealServiceAndValidOrder_ReturnsOkAndSendsEmail()
    {
        var emailSender = new RecordingEmailSender();
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), emailSender));

        var result = await controller.Place(ValidOrder);

        Assert.That(result, Is.TypeOf<OkObjectResult>());
        Assert.That(emailSender.SentCount, Is.EqualTo(1));
    }

      [Test]
    public async Task Place_WithInvalidEmailAddressOrder()
    {
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), new RecordingEmailSender()));
        var result = await controller.Place(new Order(4, "invalid-email", 10m));
        Assert.That(result, Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public async Task Get_ReturnsOkWithOrder()
    {
        var controller = new OrdersController(new FakeOrderService(new GetOrderResult(true, [new Order(101, "john.doe@example.com", 100.00m)], [])));

        var result = await controller.Get(101);

        var ok = result as OkObjectResult;
        Assert.That(ok, Is.Not.Null);
        Assert.That(ok!.Value, Is.TypeOf<Order>());
        var order = (Order)ok.Value!;
        Assert.That(order.Id, Is.EqualTo(101));
        Assert.That(order.CustomerEmail, Is.EqualTo("john.doe@example.com"));
        Assert.That(order.Total, Is.EqualTo(100.00m));
    }

    [Test]
    public async Task Get_ReturnsNotFoundForMissingOrder()
    {
        var controller = new OrdersController(new FakeOrderService(new GetOrderResult(false, [], [])));

        var result = await controller.Get(999);

        var notFound = result as NotFoundObjectResult;
        Assert.That(notFound, Is.Not.Null);
        var body = ToJson(notFound!.Value);
        Assert.That(body.GetProperty("error").GetString(), Is.EqualTo("Order 999 not found"));
    }

    [Test]
    public async Task PlaceGet_WithRealServiceAndValidOrder_ReturnsOkAndSendsEmail()
    {
        var emailSender = new RecordingEmailSender();
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), emailSender));

        var placeResult = await controller.Place(ValidOrder);
        Assert.That(placeResult, Is.TypeOf<OkObjectResult>());
        Assert.That(emailSender.SentCount, Is.EqualTo(1));

        var getResult = await controller.Get(ValidOrder.Id);
        Assert.That(getResult, Is.TypeOf<OkObjectResult>());
        var ok = (OkObjectResult)getResult;
        Assert.That(ok.Value, Is.TypeOf<Order>());
        var order = (Order)ok.Value!;
        Assert.That(order.Id, Is.EqualTo(ValidOrder.Id));
        Assert.That(order.CustomerEmail, Is.EqualTo(ValidOrder.CustomerEmail));
        Assert.That(order.Total, Is.EqualTo(ValidOrder.Total));
    }

    [Test]
    public async Task Place_WithDuplicateId_ReturnsBadRequestAndDoesNotSendSecondEmail()
    {
        var emailSender = new RecordingEmailSender();
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), emailSender));

        var first = await controller.Place(ValidOrder);
        var second = await controller.Place(ValidOrder);

        Assert.That(first, Is.TypeOf<OkObjectResult>());
        var bad = second as BadRequestObjectResult;
        Assert.That(bad, Is.Not.Null);
        var errors = ToJson(bad!.Value).GetProperty("errors").EnumerateArray()
            .Select(e => e.GetString()).ToArray();
        Assert.That(errors, Is.EqualTo(new[] { $"Order {ValidOrder.Id} already exists." }));
        Assert.That(emailSender.SentCount, Is.EqualTo(1));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public async Task Get_WithNonPositiveId_ReturnsNotFound(int id)
    {
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), new RecordingEmailSender()));

        var result = await controller.Get(id);

        var notFound = result as NotFoundObjectResult;
        Assert.That(notFound, Is.Not.Null);
        var body = ToJson(notFound!.Value);
        Assert.That(body.GetProperty("error").GetString(), Is.EqualTo($"Order {id} not found"));
    }

    [Test]
    public async Task Place_WithInvalidEmailAddressOrder_ReturnsBadRequest()
    {
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), new RecordingEmailSender()));
        var result = await controller.Place(new Order(4, "invalid-email", 10m));
        Assert.That(result, Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public async Task GetOrders_WithValidParameters_ReturnsOk()
    {
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), new RecordingEmailSender()));
        var result = await controller.GetOrders(page: 1, pageSize: 10);
        Assert.That(result, Is.TypeOf<OkObjectResult>());
    }

    [Test]
    public async Task GetOrders_WithInvalidPage_ReturnsBadRequest()
    {
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), new RecordingEmailSender()));
        var result = await controller.GetOrders(page: 0, pageSize: 10);
        Assert.That(result, Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public async Task GetOrders_WithPageSizeExceedingLimit_ReturnsBadRequest()
    {
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), new RecordingEmailSender()));
        var result = await controller.GetOrders(page: 1, pageSize: 101);
        Assert.That(result, Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public async Task GetOrders_WithNegativePageSize_ReturnsBadRequest()
    {
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), new RecordingEmailSender()));
        var result = await controller.GetOrders(page: 1, pageSize: -5);
        Assert.That(result, Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public async Task GetOrders_WithValidPageAndNoPageSize_ReturnsOk()
    {
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), new RecordingEmailSender()));
        var result = await controller.GetOrders(page: 1);
        Assert.That(result, Is.TypeOf<OkObjectResult>());
    }

    [Test]
    public async Task GetOrders_ReturnsValidOrdersList_WithPageAndPageSize()
    {
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), new RecordingEmailSender()));
        var result = await controller.GetOrders(page: 1, pageSize: 10) as OkObjectResult;
        Assert.That(result, Is.Not.Null);
        var ordersResult = result!.Value as GetOrdersResult;
        Assert.That(ordersResult, Is.Not.Null);
        Assert.That(ordersResult!.orders?.Count, Is.GreaterThan(0));
        Assert.That(ordersResult.Page, Is.EqualTo(1));
        Assert.That(ordersResult.PageSize, Is.EqualTo(10));
        Assert.That(ordersResult.TotalCount, Is.GreaterThan(0));
    }

    [Test]
    public async Task GetOrders_PagesInIdOrder()
    {
        var controller = new OrdersController(new OrderService(new OrderValidator(), new OrderRepository(), new RecordingEmailSender()));
        foreach (var id in new[] { 50, 7, 300, 20, 1 })
            await controller.Place(new Order(id, "a@b.com", 10m));

        var page1 = ((await controller.GetOrders(page: 1, pageSize: 3) as OkObjectResult)!.Value as GetOrdersResult)!;
        var page2 = ((await controller.GetOrders(page: 2, pageSize: 3) as OkObjectResult)!.Value as GetOrdersResult)!;

        var page3 = ((await controller.GetOrders(page: 3, pageSize: 3) as OkObjectResult)!.Value as GetOrdersResult)!;

        var ids = page1.orders!.Concat(page2.orders!).Concat(page3.orders!).Select(o => o.Id).ToArray();
        Assert.That(ids, Is.Ordered);
        Assert.That(ids, Is.Unique);
        Assert.That(ids, Has.Length.EqualTo(7));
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
