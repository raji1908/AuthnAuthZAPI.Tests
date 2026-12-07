using PracticeApi.Models;
using PracticeApi.Services;

namespace PracticeApi.Tests;

[TestFixture]
public class OrderValidatorTests
{
    private readonly OrderValidator _validator = new();

    [Test]
    public void Validate_WhenOrderIsValid_ReturnsNoErrors()
    {
        var order = new Order(1, "john.doe@example.com", 100.00m);
        var errors = _validator.Validate(order);
        Assert.That(errors, Is.Empty);
    }

    [Test]
    public void Validate_WhenOrderHasNegativeTotal_ReturnsError()
    {
        var order = new Order(2, "john.doe@example.com", -100.00m);
        var errors = _validator.Validate(order);
        Assert.That(errors, Has.Count.EqualTo(1));
        Assert.That(errors[0], Is.EqualTo("Total must be greater than zero."));
    }

    [Test]
    public void Validate_WhenOrderHasInvalidEmail_ReturnsError()
    {
        var order = new Order(3, "invalid-email", 100.00m);
        var errors = _validator.Validate(order);
        Assert.That(errors, Has.Count.EqualTo(1));
        Assert.That(errors[0], Is.EqualTo("CustomerEmail must be a valid email."));
    }

}