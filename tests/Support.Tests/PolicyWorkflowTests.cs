using AI.Service;
using Xunit;

namespace Support.Tests;

public class PolicyWorkflowTests
{
    [Theory]
    [InlineData("Draft", "InReview", true)]
    [InlineData("InReview", "Draft", true)]
    [InlineData("InReview", "Published", true)]
    [InlineData("Draft", "Published", false)]
    [InlineData("Published", "Draft", false)]
    [InlineData("Superseded", "Published", false)]
    public void TransitionsFollowEditorialWorkflow(string from, string to, bool expected) =>
        Assert.Equal(expected, PolicyWorkflow.CanTransition(from, to));
}
