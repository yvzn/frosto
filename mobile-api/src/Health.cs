using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace mobile_api;

public static class Health
{
	/// <summary>For monitoring: same route in all function apps, whatever the API version.</summary>
	[Function("Health")]
	public static IActionResult Run(
		[HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "healthz")]
		HttpRequest request)
		=> new OkObjectResult("Healthy");

	/// <summary>For the Android app: called early to start the function app before the first real call.</summary>
	[Function("HealthV1")]
	public static IActionResult RunV1(
		[HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = ApiRoutes.V1 + "healthz")]
		HttpRequest request)
		=> Run(request);
}
