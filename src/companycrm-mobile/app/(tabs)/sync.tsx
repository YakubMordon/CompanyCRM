import NetInfo from '@react-native-community/netinfo';
import { useFocusEffect } from 'expo-router';
import { useCallback, useEffect, useState } from 'react';
import { FlatList, Pressable, StyleSheet, Text, View } from 'react-native';
import { apiRequest } from '@/shared/api/client';
import { discardMutation, getAllOutboxMutations, getSyncMetadata } from '@/shared/db/sqliteClient';
import { runFullSync, subscribeSyncState } from '@/modules/mobile-sync/syncEngine';
import type { OfflineMutation } from '@/shared/types/models';

export default function SyncScreen() {
  const [isOnline, setIsOnline] = useState(true);
  const [isSyncing, setIsSyncing] = useState(false);
  const [outbox, setOutbox] = useState<OfflineMutation[]>([]);
  const [lastSyncAt, setLastSyncAt] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);

  const refreshQueue = useCallback(async () => {
    const [queue, lastSync] = await Promise.all([
      getAllOutboxMutations(),
      getSyncMetadata('last_sync_at'),
    ]);
    setOutbox(queue);
    setLastSyncAt(lastSync);
  }, []);

  useFocusEffect(
    useCallback(() => {
      void refreshQueue();
    }, [refreshQueue])
  );

  useEffect(() => {
    const unsubNet = NetInfo.addEventListener((state) => {
      setIsOnline(Boolean(state.isConnected));
    });
    const unsubSync = subscribeSyncState((syncing) => {
      setIsSyncing(syncing);
      if (!syncing) void refreshQueue();
    });
    return () => {
      unsubNet();
      unsubSync();
    };
  }, [refreshQueue]);

  const handleSyncNow = async () => {
    try {
      const summary = await runFullSync();
      setMessage(`Synced: ${summary.pushed} pushed, ${summary.conflicts} conflicts, ${summary.pulledWorkItems} items pulled.`);
      await refreshQueue();
    } catch (e) {
      setMessage(e instanceof Error ? e.message : 'Sync failed');
    }
  };

  const handleDiscardAndTakeNewest = async (mutationId: string) => {
    await discardMutation(mutationId);
    await refreshQueue();
    if (isOnline) {
      await runFullSync().catch(() => undefined);
      await refreshQueue();
    }
    setMessage('Discarded local change and kept newest server state.');
  };

  const handleTestPush = async () => {
    try {
      const res = await apiRequest<{ message: string }>('/api/notifications/push/test', { method: 'POST' });
      setMessage(res.message);
    } catch (e) {
      setMessage(e instanceof Error ? e.message : 'Test push failed');
    }
  };

  return (
    <View style={styles.container}>
      <Text style={styles.status}>Network: {isOnline ? 'Online' : 'Offline'}</Text>
      <Text style={styles.status}>Outbox Items: {outbox.length} {isSyncing ? '(Syncing...)' : ''}</Text>
      <Text style={styles.subStatus}>Last Sync: {lastSyncAt ?? 'Never'}</Text>

      <Pressable style={styles.btn} onPress={handleSyncNow} disabled={isSyncing}>
        <Text style={styles.btnText}>{isSyncing ? 'Syncing...' : 'Sync Now'}</Text>
      </Pressable>

      <Pressable style={[styles.btn, styles.secondaryBtn]} onPress={handleTestPush}>
        <Text style={styles.btnText}>Send Test Cutoff Push</Text>
      </Pressable>

      {message ? <Text style={styles.msg}>{message}</Text> : null}

      <FlatList
        style={styles.list}
        data={outbox}
        keyExtractor={(item) => item.mutationId}
        renderItem={({ item }) => (
          <View style={styles.card}>
            <View style={styles.cardRow}>
              <Text style={styles.cardTitle}>{item.entityType} · {item.action}</Text>
              <Text style={[styles.badge, item.status !== 'Pending' ? styles.badgeError : null]}>
                {item.status}
              </Text>
            </View>
            {item.errorMessage ? <Text style={styles.errText}>{item.errorMessage}</Text> : null}
            {item.status !== 'Pending' ? (
              <Pressable
                style={styles.discardBtn}
                onPress={() => void handleDiscardAndTakeNewest(item.mutationId)}
              >
                <Text style={styles.discardText}>Discard Local & Take Newest</Text>
              </Pressable>
            ) : null}
          </View>
        )}
        ListEmptyComponent={<Text style={styles.empty}>Outbox is empty.</Text>}
      />
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, padding: 16, backgroundColor: '#f8fafc' },
  status: { fontSize: 16, fontWeight: '600', color: '#0f172a', marginBottom: 4 },
  subStatus: { fontSize: 13, color: '#64748b', marginBottom: 8 },
  btn: { backgroundColor: '#1976d2', padding: 14, borderRadius: 10, alignItems: 'center', marginTop: 10 },
  secondaryBtn: { backgroundColor: '#0f766e' },
  btnText: { color: '#fff', fontWeight: '600' },
  msg: { marginTop: 12, color: '#334155', fontSize: 14 },
  list: { marginTop: 16 },
  card: { backgroundColor: '#fff', padding: 12, borderRadius: 10, borderWidth: 1, borderColor: '#e2e8f0', marginBottom: 8 },
  cardRow: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  cardTitle: { fontSize: 14, fontWeight: '600', color: '#0f172a' },
  badge: { fontSize: 12, fontWeight: '600', color: '#0284c7', backgroundColor: '#e0f2fe', paddingHorizontal: 8, paddingVertical: 2, borderRadius: 6 },
  badgeError: { color: '#dc2626', backgroundColor: '#fee2e2' },
  errText: { marginTop: 6, fontSize: 12, color: '#dc2626' },
  discardBtn: { marginTop: 8, backgroundColor: '#f1f5f9', padding: 8, borderRadius: 6, alignItems: 'center' },
  discardText: { fontSize: 12, fontWeight: '600', color: '#334155' },
  empty: { textAlign: 'center', marginTop: 24, color: '#64748b' },
});
