using CompanyCRM.Application.Services;
using CompanyCRM.Domain.Entities;
using CompanyCRM.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace CompanyCRM.Tests;

public class CapacityScoringEngineTests
{
    [Fact]
    public void ScoreCandidate_PrefersDeveloperWithMatchingSkillAndAvailableCapacity()
    {
        var workItem = new WorkItem
        {
            Code = "CRM-901",
            Title = "Build React Kanban Board Component",
            Description = "Implement TypeScript and MUI drag-and-drop UI",
            Type = WorkItemType.Story,
            Priority = WorkItemPriority.High,
            EstimatedHours = 8m,
            StoryPoints = 5
        };

        var frontendDev = new Employee
        {
            FullName = "Maya Patel",
            JobTitle = "Frontend Developer",
            SeniorityRank = SeniorityRank.Senior,
            WeeklyCapacityHours = 40m,
            Skills = new List<EmployeeSkill>
            {
                new("React", "Frontend", 5, 5m),
                new("TypeScript", "Frontend", 5, 4m)
            }
        };

        var overloadedBackendDev = new Employee
        {
            FullName = "Alex Rivera",
            JobTitle = "Backend Developer",
            SeniorityRank = SeniorityRank.Senior,
            WeeklyCapacityHours = 40m,
            Skills = new List<EmployeeSkill>
            {
                new("C#", "Backend", 5, 6m)
            }
        };

        var frontendScore = CapacityScoringEngine.ScoreCandidate(workItem, frontendDev, currentlyAllocatedHours: 12m);
        var backendScore = CapacityScoringEngine.ScoreCandidate(workItem, overloadedBackendDev, currentlyAllocatedHours: 38m);

        frontendScore.OverallMatchScore.Should().BeGreaterThan(backendScore.OverallMatchScore);
        frontendScore.SkillMatchScore.Should().BeGreaterThan(backendScore.SkillMatchScore);
        frontendScore.AvailableHours.Should().Be(28m);
        frontendScore.MatchedSkills.Should().NotBeEmpty();
        frontendScore.OverallMatchScore.Should().BeInRange(0m, 100m);
    }
}
