using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace mobile_api.Services;

internal static class Problem
{
	public const string ContentType = "application/problem+json";

	public static ProblemDetails Details(int status, string title) => new() { Status = status, Title = title };

	public static IActionResult Result(int status, string title)
		=> new ObjectResult(Details(status, title))
		{
			StatusCode = status,
			ContentTypes = { ContentType },
		};

	public static IActionResult BadRequest(string title = "Invalid request") => Result(StatusCodes.Status400BadRequest, title);

	public static IActionResult NotFound() => Result(StatusCodes.Status404NotFound, "Not found");

	/// <summary><c>409</c> on <c>/auth/verify</c>: the account deletion is waiting for the admin, sign-in is refused (spec 3.6).</summary>
	public static IActionResult DeletionPending() => Result(StatusCodes.Status409Conflict, "Account deletion pending");

	public static IActionResult TooManyRequests(HttpResponse response, TimeSpan retryAfter)
	{
		response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
		return Result(StatusCodes.Status429TooManyRequests, "Too many requests");
	}
}
