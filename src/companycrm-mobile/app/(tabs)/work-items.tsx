import { FlashList } from '@shopify/flash-list';
import { memo, useCallback, useEffect, useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { enqueueOfflineMutation, getCachedWorkItems } from '@/shared/db/sqliteClient';
import { runFullSync } from '@/modules/mobile-sync/syncEngine';
import { generateUuid } from '@/shared/utils/uuid';
import type { MobileWorkItem } from '@/shared/types/models';

const WorkItemCard = memo(function WorkItemCard({
  item,
  onLogTime,
}: {
  item: MobileWorkItem;
  onLogTime: (item: MobileWorkItem) => void;
}) {
  return (
    <View style={styles.card}>
      <View style={styles.cardHeader}>
        <Text style={styles.code}>{item.code}</Text>
        <Text style={styles.badge}>{item.status}</Text>
      </View>
      <Text style={styles.title}>{item.title}</Text>
      <View style={styles.cardFooter}>
        <Text style={styles.meta}>Est: {item.estimatedHours}h · {item.priority}</Text>
        <Pressable style={styles.actionBtn} onPress={() => onLogTime(item)}>
          <Text style={styles.actionText}>+30m Offline</Text>
        </Pressable>
      </View>
    </View>
  );
});

export default function WorkItemsScreen() {
  const [items, setItems] = useState<MobileWorkItem[]>([]);
  const [refreshing, setRefreshing] = useState(false);

  const loadLocal = useCallback(async () => {
    const cached = await getCachedWorkItems();
    setItems(cached);
  }, []);

  useEffect(() => {
    void loadLocal();
  }, [loadLocal]);

  const handleRefresh = useCallback(async () => {
    setRefreshing(true);
    try {
      await runFullSync();
      await loadLocal();
    } catch {
      // Offline: keep showing cached SQLite items
    } finally {
      setRefreshing(false);
    }
  }, [loadLocal]);

  const handleLogTime = useCallback(async (item: MobileWorkItem) => {
    const mutationId = generateUuid();
    const timeEntryId = generateUuid();
    await enqueueOfflineMutation({
      mutationId,
      entityType: 'TimeEntry',
      entityId: timeEntryId,
      action: 'LogTimeEntry',
      payloadJson: JSON.stringify({
        workItemId: item.id,
        durationMinutes: 30,
        isBillable: true,
        notes: `Field log for ${item.code}`,
      }),
      clientTimestamp: new Date().toISOString(),
    });
  }, []);

  return (
    <View style={styles.container}>
      <FlashList
        data={items}
        keyExtractor={(item) => item.id}
        refreshing={refreshing}
        onRefresh={handleRefresh}
        renderItem={({ item }) => <WorkItemCard item={item} onLogTime={handleLogTime} />}
        ListEmptyComponent={<Text style={styles.empty}>No cached work items. Pull to sync.</Text>}
      />
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, backgroundColor: '#f8fafc', paddingHorizontal: 12 },
  card: {
    backgroundColor: '#fff',
    borderRadius: 12,
    padding: 14,
    marginTop: 10,
    borderWidth: 1,
    borderColor: '#e2e8f0',
  },
  cardHeader: { flexDirection: 'row', justifyContent: 'space-between', marginBottom: 6 },
  code: { fontSize: 12, fontWeight: '700', color: '#1976d2' },
  badge: { fontSize: 12, fontWeight: '600', color: '#334155', backgroundColor: '#f1f5f9', paddingHorizontal: 8, paddingVertical: 2, borderRadius: 6 },
  title: { fontSize: 16, fontWeight: '600', color: '#0f172a', marginBottom: 10 },
  cardFooter: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  meta: { fontSize: 13, color: '#64748b' },
  actionBtn: { backgroundColor: '#0ea5e9', paddingHorizontal: 10, paddingVertical: 6, borderRadius: 8 },
  actionText: { color: '#fff', fontSize: 12, fontWeight: '600' },
  empty: { textAlign: 'center', marginTop: 48, color: '#64748b' },
});
