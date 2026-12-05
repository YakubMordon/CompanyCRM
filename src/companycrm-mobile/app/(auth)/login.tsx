import { useRouter } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import { apiRequest, setAuthTokens } from '@/shared/api/client';
import { registerForPushNotificationsAsync, scheduleLocalCutoffReminderAsync } from '@/modules/notifications/pushService';
import { runFullSync } from '@/modules/mobile-sync/syncEngine';

interface AuthResponse {
  token: string;
  refreshToken?: string | null;
}

export default function LoginScreen() {
  const router = useRouter();
  const [email, setEmail] = useState('alex.rivera@companycrm.local');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleAuth = async (path: string, body?: object) => {
    setLoading(true);
    setError(null);
    try {
      const res = await apiRequest<AuthResponse>(path, {
        method: 'POST',
        body: body ? JSON.stringify(body) : undefined,
      });
      await setAuthTokens(res.token, res.refreshToken);
      await registerForPushNotificationsAsync().catch(() => undefined);
      await scheduleLocalCutoffReminderAsync().catch(() => undefined);
      await runFullSync().catch(() => undefined);
      router.replace('/(tabs)/work-items');
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Authentication failed');
    } finally {
      setLoading(false);
    }
  };

  return (
    <View style={styles.container}>
      <Text style={styles.title}>CompanyCRM Field</Text>
      <Text style={styles.subtitle}>Offline-First Mobile Workspace</Text>

      <TextInput
        style={styles.input}
        value={email}
        onChangeText={setEmail}
        autoCapitalize="none"
        keyboardType="email-address"
        placeholder="Work email"
      />

      <Pressable
        style={styles.primaryBtn}
        disabled={loading}
        onPress={() => handleAuth('/api/auth/login', { email })}
      >
        {loading ? <ActivityIndicator color="#fff" /> : <Text style={styles.primaryBtnText}>Sign In</Text>}
      </Pressable>

      <Text style={styles.sectionLabel}>Quick Demo Persona</Text>
      <View style={styles.personaRow}>
        {(['Employee', 'TeamLead', 'HigherManagement'] as const).map((role) => (
          <Pressable
            key={role}
            style={styles.personaBtn}
            disabled={loading}
            onPress={() => handleAuth(`/api/auth/switch-persona/${role}`)}
          >
            <Text style={styles.personaBtnText}>{role}</Text>
          </Pressable>
        ))}
      </View>

      {error ? <Text style={styles.errorText}>{error}</Text> : null}
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, justifyContent: 'center', padding: 24, backgroundColor: '#f8fafc' },
  title: { fontSize: 28, fontWeight: '700', color: '#0f172a', marginBottom: 4 },
  subtitle: { fontSize: 15, color: '#475569', marginBottom: 24 },
  input: {
    backgroundColor: '#fff',
    borderWidth: 1,
    borderColor: '#cbd5e1',
    borderRadius: 10,
    padding: 14,
    marginBottom: 12,
    fontSize: 16,
  },
  primaryBtn: {
    backgroundColor: '#1976d2',
    padding: 14,
    borderRadius: 10,
    alignItems: 'center',
    marginBottom: 24,
  },
  primaryBtnText: { color: '#fff', fontWeight: '600', fontSize: 16 },
  sectionLabel: { fontSize: 13, fontWeight: '600', color: '#64748b', marginBottom: 8 },
  personaRow: { flexDirection: 'row', gap: 8, flexWrap: 'wrap' },
  personaBtn: {
    backgroundColor: '#e2e8f0',
    paddingVertical: 10,
    paddingHorizontal: 14,
    borderRadius: 8,
  },
  personaBtnText: { color: '#1e293b', fontWeight: '500', fontSize: 13 },
  errorText: { color: '#dc2626', marginTop: 16, fontSize: 14 },
});
