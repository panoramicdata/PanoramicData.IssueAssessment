using PanoramicData.IssueAssessment.Mapping;
using PanoramicData.IssueAssessment.Rubrics;

namespace PanoramicData.IssueAssessment.Tests.Rubrics;

/// <summary>
/// The MS-only BugSummary assessment: a bug summary reads '&lt;Component&gt;: &lt;subject&gt; should (not) &lt;behaviour&gt;', so a failing tier caps the score.
/// </summary>
public class BugSummaryAssessmentTests : TestBase
{
	private const string CapName = "Bug summary";
	private static readonly IssueAssessor Assessor = new(BuiltInRubrics.PanoramicDataTicketQuality);

	private const string Description = "h2. Steps to Reproduce\r\n# Open the export page.\r\n# Hide a column.\r\n# Export.\r\n\r\nh2. Current Behaviour\r\nThe hidden column is exported.\r\n\r\nh2. Expected Behaviour\r\nOnly visible columns are exported.";

	[Theory]
	[InlineData("Export page lists hidden columns as visible")]
	[InlineData("Export page should not list hidden columns")]
	[InlineData("[FileTable:] macro should not drop the header row")]
	public async Task NoLeadingLabel_FailsAndCaps(string title)
	{
		AssessmentReport report = await AssessAsync(title);

		SummaryItem(report).RawScore.Should().Be(0);
		SummaryItem(report).Finding.Should().Be("✗ Bug Summary: No leading component label");
		report.Caps.Select(cap => cap.Name).Should().Contain(CapName);
	}

	[Theory]
	[InlineData("Reports: Export page lists hidden columns as visible")]
	[InlineData("Reports: Export does not work")]
	[InlineData("Reports: Export page will not run")]
	[InlineData("Reports: Export page doesn't show the header")]
	public async Task Statement_FailsAndCaps(string title)
	{
		AssessmentReport report = await AssessAsync(title);

		SummaryItem(report).RawScore.Should().Be(0);
		SummaryItem(report).Finding.Should().Be("✗ Bug Summary: States the defect, not the required behaviour");
		SummaryItem(report).Recommendation.Should().Contain("should (not)");
		report.Caps.Select(cap => cap.Name).Should().Contain(CapName);
	}

	[Theory]
	[InlineData("Reports: Export page should not list hidden columns")]
	[InlineData("Reports: Export page shouldn't list hidden columns")]
	[InlineData("Reports: Export page shouldn’t list hidden columns")]
	[InlineData("Reports: Export page must never list hidden columns")]
	public async Task Negated_Passes(string title)
	{
		AssessmentReport report = await AssessAsync(title);

		SummaryItem(report).RawScore.Should().Be(100);
		SummaryItem(report).Finding.Should().Be("✓ Bug Summary: States what should not happen");
		report.Caps.Select(cap => cap.Name).Should().NotContain(CapName);
	}

	[Theory]
	[InlineData("Reports: Export page should produce a valid PDF file")]
	[InlineData("Sessions: Session timeout should log the user out cleanly")]
	[InlineData("Reports: Status cell should show unknown, not failed, when the query fails")]
	[InlineData("Reports: Export should retry instead of failing silently")]
	public async Task Affirmative_Passes(string title)
	{
		AssessmentReport report = await AssessAsync(title);

		SummaryItem(report).RawScore.Should().Be(100);
		SummaryItem(report).Finding.Should().Be("✓ Bug Summary: States the required behaviour");
		report.Caps.Select(cap => cap.Name).Should().NotContain(CapName);
	}

	[Theory]
	[InlineData("Reports: Servers cell should render a poll timeout as an ambiguous question mark")]
	[InlineData("Reports: Export should show a blank page")]
	public async Task AffirmativeDefectWording_WarnsWithoutCap(string title)
	{
		AssessmentReport report = await AssessAsync(title);

		SummaryItem(report).RawScore.Should().Be(60);
		SummaryItem(report).Finding.Should().Be("⚠ Bug Summary: An affirmative should or must asks for defect wording");
		report.Caps.Select(cap => cap.Name).Should().NotContain(CapName);
	}

	[Theory]
	[InlineData("OPS", "Bug")]
	[InlineData("MS", "Improvement")]
	public async Task NonMsOrNonBug_NotApplicable_ScoreUnchanged(string project, string issueType)
	{
		NormalizedIssue issue = Issue("Export page lists hidden columns as visible", project, issueType);
		IssueAssessor previous = new(Serialization.AssessmentRubric.Load(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Rubrics", "ticket-quality-1.1.6.json"))));

		AssessmentReport now = await ReportAsync(Assessor, issue);
		AssessmentReport before = await ReportAsync(previous, issue);

		if (project != "MS")
		{
			now.Score.Should().Be(before.Score);
		}

		now.Findings.Should().NotContain(finding => finding.Contains("Bug Summary", StringComparison.Ordinal));
		now.Caps.Select(cap => cap.Name).Should().NotContain(CapName);
		now.Categories.SelectMany(category => category.Assessments).Single(item => item.Name == "BugSummary").Outcome.Should().Be(AssessmentOutcome.NotApplicable);
	}

	private static AssessmentReportItem SummaryItem(AssessmentReport report)
		=> report.Categories.SelectMany(category => category.Assessments).Single(item => item.Name == "BugSummary");

	private static NormalizedIssue Issue(string title, string project = "MS", string issueType = "Bug")
		=> new()
		{
			Key = $"{project}-1",
			Project = project,
			Title = title,
			Description = Description,
			IssueType = issueType,
			Status = "In Progress",
			Platform = "Jira",
		};

	private static async Task<AssessmentReport> ReportAsync(IssueAssessor assessor, NormalizedIssue issue)
	{
		using JsonDocument document = issue.ToJsonDocument();
		return AssessmentReport.From(await assessor.AssessAsync(document, CancellationToken));
	}

	private static Task<AssessmentReport> AssessAsync(string title)
		=> ReportAsync(Assessor, Issue(title));
}
