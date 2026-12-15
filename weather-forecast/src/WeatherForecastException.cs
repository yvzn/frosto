namespace weather;

/// <summary>The forecast is not available. The message never contains the request URL: it may hold an API key.</summary>
public class WeatherForecastException(string message, Exception? innerException = null)
	: Exception(message, innerException);
