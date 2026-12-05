import { Ionicons } from '@expo/vector-icons';
import { Tabs } from 'expo-router';
import { View } from 'react-native';
import { SyncStatusBanner } from '@/modules/mobile-sync/SyncStatusBanner';

export default function TabsLayout() {
  return (
    <View style={{ flex: 1 }}>
      <SyncStatusBanner />
      <Tabs screenOptions={{ headerShown: true, tabBarActiveTintColor: '#1976d2' }}>
      <Tabs.Screen
        name="work-items"
        options={{
          title: 'Work Items',
          tabBarIcon: ({ color, size, focused }) => (
            <Ionicons name={focused ? 'briefcase' : 'briefcase-outline'} size={size} color={color} />
          ),
        }}
      />
      <Tabs.Screen
        name="planning"
        options={{
          title: 'Planning',
          tabBarIcon: ({ color, size, focused }) => (
            <Ionicons name={focused ? 'calendar' : 'calendar-outline'} size={size} color={color} />
          ),
        }}
      />
      <Tabs.Screen
        name="sync"
        options={{
          title: 'Sync & Push',
          tabBarIcon: ({ color, size, focused }) => (
            <Ionicons name={focused ? 'sync' : 'sync-outline'} size={size} color={color} />
          ),
        }}
      />
      </Tabs>
    </View>
  );
}
