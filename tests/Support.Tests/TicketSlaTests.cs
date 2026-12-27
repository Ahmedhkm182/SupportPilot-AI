using Support.Api.Domain;
using Xunit;

namespace Support.Tests;

public class TicketSlaTests
{
    [Fact]
    public void NewTicketUsesNormalTargets()
    {
        var ticket = new Ticket("Delivery", "Late order");
        Assert.True(ticket.SlaTracked);
        Assert.Equal(ticket.CreatedAt.AddHours(4), ticket.ResponseDueAt);
        Assert.Equal(ticket.CreatedAt.AddHours(24), ticket.ResolutionDueAt);
    }

    [Theory]
    [InlineData(TicketPriority.Low, 8, 72)]
    [InlineData(TicketPriority.Normal, 4, 24)]
    [InlineData(TicketPriority.High, 1, 8)]
    public void PriorityChangesTargetsFromCreation(TicketPriority priority, int responseHours, int resolutionHours)
    {
        var ticket = new Ticket("Delivery", "Late order");
        ticket.SetPriority(priority);
        Assert.Equal(ticket.CreatedAt.AddHours(responseHours), ticket.ResponseDueAt);
        Assert.Equal(ticket.CreatedAt.AddHours(resolutionHours), ticket.ResolutionDueAt);
    }

    [Fact]
    public void UrgentAndInvalidPriority()
    {
        var ticket = new Ticket("Delivery", "Late order");
        ticket.SetPriority(TicketPriority.Urgent);
        Assert.Equal(ticket.CreatedAt.AddMinutes(15), ticket.ResponseDueAt);
        Assert.Throws<ArgumentException>(() => ticket.SetPriority((TicketPriority)999));
    }

    [Fact]
    public void OnlyFirstAgentMessageStopsResponseClock()
    {
        var ticket = new Ticket("Delivery", "Late order");
        ticket.AddMessage("Customer", "Hello", MessageSender.Customer);
        Assert.Null(ticket.FirstResponseAt);
        var reply = ticket.AddMessage("Agent", "Checking", MessageSender.Agent);
        ticket.AddMessage("Agent", "Update", MessageSender.Agent);
        Assert.Equal(reply.CreatedAt, ticket.FirstResponseAt);
    }

    [Fact]
    public void ResolutionTimestampIsClearedOnReopen()
    {
        var ticket = new Ticket("Delivery", "Late order");
        ticket.ChangeStatus(TicketStatus.InProgress);
        ticket.ChangeStatus(TicketStatus.Resolved);
        Assert.NotNull(ticket.ResolvedAt);
        ticket.ChangeStatus(TicketStatus.Open);
        Assert.Null(ticket.ResolvedAt);
    }
}
