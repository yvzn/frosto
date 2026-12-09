using admin.Models;

namespace admin.Tests.Services;

public class FeedbackWorkflowTests
{
	[Fact]
	public void Triage_BothActionsRemainIndependent()
	{
		var feedback = new Feedback();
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

	[Fact]
	public void Reply_CanBeTrackedWithoutContactAndCancelled()
	{
		var feedback = new Feedback();
		feedback.Apply("triage", needsReply: true);
		Assert.False(feedback.CanContact);
		feedback.Apply("cancelReply");
		Assert.False(feedback.NeedsAttention);
		feedback.Apply("needReply");
		Assert.True(feedback.NeedsAttention);
	}
}
