namespace admin.Models;

public class Unsubscribe : ModelBase
{
	public string user { get; set; } = "";
	public string email { get; set; } = "";
	public string locid { get; set; } = "";
	public string all { get; set; } = "";
	/// <summary>The user asked to leave every city, not only the one of the link.</summary>
	public bool AllCities => all == "1";
	public string reason { get; set; } = "";
	public string origin { get; set; } = "";
	public string lang { get; set; } = "";

	public string Id
	{
		get => GetId();
		set => SetId(value);
	}
}
