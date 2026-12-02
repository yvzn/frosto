using System.ComponentModel.DataAnnotations;

namespace admin.Models;

public class RestrictedEmailDomain
{
	[Required]
	public string Domain { get; set; } = string.Empty;

	[Required]
	public string Reason { get; set; } = string.Empty;

	public DateTimeOffset StartedAt { get; set; }
	public DateTimeOffset ReviewAt { get; set; }
}
