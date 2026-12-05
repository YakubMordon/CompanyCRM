using CompanyCRM.Domain.Common;
using CompanyCRM.Domain.Enums;

namespace CompanyCRM.Domain.Entities;

public class WorkflowDefinition : BaseEntity<Guid>, ITenantScoped
{
    public WorkflowDefinition()
    {
        Id = Guid.NewGuid();
    }

    public Guid TenantId { get; set; }
    public Guid? ProjectId { get; set; }
    public Project? Project { get; set; }

    public string Name { get; set; } = "Default Workflow";
    public string? Description { get; set; }
    public bool IsDefault { get; set; } = true;

    public ICollection<WorkflowState> States { get; set; } = new List<WorkflowState>();
    public ICollection<WorkflowTransition> Transitions { get; set; } = new List<WorkflowTransition>();
}

public class WorkflowState : BaseEntity<Guid>, ITenantScoped
{
    public WorkflowState()
    {
        Id = Guid.NewGuid();
    }

    public Guid TenantId { get; set; }
    public Guid WorkflowDefinitionId { get; set; }
    public WorkflowDefinition WorkflowDefinition { get; set; } = null!;

    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#64748b";
    public int SortOrder { get; set; } = 0;
    public WorkItemStatus MappedCoreStatus { get; set; } = WorkItemStatus.Backlog;
    public bool IsInitial { get; set; } = false;
    public bool IsTerminal { get; set; } = false;
    public bool RequiresReview { get; set; } = false;
}

public class WorkflowTransition : BaseEntity<Guid>, ITenantScoped
{
    public WorkflowTransition()
    {
        Id = Guid.NewGuid();
    }

    public Guid TenantId { get; set; }
    public Guid WorkflowDefinitionId { get; set; }
    public WorkflowDefinition WorkflowDefinition { get; set; } = null!;

    public Guid FromStateId { get; set; }
    public WorkflowState FromState { get; set; } = null!;

    public Guid ToStateId { get; set; }
    public WorkflowState ToState { get; set; } = null!;

    public string Name { get; set; } = string.Empty;
    public string AllowedRolesJson { get; set; } = "[\"Employee\",\"TeamLead\",\"HigherManagement\"]";
    public bool RequireComment { get; set; } = false;
}
