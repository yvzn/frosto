using admin.Services;
using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.ApplicationInsights.Extensibility;
using Moq;

namespace admin.Tests.Services;

public class RedactTelemetryProcessorTests
{
	private static T Process<T>(T item) where T : ITelemetry
	{
		var next = new Mock<ITelemetryProcessor>();
		new RedactTelemetryProcessor(next.Object).Process(item);
		next.Verify(processor => processor.Process(item), Times.Once);
		return item;
	}

	[Fact]
	public void Request_loses_its_query_string()
	{
		var request = Process(new RequestTelemetry { Url = new Uri("https://admin.example/FindByEmail?Email=test%40example.com") });

		Assert.Equal("https://admin.example/FindByEmail", request.Url.ToString());
	}

	[Fact]
	public void Dependency_hides_table_keys_and_addresses()
	{
		var dependency = Process(new DependencyTelemetry
		{
			Name = "GET /device(PartitionKey='test@example.com',RowKey='1')",
			Data = "https://account.example/user()?$filter=email%20eq%20'test%40example.com'",
		});

		Assert.DoesNotContain("example.com", dependency.Name);
		Assert.DoesNotContain("test", dependency.Data);
	}

	[Fact]
	public void Trace_hides_addresses_in_message_and_properties()
	{
		var trace = new TraceTelemetry("Sent to test@example.com");
		trace.Properties["Recipient"] = "test@example.com";

		Process(trace);

		Assert.DoesNotContain("test@example.com", trace.Message);
		Assert.DoesNotContain("test@example.com", trace.Properties["Recipient"]);
	}

	[Fact]
	public void Exception_hides_addresses()
	{
		var exception = Process(new ExceptionTelemetry(new InvalidOperationException("No mailbox for test@example.com")));

		Assert.All(exception.ExceptionDetailsInfoList, details => Assert.DoesNotContain("test@example.com", details.Message));
	}
}
