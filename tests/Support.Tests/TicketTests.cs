using Support.Api.Domain;
using Xunit;

namespace Support.Tests;

public class TicketTests
{
    [Fact]
    public void NewTicketStartsOpen()
    {
        var ticket = new Ticket("Refund", "Return request");
        Assert.Equal(TicketStatus.Open, ticket.Status);
        Assert.Equal("Refund", ticket.Subject);
    }

    [Fact]
    public void BlankSubjectIsRejected() =>
        Assert.Throws<ArgumentException>(() => new Ticket(" ", "Details"));

    [Fact]
    public void MessageIsAddedToTicket()
    {
        var ticket = new Ticket("Refund", "Return request");
        var message = ticket.AddMessage("Customer", "Item is unopened");
        Assert.Same(message, Assert.Single(ticket.Messages));
    }

    [Fact]
    public void StatusCanChange()
    {
        var ticket = new Ticket("Refund", "Return request");
        ticket.ChangeStatus(TicketStatus.InProgress);
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Throws<ArgumentException>(() => ticket.ChangeStatus((TicketStatus)999));
    }

    [Fact]
    public void TicketFollowsLifecycleAndCanBeReopened()
    {
        var ticket = new Ticket("Delivery", "Late shipment", "C-100", "Customer");
        Assert.Equal("C-100", ticket.CustomerReference);
        Assert.Throws<ArgumentException>(() => ticket.ChangeStatus(TicketStatus.Resolved));
        ticket.ChangeStatus(TicketStatus.InProgress);
        ticket.ChangeStatus(TicketStatus.Resolved);
        ticket.ChangeStatus(TicketStatus.Open);
        Assert.Equal(TicketStatus.Open, ticket.Status);
    }

    [Fact]
    public void AssignmentCanBeSetAndCleared()
    {
        var ticket = new Ticket("Delivery", "Late shipment");
        ticket.Assign("Agent A");
        Assert.Equal("Agent A", ticket.AssignedTo);
        ticket.Assign(null);
        Assert.Null(ticket.AssignedTo);
    }

    [Fact]
    public void CustomerCanBeLinkedToAnExistingTicket()
    {
        var ticket = new Ticket("Delivery", "Late shipment");
        ticket.SetCustomer(" C-100 ", " Customer ");
        Assert.Equal("C-100", ticket.CustomerReference);
        Assert.Equal("Customer", ticket.CustomerName);
        Assert.Throws<ArgumentException>(() => ticket.SetCustomer(" ", "Customer"));
    }
}
