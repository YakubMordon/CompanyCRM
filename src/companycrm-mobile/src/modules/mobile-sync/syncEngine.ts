import NetInfo from '@react-native-community/netinfo';
import { apiRequest } from '@/shared/api/client';
import {
  getPendingMutations,
  getSyncMetadata,
  markMutationStatus,
  removeMutation,
  setSyncMetadata,
  upsertDailyPlans,
  upsertProjects,
  upsertTimeEntries,
  upsertWeeklyPlans,
  upsertWorkItems,
} from '@/shared/db/sqliteClient';
import type {
  MobileDailyPlan,
  MobileProject,
  MobileTimeEntry,
  MobileWeeklyPlan,
  MobileWorkItem,
} from '@/shared/types/models';

interface PullResponse {
  serverTimestamp: string;
  projects: MobileProject[];
  workItems: MobileWorkItem[];
  timeEntries: MobileTimeEntry[];
  dailyPlans: MobileDailyPlan[];
  weeklyPlans: MobileWeeklyPlan[];
}

interface PushResponse {
  serverTimestamp: string;
  appliedCount: number;
  duplicateCount: number;
  conflictCount: number;
  failedCount: number;
  results: Array<{
    mutationId: string;
    status: 'Applied' | 'DuplicateIgnored' | 'Conflict' | 'Failed';
    message?: string | null;
  }>;
}

export interface SyncSummary {
  pushed: number;
  conflicts: number;
  pulledWorkItems: number;
  serverTimestamp: string;
}

type SyncListener = (isSyncing: boolean) => void;
const listeners = new Set<SyncListener>();
let activeSync: Promise<SyncSummary> | null = null;

export function subscribeSyncState(listener: SyncListener): () => void {
  listeners.add(listener);
  listener(activeSync !== null);
  return () => {
    listeners.delete(listener);
  };
}

function notifySyncState(isSyncing: boolean) {
  for (const listener of listeners) {
    listener(isSyncing);
  }
}

export async function runFullSync(): Promise<SyncSummary> {
  if (activeSync) {
    return activeSync;
  }

  activeSync = executeSync();
  notifySyncState(true);
  try {
    return await activeSync;
  } finally {
    activeSync = null;
    notifySyncState(false);
  }
}

export function startAutoSyncListener(): () => void {
  let wasOnline: boolean | null = null;
  return NetInfo.addEventListener((state) => {
    const isOnline = Boolean(state.isConnected);
    if (isOnline && wasOnline === false) {
      void runFullSync().catch(() => undefined);
    }
    wasOnline = isOnline;
  });
}

async function executeSync(): Promise<SyncSummary> {
  const netState = await NetInfo.fetch();
  if (!netState.isConnected) {
    throw new Error('Device is offline. Changes remain queued in local SQLite.');
  }

  // 1. Push pending offline mutations FIFO
  const pending = await getPendingMutations();
  let pushed = 0;
  let conflicts = 0;

  if (pending.length > 0) {
    const pushRes = await apiRequest<PushResponse>('/api/mobile/sync/push', {
      method: 'POST',
      body: JSON.stringify({
        mutations: pending.map((m) => ({
          mutationId: m.mutationId,
          entityType: m.entityType,
          entityId: m.entityId,
          action: m.action,
          payloadJson: m.payloadJson,
          clientTimestamp: m.clientTimestamp,
          expectedUpdatedAt: m.expectedUpdatedAt,
        })),
      }),
    });

    for (const r of pushRes.results) {
      if (r.status === 'Applied' || r.status === 'DuplicateIgnored') {
        await removeMutation(r.mutationId);
        pushed++;
      } else if (r.status === 'Conflict') {
        await markMutationStatus(r.mutationId, 'Conflict', r.message ?? 'Server version is newer');
        conflicts++;
      } else {
        await markMutationStatus(r.mutationId, 'Failed', r.message ?? 'Unknown error');
      }
    }
  }

  // 2. Pull delta since last sync
  const lastSync = await getSyncMetadata('last_sync_at');
  const query = lastSync ? `?since=${encodeURIComponent(lastSync)}` : '';
  const pullRes = await apiRequest<PullResponse>(`/api/mobile/sync/pull${query}`);

  await upsertProjects(pullRes.projects);
  await upsertWorkItems(pullRes.workItems);
  await upsertTimeEntries(pullRes.timeEntries);
  await upsertDailyPlans(pullRes.dailyPlans);
  await upsertWeeklyPlans(pullRes.weeklyPlans);
  await setSyncMetadata('last_sync_at', pullRes.serverTimestamp);

  return {
    pushed,
    conflicts,
    pulledWorkItems: pullRes.workItems.length,
    serverTimestamp: pullRes.serverTimestamp,
  };
}
