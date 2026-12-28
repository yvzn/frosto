using Frosto.Entities;
using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.ApplicationInsights.Extensibility;

namespace mobile_api.Services;

/// <summary>
/// Dependency tracking records the full address of each table request. Hides the entity keys, which can be personal data,
/// before the telemetry is sent.
/// </summary>
internal sealed class MaskTableKeysProcessor(ITelemetryProcessor next) : ITelemetryProcessor
{
	public void Process(ITelemetry item)
	{
		if (item is DependencyTelemetry dependency)
		{
			dependency.Name = TableUrl.MaskKeys(dependency.Name);
			dependency.Data = TableUrl.MaskKeys(dependency.Data);
		}

		next.Process(item);
	}
}
