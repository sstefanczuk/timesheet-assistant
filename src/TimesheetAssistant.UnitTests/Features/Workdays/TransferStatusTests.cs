using Shouldly;
using TimesheetAssistant.Core.Features.Workdays;

namespace TimesheetAssistant.UnitTests.Features.Workdays;

public sealed class TransferStatusTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    public void IsSettled_RequiresBothTransfers(bool jira, bool myWork, bool expected)
    {
        // Arrange
        var status = new TransferStatus(jira, myWork);

        // Act
        var settled = status.IsSettled;

        // Assert
        settled.ShouldBe(expected);
    }
}
