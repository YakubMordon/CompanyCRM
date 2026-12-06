
namespace CompanyCRM.Application.Modules.AiOperations.Services;

/// <summary>
/// Pure deterministic scoring engine that matches work items against developer skills,
/// seniority, and remaining weekly capacity.
/// </summary>
public static class CapacityScoringEngine
{
    private static readonly Dictionary<string, string[]> CategoryKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Backend"] = new[] { "api", "endpoint", "controller", "ef core", "entity", "c#", ".net", "service", "auth", "jwt", "sync", "webhook", "stripe", "invoice", "hangfire", "job" },
        ["Frontend"] = new[] { "ui", "ux", "react", "mui", "typescript", "component", "page", "drawer", "kanban", "chart", "css", "theme", "grid", "form", "modal" },
        ["Database"] = new[] { "sql", "postgres", "sqlite", "migration", "query", "index", "schema", "database", "db" },
        ["DevOps"] = new[] { "docker", "ci", "cd", "pipeline", "aspire", "telemetry", "deploy", "kubernetes", "azure", "github", "health" },
        ["QA"] = new[] { "test", "qa", "regression", "playwright", "xunit", "integration", "bug", "verify", "audit", "e2e" },
        ["Architecture"] = new[] { "architecture", "design", "refactor", "scalability", "security", "rbac", "clean", "pattern" }
    };

    public static DeveloperCandidateMatchDto ScoreCandidate(
        WorkItem workItem,
        Employee employee,
        decimal currentlyAllocatedHours,
        decimal approvedLeaveDaysThisWeek = 0m)
    {
        var text = $"{workItem.Title} {workItem.Description}".ToLowerInvariant();
        var skills = employee.Skills ?? Array.Empty<EmployeeSkill>();

        var matchedSkills = new List<MatchedSkillDto>();
        decimal rawSkillPoints = 0m;

        foreach (var skill in skills)
        {
            var skillNameLower = skill.SkillName.ToLowerInvariant();
            var categoryLower = skill.Category.ToLowerInvariant();

            bool directNameMatch = !string.IsNullOrWhiteSpace(skillNameLower) && text.Contains(skillNameLower);
            bool categoryKeywordMatch = CategoryKeywords.TryGetValue(skill.Category, out var keywords)
                && keywords.Any(k => text.Contains(k));
            bool bugQaMatch = workItem.Type == WorkItemType.Bug && categoryLower.Contains("qa");

            if (directNameMatch || categoryKeywordMatch || bugQaMatch)
            {
                var weight = directNameMatch ? 1.5m : 1.0m;
                var expBonus = Math.Min(1.0m, skill.YearsOfExperience / 5.0m);
                rawSkillPoints += (skill.ProficiencyLevel * 18.0m * weight) + (expBonus * 10.0m);

                matchedSkills.Add(new MatchedSkillDto(
                    skill.SkillName,
                    skill.Category,
                    skill.ProficiencyLevel,
                    skill.YearsOfExperience));
            }
        }

        // Baseline score if no explicit keyword matched, based on average proficiency
        decimal skillMatchScore;
        if (matchedSkills.Count > 0)
        {
            skillMatchScore = Math.Min(100m, Math.Round(rawSkillPoints / Math.Max(1, matchedSkills.Count * 0.85m), 1));
        }
        else if (skills.Count > 0)
        {
            var avgProf = (decimal)skills.Average(s => s.ProficiencyLevel);
            skillMatchScore = Math.Round(avgProf * 10.0m, 1); // max 50 without domain match
        }
        else
        {
            skillMatchScore = 25.0m;
        }

        var leaveHours = Math.Max(0m, approvedLeaveDaysThisWeek) * 8.0m;
        var weeklyCapacity = Math.Max(1.0m, employee.WeeklyCapacityHours - leaveHours);
        var availableHours = Math.Max(0m, weeklyCapacity - currentlyAllocatedHours);
        var projectedHours = currentlyAllocatedHours + Math.Max(0m, workItem.EstimatedHours);
        var projectedUtilization = Math.Round((projectedHours / weeklyCapacity) * 100m, 1);

        decimal capacityScore;
        if (availableHours >= workItem.EstimatedHours)
        {
            var headroomRatio = availableHours / weeklyCapacity;
            capacityScore = Math.Min(100m, Math.Round(60m + (headroomRatio * 40m), 1));
        }
        else if (availableHours > 0m)
        {
            capacityScore = Math.Round((availableHours / Math.Max(1m, workItem.EstimatedHours)) * 55m, 1);
        }
        else
        {
            capacityScore = 10.0m;
        }

        var seniorityFitScore = ComputeSeniorityFit(workItem.Priority, workItem.StoryPoints, employee.SeniorityRank);

        var overallScore = Math.Clamp(
            Math.Round((0.55m * skillMatchScore) + (0.35m * capacityScore) + (0.10m * seniorityFitScore), 1),
            0m,
            100m);

        var orderedMatches = matchedSkills
            .OrderByDescending(s => s.ProficiencyLevel)
            .ThenByDescending(s => s.YearsOfExperience)
            .ToList();

        var rationale = BuildRationale(employee, orderedMatches, availableHours, workItem.EstimatedHours, projectedUtilization);

        return new DeveloperCandidateMatchDto(
            employee.Id,
            employee.FullName,
            employee.Department,
            employee.JobTitle,
            employee.SeniorityRank,
            overallScore,
            skillMatchScore,
            capacityScore,
            weeklyCapacity,
            Math.Round(currentlyAllocatedHours, 1),
            Math.Round(availableHours, 1),
            projectedUtilization,
            orderedMatches,
            rationale);
    }

    private static decimal ComputeSeniorityFit(WorkItemPriority priority, int storyPoints, SeniorityRank rank)
    {
        bool isComplex = priority is WorkItemPriority.Critical or WorkItemPriority.High || storyPoints >= 8;
        if (isComplex)
        {
            return rank switch
            {
                SeniorityRank.Principal => 100m,
                SeniorityRank.Lead => 95m,
                SeniorityRank.Senior => 85m,
                SeniorityRank.Mid => 60m,
                _ => 40m
            };
        }

        return rank switch
        {
            SeniorityRank.Mid => 95m,
            SeniorityRank.Senior => 90m,
            SeniorityRank.Junior => 85m,
            SeniorityRank.Lead => 75m,
            SeniorityRank.Principal => 70m,
            _ => 75m
        };
    }

    private static string BuildRationale(
        Employee employee,
        IReadOnlyList<MatchedSkillDto> matchedSkills,
        decimal availableHours,
        decimal estimatedHours,
        decimal projectedUtilization)
    {
        var skillPart = matchedSkills.Count > 0
            ? $"Strong match on {string.Join(", ", matchedSkills.Take(3).Select(s => $"{s.SkillName} (L{s.ProficiencyLevel})"))}"
            : $"Generalist fit ({employee.JobTitle})";

        var capacityPart = availableHours >= estimatedHours
            ? $"{availableHours:0.#}h available capacity (projected {projectedUtilization:0.#}% utilization)."
            : $"Limited capacity ({availableHours:0.#}h free vs {estimatedHours:0.#}h est., projected {projectedUtilization:0.#}%).";

        return $"{skillPart}. {capacityPart}";
    }
}
