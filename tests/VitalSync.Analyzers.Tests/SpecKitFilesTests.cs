namespace VitalSync.Analyzers.Tests;

public sealed class SpecKitFilesTests
{
    [Theory]
    [InlineData(".claude/skills/speckit-plan/SKILL.md")]
    [InlineData(".specify/.gitignore")]
    [InlineData(".specify/extensions/.registry")]
    [InlineData(".specify/scripts/powershell/markdown_sections.py")]
    [InlineData(".specify/templates/spec-template.md")]
    [InlineData(".specify/workflows/speckit/workflow.yml")]
    public void Leaves_files_supplied_by_spec_kit_unchecked(string file) =>
        Assert.True(SpecKitFiles.Supplies(file));

    [Theory]
    [InlineData(".specify/memory/constitution.md")]
    [InlineData(".specify/bugs/login/assessment.md")]
    [InlineData("specs/001-recipes/spec.md")]
    [InlineData(".claude/skills/dependabot/SKILL.md")]
    [InlineData(".claude/CLAUDE.md")]
    public void Keeps_checking_what_vitalsync_writes_itself(string file) =>
        Assert.False(SpecKitFiles.Supplies(file));
}
