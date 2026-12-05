import NetInfo from '@react-native-community/netinfo';
import { useCallback, useEffect, useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { apiRequest } from '@/shared/api/client';
import { getPendingMutations } from '@/shared/db/sqliteClient';
import { runFullSync } from '@/modules/mobile-sync/syncEngine';
import type { OfflineMutation } from '@/shared/types/models';

export default function SyncScreen() {
  const [isOnline, setIsOnline] = useState(true);
  const [pending, setPending] = useState<OfflineMutation[]>([]);
  const [message, setMessage] = useState<string | null>(null);

  const refreshQueue = useCallback(async () => {
    const queue = await getPendingMutations();
    setPending(queue);
  }, []);

  useEffect(() => {
    void refreshQueue();
    const unsub = NetInfo.addEventListener((state) => {
      setIsOnline(Boolean(state.isConnected));
    });
    return () => unsub();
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
      <Text style={styles.status}>Pending Offline Mutations: {pending.length}</Text>

      <Pressable style={styles.btn} onPress={handleSyncNow}>
        <Text style={styles.btnText}>Sync Now</Text>
      </Pressable>

      <Pressable style={[styles.btn, styles.secondaryBtn]} onPress={handleTestPush}>
        <Text style={styles.btnText}>Send Test Cutoff Push</Text>
      </Pressable>

      {message ? <Text style={styles.msg}>{message}</Text> : null}
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, padding: 16, backgroundColor: '#f8fafc' },
  status: { fontSize: 16, fontWeight: '600', color: '#0f172a', marginBottom: 8 },
  btn: { backgroundColor: '#1976d2', padding: 14, borderRadius: 10, alignItems: 'center', marginTop: 12 },
  secondaryBtn: { backgroundColor: '#0f766e' },
  btnText: { color: '#fff', fontWeight: '600' },
  msg: { marginTop: 16, color: '#334155', fontSize: 14 },
});
