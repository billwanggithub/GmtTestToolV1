using FluentAssertions;
using Xunit;

namespace GmtTestTool.Tests
{
    public class InfrastructureSmokeTest
    {
        [Fact(DisplayName = "Infrastructure: Smoke Test (Always Pass)")]
        public void TrueShouldBeTrue()
        {
            true.Should().BeTrue("The testing infrastructure must be working correctly");
        }
    }
}
