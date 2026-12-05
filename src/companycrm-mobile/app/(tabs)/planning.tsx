import { useState } from 'react';
import { Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import { enqueueOfflineMutation } from '@/shared/db/sqliteClient';
import { generateUuid } from '@/shared/utils/uuid';

export default function PlanningScreen() {
  const [taskTitle, setTaskTitle] = useState('');
  const [hours, setHours] = useState('4');
  const [blockers, setBlockers] = useState('');
  const [statusMsg, setStatusMsg] = useState<string | null>(null);

  const handleQueueDailyPlan = async () => {
    const today = new Date().toISOString().slice(0, 10);
    const mutationId = generateUuid();
    const planId = generateUuid();
    await enqueueOfflineMutation({
      mutationId,
      entityType: 'DailyPlan',
      entityId: planId,
      action: 'SubmitDailyPlan',
      payloadJson: JSON.stringify({
        planDate: today,
        blockers: blockers || null,
        summaryNotes: 'Submitted from CompanyCRM Mobile',
        items: [
          {
            title: taskTitle.trim() || 'Field engineering tasks',
            plannedHours: Number(hours) || 4,
            isCompleted: false,
          },
        ],
      }),
      clientTimestamp: new Date().toISOString(),
    });
    setTaskTitle('');
    setBlockers('');
    setStatusMsg('Daily plan queued in local SQLite. Syncs automatically when online.');
  };

  return (
    <View style={styles.container}>
      <Text style={styles.heading}>Daily Plan Commitment</Text>
      <TextInput
        style={styles.input}
        placeholder="Primary task for today"
        value={taskTitle}
        onChangeText={setTaskTitle}
      />
      <TextInput
        style={styles.input}
        placeholder="Planned hours"
        keyboardType="numeric"
        value={hours}
        onChangeText={setHours}
      />
      <TextInput
        style={styles.input}
        placeholder="Blockers (optional)"
        value={blockers}
        onChangeText={setBlockers}
      />
      <Pressable style={styles.btn} onPress={handleQueueDailyPlan}>
        <Text style={styles.btnText}>Queue Daily Plan (Offline-Safe)</Text>
      </Pressable>
      {statusMsg ? <Text style={styles.info}>{statusMsg}</Text> : null}
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, padding: 16, backgroundColor: '#f8fafc' },
  heading: { fontSize: 20, fontWeight: '700', color: '#0f172a', marginBottom: 16 },
  input: {
    backgroundColor: '#fff',
    borderWidth: 1,
    borderColor: '#cbd5e1',
    borderRadius: 10,
    padding: 12,
    marginBottom: 12,
  },
  btn: { backgroundColor: '#1976d2', padding: 14, borderRadius: 10, alignItems: 'center' },
  btnText: { color: '#fff', fontWeight: '600' },
  info: { marginTop: 14, color: '#0f766e', fontSize: 14 },
});
