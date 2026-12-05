import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { Stack, useRouter, useSegments } from 'expo-router';
import { StatusBar } from 'expo-status-bar';
import { useEffect } from 'react';
import { startAutoSyncListener } from '@/modules/mobile-sync/syncEngine';
import { getAuthToken } from '@/shared/api/client';

const queryClient = new QueryClient();

export default function RootLayout() {
  const router = useRouter();
  const segments = useSegments();

  useEffect(() => {
    const unsubscribeSync = startAutoSyncListener();
    void (async () => {
      const token = await getAuthToken();
      const inAuthGroup = segments[0] === '(auth)';
      if (token && inAuthGroup) {
        router.replace('/(tabs)/work-items');
      }
    })();
    return () => unsubscribeSync();
  }, [router, segments]);

  return (
    <QueryClientProvider client={queryClient}>
      <StatusBar style="auto" />
      <Stack screenOptions={{ headerShown: false }}>
        <Stack.Screen name="(auth)/login" />
        <Stack.Screen name="(tabs)" />
      </Stack>
    </QueryClientProvider>
  );
}
