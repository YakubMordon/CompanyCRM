import * as SQLite from 'expo-sqlite';
import { SQLITE_SCHEMA_SQL } from './schema';
import type {
  MobileDailyPlan,
  MobileProject,
  MobileTimeEntry,
  MobileWeeklyPlan,
  MobileWorkItem,
  OfflineMutation,
} from '@/shared/types/models';

let dbInstance: SQLite.SQLiteDatabase | null = null;

export async function getDb(): Promise<SQLite.SQLiteDatabase> {
  if (!dbInstance) {
    dbInstance = await SQLite.openDatabaseAsync('companycrm_offline.db');
    await dbInstance.execAsync(SQLITE_SCHEMA_SQL);
  }
  return dbInstance;
}

export async function getSyncMetadata(key: string): Promise<string | null> {
  const db = await getDb();
  const row = await db.getFirstAsync<{ value: string }>(
    'SELECT value FROM sync_metadata WHERE key = ?',
    [key]
  );
  return row?.value ?? null;
}

export async function setSyncMetadata(key: string, value: string): Promise<void> {
  const db = await getDb();
  await db.runAsync(
    'INSERT OR REPLACE INTO sync_metadata (key, value) VALUES (?, ?)',
    [key, value]
  );
}

export async function upsertProjects(projects: MobileProject[]): Promise<void> {
  if (projects.length === 0) return;
  const db = await getDb();
  await db.withTransactionAsync(async () => {
    for (const p of projects) {
      await db.runAsync(
        `INSERT OR REPLACE INTO projects (id, code, name, description, is_active, updated_at)
         VALUES (?, ?, ?, ?, ?, ?)`,
        [p.id, p.code, p.name, p.description ?? null, p.isActive ? 1 : 0, p.updatedAt]
      );
    }
  });
}

export async function upsertWorkItems(items: MobileWorkItem[]): Promise<void> {
  if (items.length === 0) return;
  const db = await getDb();
  await db.withTransactionAsync(async () => {
    for (const w of items) {
      await db.runAsync(
        `INSERT OR REPLACE INTO work_items
         (id, project_id, code, title, description, type, status, priority, estimated_hours, story_points, sprint_name, assignee_id, updated_at)
         VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)`,
        [
          w.id, w.projectId, w.code, w.title, w.description ?? null,
          w.type, w.status, w.priority, w.estimatedHours, w.storyPoints,
          w.sprintName ?? null, w.assigneeId ?? null, w.updatedAt,
        ]
      );
    }
  });
}

export async function upsertTimeEntries(entries: MobileTimeEntry[]): Promise<void> {
  if (entries.length === 0) return;
  const db = await getDb();
  await db.withTransactionAsync(async () => {
    for (const t of entries) {
      await db.runAsync(
        `INSERT OR REPLACE INTO time_entries
         (id, work_item_id, employee_id, started_at, ended_at, duration_minutes, logged_date, is_running, is_billable, notes, updated_at)
         VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)`,
        [
          t.id, t.workItemId, t.employeeId, t.startedAt, t.endedAt ?? null,
          t.durationMinutes, t.loggedDate, t.isRunning ? 1 : 0, t.isBillable ? 1 : 0,
          t.notes ?? null, t.updatedAt,
        ]
      );
    }
  });
}

export async function upsertDailyPlans(plans: MobileDailyPlan[]): Promise<void> {
  if (plans.length === 0) return;
  const db = await getDb();
  await db.withTransactionAsync(async () => {
    for (const dp of plans) {
      await db.runAsync(
        `INSERT OR REPLACE INTO daily_plans
         (id, employee_id, plan_date, submitted_at, is_submitted_on_time, blockers, summary_notes, items_json, updated_at)
         VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)`,
        [
          dp.id, dp.employeeId, dp.planDate, dp.submittedAt,
          dp.isSubmittedOnTime ? 1 : 0, dp.blockers ?? null,
          dp.summaryNotes ?? null, JSON.stringify(dp.items), dp.updatedAt,
        ]
      );
    }
  });
}

export async function upsertWeeklyPlans(plans: MobileWeeklyPlan[]): Promise<void> {
  if (plans.length === 0) return;
  const db = await getDb();
  await db.withTransactionAsync(async () => {
    for (const wp of plans) {
      await db.runAsync(
        `INSERT OR REPLACE INTO weekly_plans
         (id, employee_id, project_id, week_start_date, goals_markdown, target_hours, updated_at)
         VALUES (?, ?, ?, ?, ?, ?, ?)`,
        [
          wp.id, wp.employeeId, wp.projectId ?? null, wp.weekStartDate,
          wp.goalsMarkdown ?? null, wp.targetHours, wp.updatedAt,
        ]
      );
    }
  });
}

export async function getCachedWorkItems(): Promise<MobileWorkItem[]> {
  const db = await getDb();
  const rows = await db.getAllAsync<Record<string, unknown>>(
    'SELECT * FROM work_items ORDER BY updated_at DESC'
  );
  return rows.map((r) => ({
    id: String(r.id),
    projectId: String(r.project_id),
    code: String(r.code),
    title: String(r.title),
    description: r.description ? String(r.description) : null,
    type: String(r.type),
    status: String(r.status) as MobileWorkItem['status'],
    priority: String(r.priority),
    estimatedHours: Number(r.estimated_hours),
    storyPoints: Number(r.story_points),
    sprintName: r.sprint_name ? String(r.sprint_name) : null,
    assigneeId: r.assignee_id ? String(r.assignee_id) : null,
    updatedAt: String(r.updated_at),
  }));
}

export async function enqueueOfflineMutation(mutation: Omit<OfflineMutation, 'status'>): Promise<void> {
  const db = await getDb();
  await db.runAsync(
    `INSERT OR REPLACE INTO offline_mutations
     (mutation_id, entity_type, entity_id, action, payload_json, client_timestamp, expected_updated_at, status, error_message)
     VALUES (?, ?, ?, ?, ?, ?, ?, 'Pending', NULL)`,
    [
      mutation.mutationId,
      mutation.entityType,
      mutation.entityId,
      mutation.action,
      mutation.payloadJson,
      mutation.clientTimestamp,
      mutation.expectedUpdatedAt ?? null,
    ]
  );
}

function mapMutationRow(r: Record<string, unknown>): OfflineMutation {
  return {
    mutationId: String(r.mutation_id),
    entityType: String(r.entity_type),
    entityId: String(r.entity_id),
    action: String(r.action),
    payloadJson: String(r.payload_json),
    clientTimestamp: String(r.client_timestamp),
    expectedUpdatedAt: r.expected_updated_at ? String(r.expected_updated_at) : null,
    status: String(r.status) as OfflineMutation['status'],
    errorMessage: r.error_message ? String(r.error_message) : null,
  };
}

export async function getPendingMutations(): Promise<OfflineMutation[]> {
  const db = await getDb();
  const rows = await db.getAllAsync<Record<string, unknown>>(
    `SELECT * FROM offline_mutations WHERE status = 'Pending' ORDER BY client_timestamp ASC`
  );
  return rows.map(mapMutationRow);
}

export async function getAllOutboxMutations(): Promise<OfflineMutation[]> {
  const db = await getDb();
  const rows = await db.getAllAsync<Record<string, unknown>>(
    `SELECT * FROM offline_mutations ORDER BY client_timestamp ASC`
  );
  return rows.map(mapMutationRow);
}

export async function removeMutation(mutationId: string): Promise<void> {
  const db = await getDb();
  await db.runAsync('DELETE FROM offline_mutations WHERE mutation_id = ?', [mutationId]);
}

export async function discardMutation(mutationId: string): Promise<void> {
  await removeMutation(mutationId);
}

export async function markMutationStatus(
  mutationId: string,
  status: 'Conflict' | 'Failed',
  errorMessage?: string
): Promise<void> {
  const db = await getDb();
  await db.runAsync(
    'UPDATE offline_mutations SET status = ?, error_message = ? WHERE mutation_id = ?',
    [status, errorMessage ?? null, mutationId]
  );
}
