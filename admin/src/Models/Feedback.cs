namespace admin.Models;

public class Feedback : ModelBase
{
	public string Sentiment { get; set; } = "";
	public string Text { get; set; } = "";
	public string Email { get; set; } = "";
	public bool Consent { get; set; }
	public string Language { get; set; } = "";
	public string Source { get; set; } = "";
	public string LocationPartitionKey { get; set; } = "";
	public string LocationRowKey { get; set; } = "";
	public int? Duration { get; set; }
	public DateTimeOffset? SubmittedAt { get; set; }
	public bool Triaged { get; set; }
	public ReplyState Reply { get; set; }
	public IdeaState Idea { get; set; }
	public bool Archived { get; set; }

	public bool NeedsTriage => !Archived && !Triaged;
	public bool NeedsReply => !Archived && Reply == ReplyState.NeedsReply;
	public bool NeedsAttention => NeedsTriage || NeedsReply;
	public bool HasPendingWork => Reply == ReplyState.NeedsReply || Idea == IdeaState.Saved;
	public bool CanContact => Consent && !string.IsNullOrWhiteSpace(Email);

	public bool IsInView(string view) => view switch
	{
		"triage" => NeedsTriage,
		"reply" => NeedsReply,
		"ideas" => !Archived && Idea == IdeaState.Saved,
		"archived" => Archived,
		"all" => true,
		_ => throw new ArgumentOutOfRangeException(nameof(view)),
	};

	public void Apply(string action, bool needsReply = false, bool saveIdea = false)
	{
		if (Archived && action != "restore")
			throw new InvalidOperationException("Restore this feedback before changing it.");

		if (!CanContact && (action == "needReply" || (action == "triage" && needsReply)))
			throw new InvalidOperationException("The sender did not agree to be contacted about this feedback.");

		switch (action)
		{
			case "triage" when NeedsTriage && (needsReply || saveIdea):
				Triaged = true;
				if (needsReply) Reply = ReplyState.NeedsReply;
				if (saveIdea) Idea = IdeaState.Saved;
				break;
			case "needReply" when Triaged && Reply != ReplyState.NeedsReply:
				Reply = ReplyState.NeedsReply;
				break;
			case "replied" when Reply == ReplyState.NeedsReply:
				Reply = ReplyState.Replied;
				break;
			case "cancelReply" when Reply == ReplyState.NeedsReply:
				Reply = ReplyState.None;
				break;
			case "saveIdea" when Triaged && Idea != IdeaState.Saved:
				Idea = IdeaState.Saved;
				break;
			case "ideaDone" when Idea == IdeaState.Saved:
				Idea = IdeaState.Done;
				break;
			case "wontFix" when Idea == IdeaState.Saved:
				Idea = IdeaState.WontFix;
				break;
			case "cancelIdea" when Idea == IdeaState.Saved:
				Idea = IdeaState.None;
				break;
			case "archive" when !HasPendingWork:
				Triaged = true;
				Archived = true;
				break;
			case "restore" when Archived:
				Archived = false;
				break;
			default:
				throw new InvalidOperationException("This action is not available for the current feedback status.");
		}
	}

	public string Id
	{
		get => GetId();
		set => SetId(value);
	}

}

public enum ReplyState { None, NeedsReply, Replied }
public enum IdeaState { None, Saved, Done, WontFix }
