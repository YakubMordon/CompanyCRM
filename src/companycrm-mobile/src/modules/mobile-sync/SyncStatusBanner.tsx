import NetInfo from '@react-native-community/netinfo';
import { useRouter } from 'expo-router';
import { useEffect, useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { subscribeSyncState } from '@/modules/mobile-sync/syncEngine';
import { getAllOutboxMutations } from '@/shared/db/sqliteClient';

export function SyncStatusBanner() {
  const router = useRouter();
  const [isOnline, setIsOnline] = useState(true);
  const [isSyncing, setIsSyncing] = useState(false);
  const [pendingCount, setPendingCount] = useState(0);
  const [conflictCount, setConflictCount] = useState(0);

  useEffect(() => {
    const refreshCounts = async () => {
      const items = await getAllOutboxMutations();
      setPendingCount(items.filter((i) => i.status === 'Pending').length);
      setConflictCount(items.filter((i) => i.status === 'Conflict' || i.status === 'Failed').length);
    };

    void refreshCounts();
    const interval = setInterval(() => void refreshCounts(), 3000);
    const unsubNet = NetInfo.addEventListener((state) => setIsOnline(Boolean(state.isConnected)));
    const unsubSync = subscribeSyncState((syncing) => {
      setIsSyncing(syncing);
      if (!syncing) void refreshCounts();
    });

    return () => {
      clearInterval(interval);
      unsubNet();
      unsubSync();
    };
  }, []);

  if (isOnline && !isSyncing && pendingCount === 0 && conflictCount === 0) {
    return null;
  }

  const bgColor = !isOnline ? '#475569' : conflictCount > 0 ? '#dc2626' : '#0284c7';
  const label = !isOnline
    ? `Offline · ${pendingCount} pending`
    : isSyncing
      ? 'Syncing changes...'
      : conflictCount > 0
        ? `${conflictCount} conflict(s) · ${pendingCount} pending`
        : `${pendingCount} pending sync`;

  return (
    <Pressable onPress={() => router.push('/(tabs)/sync')}>
      <View style={[styles.banner, { backgroundColor: bgColor }]}>
        <Text style={styles.text}>{label}</Text>
      </View>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  banner: {
    paddingVertical: 6,
    paddingHorizontal: 12,
    alignItems: 'center',
  },
  text: {
    color: '#fff',
    fontSize: 12,
    fontWeight: '600',
  },
});
