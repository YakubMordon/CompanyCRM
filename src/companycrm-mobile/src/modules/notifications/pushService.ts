import * as Device from 'expo-device';
import * as Notifications from 'expo-notifications';
import { Platform } from 'react-native';
import { apiRequest } from '@/shared/api/client';

Notifications.setNotificationHandler({
  handleNotification: async () => ({
    shouldShowAlert: true,
    shouldPlaySound: true,
    shouldSetBadge: false,
    shouldShowBanner: true,
    shouldShowList: true,
  }),
});

export async function registerForPushNotificationsAsync(): Promise<string> {
  const existingPerms = await Notifications.getPermissionsAsync();
  let isGranted = existingPerms.granted;

  if (!isGranted) {
    const requestedPerms = await Notifications.requestPermissionsAsync();
    isGranted = requestedPerms.granted;
  }

  let pushToken = `sim-${Platform.OS}-${Date.now()}`;
  if (isGranted && Device.isDevice) {
    try {
      const tokenData = await Notifications.getExpoPushTokenAsync();
      pushToken = tokenData.data;
    } catch {
      // Fall back to simulator token when EAS projectId is not configured locally
    }
  }

  const deviceId = Device.modelId || `${Platform.OS}-device`;
  await apiRequest('/api/notifications/push/subscribe', {
    method: 'POST',
    body: JSON.stringify({
      deviceId,
      platform: 0, // PushPlatform.Expo
      pushToken,
    }),
  });

  return pushToken;
}

export async function scheduleLocalCutoffReminderAsync(hour = 9, minute = 30): Promise<void> {
  await Notifications.cancelAllScheduledNotificationsAsync();
  await Notifications.scheduleNotificationAsync({
    content: {
      title: 'Daily Plan Cutoff Reminder',
      body: 'Submit your daily plan before the cutoff deadline.',
    },
    trigger: {
      type: Notifications.SchedulableTriggerInputTypes.DAILY,
      hour,
      minute,
    },
  });
}
