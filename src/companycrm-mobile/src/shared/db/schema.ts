export const SQLITE_SCHEMA_SQL = `
PRAGMA journal_mode = WAL;

CREATE TABLE IF NOT EXISTS projects (
  id TEXT PRIMARY KEY NOT NULL,
  code TEXT NOT NULL,
  name TEXT NOT NULL,
  description TEXT,
  is_active INTEGER NOT NULL DEFAULT 1,
  updated_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS work_items (
  id TEXT PRIMARY KEY NOT NULL,
  project_id TEXT NOT NULL,
  code TEXT NOT NULL,
  title TEXT NOT NULL,
  description TEXT,
  type TEXT NOT NULL,
  status TEXT NOT NULL,
  priority TEXT NOT NULL,
  estimated_hours REAL NOT NULL DEFAULT 0,
  story_points INTEGER NOT NULL DEFAULT 0,
  sprint_name TEXT,
  assignee_id TEXT,
  updated_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS time_entries (
  id TEXT PRIMARY KEY NOT NULL,
  work_item_id TEXT NOT NULL,
  employee_id TEXT NOT NULL,
  started_at TEXT NOT NULL,
  ended_at TEXT,
  duration_minutes INTEGER NOT NULL DEFAULT 0,
  logged_date TEXT NOT NULL,
  is_running INTEGER NOT NULL DEFAULT 0,
  is_billable INTEGER NOT NULL DEFAULT 1,
  notes TEXT,
  updated_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS daily_plans (
  id TEXT PRIMARY KEY NOT NULL,
  employee_id TEXT NOT NULL,
  plan_date TEXT NOT NULL,
  submitted_at TEXT NOT NULL,
  is_submitted_on_time INTEGER NOT NULL DEFAULT 1,
  blockers TEXT,
  summary_notes TEXT,
  items_json TEXT NOT NULL DEFAULT '[]',
  updated_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS weekly_plans (
  id TEXT PRIMARY KEY NOT NULL,
  employee_id TEXT NOT NULL,
  project_id TEXT,
  week_start_date TEXT NOT NULL,
  goals_markdown TEXT,
  target_hours REAL NOT NULL DEFAULT 40,
  updated_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS offline_mutations (
  mutation_id TEXT PRIMARY KEY NOT NULL,
  entity_type TEXT NOT NULL,
  entity_id TEXT NOT NULL,
  action TEXT NOT NULL,
  payload_json TEXT NOT NULL,
  client_timestamp TEXT NOT NULL,
  expected_updated_at TEXT,
  status TEXT NOT NULL DEFAULT 'Pending',
  error_message TEXT
);

CREATE TABLE IF NOT EXISTS sync_metadata (
  key TEXT PRIMARY KEY NOT NULL,
  value TEXT NOT NULL
);
`;
