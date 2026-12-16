namespace mobile_api;

/// <summary>
/// Versions of the API (spec 4.7). A breaking change gets a new version of the functions it touches only, next to the
/// old ones: installed apps keep calling the version they were built for.
/// </summary>
internal static class ApiRoutes
{
	public const string V1 = "v1/";
}
