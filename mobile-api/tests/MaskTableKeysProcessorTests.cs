using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.ApplicationInsights.Extensibility;
using mobile_api.Services;

namespace mobile_api.Tests;

public class MaskTableKeysProcessorTests
{
	[Fact]
	public void HidesTheKeysOfTableRequestsAndPassesThemOn()
	{
		var next = new Recorder();
		var dependency = new DependencyTelemetry
		{
			Type = "Azure table",
			Name = "GET account/appuser",
			Data = "https://account.table.core.windows.net/appuser(PartitionKey='user%40example.com',RowKey='appuser')?$format=REDACTED",
		};

		new MaskTableKeysProcessor(next).Process(dependency);

		var sent = Assert.IsType<DependencyTelemetry>(Assert.Single(next.Items));
		Assert.Equal("https://account.table.core.windows.net/appuser(REDACTED)?$format=REDACTED", sent.Data);
		Assert.Equal("GET account/appuser", sent.Name);
	}

	[Fact]
	public void PassesOtherTelemetryOn()
	{
		var next = new Recorder();
		var trace = new TraceTelemetry("message");

		new MaskTableKeysProcessor(next).Process(trace);

		Assert.Same(trace, Assert.Single(next.Items));
	}

	private sealed class Recorder : ITelemetryProcessor
	{
		public List<ITelemetry> Items { get; } = [];
		public void Process(ITelemetry item) => Items.Add(item);
	}
}
