using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: TestCaseOrderer("OrderFlow.Integration.Tests.ShuffleOrderer", "OrderFlow.Integration.Tests")]

namespace OrderFlow.Integration.Tests;

/// <summary>
/// Runs the tests of a class in a random order when ORDERFLOW_SHUFFLE_SEED is set, and in the default order otherwise.
/// The same seed gives the same order, so a red run can be repeated.
/// </summary>
public sealed class ShuffleOrderer(IMessageSink sink) : ITestCaseOrderer
{
    public IEnumerable<TTestCase> OrderTestCases<TTestCase>(IEnumerable<TTestCase> testCases) where TTestCase : ITestCase
    {
        var list = testCases.OrderBy(t => t.UniqueID, StringComparer.Ordinal).ToList();
        if (!int.TryParse(Environment.GetEnvironmentVariable("ORDERFLOW_SHUFFLE_SEED"), out var seed))
            return list;
        var random = new Random(seed);
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        sink.OnMessage(new DiagnosticMessage($"Shuffle seed {seed}: {string.Join(", ", list.Select(t => t.TestMethod.Method.Name))}"));
        return list;
    }
}
