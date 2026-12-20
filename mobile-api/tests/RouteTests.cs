using System.Reflection;
using Microsoft.Azure.Functions.Worker;

namespace mobile_api.Tests;

public class RouteTests
{
	/// <summary>Installed apps depend on these routes: a change here is a breaking change (spec 4.7).</summary>
	[Fact]
	public void RoutesAreStable()
	{
		var routes =
			from type in typeof(Auth).Assembly.GetTypes()
			from method in type.GetMethods()
			where method.GetCustomAttribute<FunctionAttribute>() is not null
			from parameter in method.GetParameters()
			let trigger = parameter.GetCustomAttribute<HttpTriggerAttribute>()
			where trigger is not null
			from verb in trigger.Methods!
			select $"{verb} {trigger.Route}";

		Assert.Equal(
		[
			"delete v1/me",
			"delete v1/me/device",
			"get healthz",
			"get v1/healthz",
			"get v1/me/locations",
			"get v1/me/locations/{id}/forecast",
			"post v1/auth/code",
			"post v1/auth/verify",
			"post v1/me/signup",
			"put v1/me/device",
		], routes.Order(StringComparer.Ordinal));
	}
}
