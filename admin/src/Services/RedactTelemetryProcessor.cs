using Frosto.EmailAddresses;
using Frosto.Entities;
using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.ApplicationInsights.Extensibility;

namespace admin.Services;

/// <summary>
/// Removes email addresses from telemetry before it is sent: page addresses carry them in the query string, table requests
/// in keys and filters, and logged text can quote them.
/// </summary>
internal sealed class RedactTelemetryProcessor(ITelemetryProcessor next) : ITelemetryProcessor
{
	public void Process(ITelemetry item)
	{
		switch (item)
		{
			case RequestTelemetry { Url: { } url } request:
				request.Url = WithoutQuery(url);
				break;
			case DependencyTelemetry dependency:
				dependency.Name = Redact(dependency.Name);
				dependency.Data = Redact(dependency.Data);
				break;
			case TraceTelemetry trace:
				trace.Message = Redact(trace.Message);
				break;
			case ExceptionTelemetry exception:
				exception.Message = EmailAddress.Redact(exception.Message);
				foreach (var details in exception.ExceptionDetailsInfoList)
				{
					details.Message = EmailAddress.Redact(details.Message);
				}
				break;
		}

		if (item is ISupportProperties { Properties: var properties })
		{
			foreach (var key in properties.Keys.ToArray())
			{
				properties[key] = Redact(properties[key]);
			}
		}

		next.Process(item);
	}

	private static Uri WithoutQuery(Uri url)
		=> url.IsAbsoluteUri ? new Uri(url.GetLeftPart(UriPartial.Path)) : new Uri(url.OriginalString.Split('?')[0], UriKind.Relative);

	// Table keys and filters first: the address rule alone would not hide the other keys
	private static string? Redact(string? text) => EmailAddress.Redact(TableUrl.MaskKeys(text));
}
