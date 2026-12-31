using System.Linq;
using NUnit.Framework;
using SuperHexLink.Validation;

namespace CoreLogic.Tests
{
    public class MapValidationResultTests
    {
        [Test]
        public void EmptyResult_IsValidAndHasNoIssues()
        {
            var result = new MapValidationResult();

            Assert.That(result.IsValid, Is.True);
            Assert.That(result.HasIssues, Is.False);
            Assert.That(result.HasWarnings, Is.False);
            Assert.That(result.GetSummary(), Does.Contain("no issues found"));
        }

        [Test]
        public void MixedIssues_PreserveSeverityCategoryAndLocationFilters()
        {
            var result = new MapValidationResult();
            result.AddInfo(ValidationCategory.GridStructure, "Grid size");
            result.AddWarning(ValidationCategory.HexState, "Missing number", 0, 2);
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.HasWarnings, Is.True);

            result.AddError(ValidationCategory.HexState, "Invalid type", 1, 2);

            Assert.That(result.IsValid, Is.False);
            Assert.That(result.HasIssues, Is.True);
            Assert.That(result.TotalIssues, Is.EqualTo(3));
            Assert.That(result.ErrorCount, Is.EqualTo(1));
            Assert.That(result.WarningCount, Is.EqualTo(1));
            Assert.That(result.InfoCount, Is.EqualTo(1));
            Assert.That(result.GetIssuesByCategory(ValidationCategory.HexState),
                Is.EqualTo(result.Issues.GetRange(1, 2)));
            Assert.That(result.GetIssuesBySeverity(ValidationSeverity.Error).Single(), Is.SameAs(result.Issues[2]));
            Assert.That(result.GetIssuesForHex(0, 2).Single(), Is.SameAs(result.Issues[1]));
        }

        [Test]
        public void AutoFix_RequiresBothHexCoordinates()
        {
            var issue = ValidationIssue.Error(ValidationCategory.HexState, "Invalid type");
            issue.FixType = FixType.AutoFix;
            Assert.That(issue.CanAutoFix, Is.False);
            Assert.That(issue.LocationString, Is.EqualTo("[N/A]"));

            issue.Col = 0;
            Assert.That(issue.CanAutoFix, Is.False);
            issue.Row = 0;
            Assert.That(issue.CanAutoFix, Is.True);
            Assert.That(issue.LocationString, Is.EqualTo("[0,0]"));

            issue.FixType = FixType.SaveAndReload;
            Assert.That(issue.CanAutoFix, Is.False);
            Assert.That(issue.FixedBySaveReload, Is.True);
        }
    }
}
