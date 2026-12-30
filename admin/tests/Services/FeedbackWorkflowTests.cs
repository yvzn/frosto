using admin.Models;

namespace admin.Tests.Services;

public class FeedbackWorkflowTests
{
	[Fact]
	public void Triage_BothActionsRemainIndependent()
	{
		var feedback = new Feedback { Email = "test@example.com", Consent = true };
		feedback.Apply("triage", needsReply: true, saveIdea: true);

		Assert.True(feedback.IsInView("reply"));
		Assert.True(feedback.IsInView("ideas"));
		Assert.True(feedback.NeedsAttention);
		Assert.Throws<InvalidOperationException>(() => feedback.Apply("archive"));

		feedback.Apply("replied");
		Assert.False(feedback.NeedsAttention);
		Assert.True(feedback.IsInView("ideas"));
		Assert.Throws<InvalidOperationException>(() => feedback.Apply("archive"));

		feedback.Apply("wontFix");
		feedback.Apply("archive");
		Assert.True(feedback.IsInView("archived"));
		Assert.Equal(ReplyState.Replied, feedback.Reply);
		Assert.Equal(IdeaState.WontFix, feedback.Idea);
		feedback.Apply("restore");
		Assert.False(feedback.Archived);
		Assert.Equal(IdeaState.WontFix, feedback.Idea);
	}

	[Fact]
	public void Triage_RequiresAnActionOrExplicitArchive()
	{
		var feedback = new Feedback();
		Assert.Throws<InvalidOperationException>(() => feedback.Apply("triage"));
		Assert.True(feedback.NeedsTriage);
		feedback.Apply("archive");
		Assert.False(feedback.NeedsAttention);
	}

	[Theory]
	[InlineData("test@example.com", false)]
	[InlineData("", true)]
	[InlineData("", false)]
	public void Reply_RequiresConsentAndEmail(string email, bool consent)
	{
		var feedback = new Feedback { Email = email, Consent = consent };
		Assert.Throws<InvalidOperationException>(() => feedback.Apply("triage", needsReply: true));
		Assert.True(feedback.NeedsTriage);

		feedback.Apply("triage", saveIdea: true);
		Assert.Throws<InvalidOperationException>(() => feedback.Apply("needReply"));
		Assert.Equal(ReplyState.None, feedback.Reply);
	}

	[Theory]
	[InlineData("replied", ReplyState.Replied)]
	[InlineData("cancelReply", ReplyState.None)]
	public void Reply_PendingWithoutContactCanStillBeClosed(string action, ReplyState expected)
	{
		var feedback = new Feedback { Triaged = true, Reply = ReplyState.NeedsReply };
		feedback.Apply(action);
		Assert.Equal(expected, feedback.Reply);
	}
}
