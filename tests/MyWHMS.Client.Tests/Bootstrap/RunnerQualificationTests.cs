using System;
using MyWHMS.WinForms.Bootstrap;
using Xunit;

namespace MyWHMS.Client.Tests.Bootstrap;

[Trait("Suite", "RunnerQualification")]
public sealed class RunnerQualificationTests
{
    [Fact]
    public void ParserFixture_PropagatesTheControlledExpectedValueMismatch()
    {
        var options = StartupOptions.Parse(new[] { "--probe-output", "runner-qualification.txt" });
        // This purposeful runner-only expected-value mismatch proves that an executed assertion
        // failure reaches the wrapper's nonzero result. It is excluded from the Unit product suite.
        var expected = Environment.GetEnvironmentVariable("MYWHMS_RUNNER_NEGATIVE_CONTROL") == "1"
            ? "deliberately-wrong-runner-expected-value.txt"
            : "runner-qualification.txt";

        Assert.Equal(expected, options.ProbeOutputPath);
    }
}
