export type WorkItemStatus =
  | 'Draft'
  | 'PendingReview'
  | 'ClarificationRequested'
  | 'Denied'
  | 'Approved'
  | 'Backlog'
  | 'Todo'
  | 'InProgress'
  | 'InVerify'
  | 'Done';

export interface MobileProject {
  id: string;
  code: string;
  name: string;
  description?: string | null;
  isActive: boolean;
  updatedAt: string;
}

export interface MobileWorkItem {
  id: string;
  projectId: string;
  code: string;
  title: string;
  description?: string | null;
  type: string;
  status: WorkItemStatus;
  priority: string;
  estimatedHours: number;
  storyPoints: number;
  sprintName?: string | null;
  assigneeId?: string | null;
  updatedAt: string;
}

export interface MobileTimeEntry {
  id: string;
  workItemId: string;
  employeeId: string;
  startedAt: string;
  endedAt?: string | null;
  durationMinutes: number;
  loggedDate: string;
  isRunning: boolean;
  isBillable: boolean;
  notes?: string | null;
  updatedAt: string;
}

export interface MobileDailyPlanItem {
  id: string;
  workItemId?: string | null;
  title: string;
  plannedHours: number;
  isCompleted: boolean;
}

export interface MobileDailyPlan {
  id: string;
  employeeId: string;
  planDate: string;
  submittedAt: string;
  isSubmittedOnTime: boolean;
  blockers?: string | null;
  summaryNotes?: string | null;
  items: MobileDailyPlanItem[];
  updatedAt: string;
}

export interface MobileWeeklyPlan {
  id: string;
  employeeId: string;
  projectId?: string | null;
  weekStartDate: string;
  goalsMarkdown?: string | null;
  targetHours: number;
  updatedAt: string;
}

export interface OfflineMutation {
  mutationId: string;
  entityType: string;
  entityId: string;
  action: string;
  payloadJson: string;
  clientTimestamp: string;
  expectedUpdatedAt?: string | null;
  status: 'Pending' | 'Conflict' | 'Failed';
  errorMessage?: string | null;
}
