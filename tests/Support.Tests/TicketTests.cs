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
}
